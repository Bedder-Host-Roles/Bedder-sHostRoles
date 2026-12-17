using System.Collections.Concurrent;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BepInEx;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Globalization;
using System.Text;
using BHR.Patches;
using UnityEngine;
using static BHR.Translator;

namespace BHR.Modules;

/// <summary>
/// Local PC-only rolling gameplay clip recorder.
/// It keeps JPEG screenshots for the configured buffer length and uses ffmpeg
/// to turn the buffered frames into an MP4 when F5 is pressed.
/// </summary>
public static class ClipRecorder
{
    private const int DefaultCaptureFps = 30;
    private const int MinCaptureFps = 30;
    private const int MaxCaptureFps = 60;
    private const int JpegQuality = 55;

    private static readonly object Sync = new();
    private static readonly Queue<BufferedFrame> Frames = new();
    private static readonly HashSet<string> PinnedFrames = [];
    private static readonly HashSet<string> PendingPaths = [];
    private static readonly ConcurrentQueue<WriteJob> PendingWrites = new();
    private static readonly string TempDirectory = Path.GetFullPath(Path.Combine(Main.DataPath, "BHR-DATA", "ClipBuffer"));
    private static readonly string OutputDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
        "BHR Clips");

    private static int _nextFrameId;
    private static double _nextCaptureTime;
    private static int _scheduledCaptureFps;
    private static bool _saveInProgress;
    private static Task _writerTask;
    private static bool _captureWarningShown;

    private readonly record struct BufferedFrame(string Path, float Time);
    private readonly record struct WriteJob(string Path, byte[] Data);

    public static int BufferSeconds => ClipRecorderOptionsPatch.ClipBufferLength?.GetInt() ?? 30;

    public static int CaptureFps
    {
        get
        {
            int configured = ClipRecorderOptionsPatch.ClipFps?.GetInt() ?? DefaultCaptureFps;
            return Math.Clamp(configured, MinCaptureFps, MaxCaptureFps);
        }
    }

    public static void Tick()
    {
        if (OperatingSystem.IsAndroid()) return;

        DrainPendingWrites();

        if (!Options.IsLoaded || !GameStates.IsInGame)
            return;

        // Full-screen CaptureScreenshotAsTexture is a synchronous GPU readback.
        // Running it every gameplay frame can stall the Unity render thread, so
        // the recorder is explicitly opt-in. The default is OFF for gameplay FPS.
        if (!(ClipRecorderOptionsPatch.ClipRecorderEnabled?.GetBool() ?? false))
        {
            _nextCaptureTime = 0d;
            _scheduledCaptureFps = 0;
            return;
        }

        if (Input.GetKeyDown(KeyCode.F5))
        {
            SaveClip();
        }

        int captureFps = CaptureFps;
        double now = Time.realtimeSinceStartupAsDouble;

        // Dedicated recorder clock. This never changes the game's target FPS or
        // vSync. If the game hitches, skip missed capture slots rather than
        // trying to perform several expensive captures in one frame.
        if (_scheduledCaptureFps != captureFps || _nextCaptureTime <= 0d)
        {
            _scheduledCaptureFps = captureFps;
            _nextCaptureTime = now;
        }

        if (now < _nextCaptureTime)
            return;

        _nextCaptureTime = now + (1d / captureFps);

        double captureStarted = Time.realtimeSinceStartupAsDouble;
        CaptureFrame();
        double captureDuration = Time.realtimeSinceStartupAsDouble - captureStarted;

        // If a capture itself stalls for a noticeable amount of time, back off
        // instead of immediately scheduling another expensive GPU readback.
        if (captureDuration > 0.100d)
        {
            _nextCaptureTime = Time.realtimeSinceStartupAsDouble + 0.500d;
            if (!_captureWarningShown)
            {
                _captureWarningShown = true;
                Logger.Warn($"Clip capture stalled the game thread for {captureDuration * 1000d:0} ms; backing off recording.", "ClipRecorder");
            }
        }

        TrimBuffer();
    }

    private static void CaptureFrame()
    {
        try
        {
            Directory.CreateDirectory(TempDirectory);

            Texture2D texture = ScreenCapture.CaptureScreenshotAsTexture();
            if (texture == null) return;

            byte[] data;
            try
            {
                data = texture.EncodeToJPG(JpegQuality);
            }
            finally
            {
                UnityEngine.Object.Destroy(texture);
            }

            if (data == null || data.Length == 0) return;

            string path = Path.GetFullPath(Path.Combine(TempDirectory, $"frame_{_nextFrameId++:D8}.jpg"));
            lock (Sync)
            {
                Frames.Enqueue(new BufferedFrame(path, Time.realtimeSinceStartup));
                PendingPaths.Add(path);
            }

            PendingWrites.Enqueue(new WriteJob(path, data));
            StartWriterIfNeeded();
        }
        catch (Exception ex)
        {
            Logger.Error(ex.ToString(), "ClipRecorder.CaptureFrame");
        }
    }

    private static void TrimBuffer()
    {
        int maxFrames = Math.Max(1, BufferSeconds * CaptureFps);
        List<string> removed = [];

        lock (Sync)
        {
            while (Frames.Count > maxFrames)
                removed.Add(Frames.Dequeue().Path);
        }

        foreach (string path in removed)
        {
            lock (Sync)
            {
                if (PendingPaths.Contains(path)) continue;
                if (PinnedFrames.Contains(path)) continue;
            }
            TryDelete(path);
        }
    }

    private static void SaveClip()
    {
        if (!Options.IsLoaded || !GameStates.IsInGame)
            return;

        if (!(ClipRecorderOptionsPatch.ClipRecorderEnabled?.GetBool() ?? false))
            return;

        lock (Sync)
        {
            if (_saveInProgress || Frames.Count == 0)
                return;
            _saveInProgress = true;
        }

        try
        {
            DrainPendingWrites();

            List<string> framePaths;
            lock (Sync)
            {
                framePaths = Frames.Select(x => x.Path).ToList();
                foreach (string path in framePaths) PinnedFrames.Add(path);
            }

            string ffmpeg = FindFfmpeg();
            if (ffmpeg == null)
            {
                Logger.Warn("ffmpeg was not found. Put ffmpeg.exe in BepInEx/plugins/BHR or add ffmpeg to PATH.", "ClipRecorder");
                Logger.SendInGame("Clip not saved: ffmpeg.exe was not found.");
                lock (Sync)
                {
                    foreach (string path in framePaths) PinnedFrames.Remove(path);
                    _saveInProgress = false;
                }
                return;
            }

            Directory.CreateDirectory(OutputDirectory);
            string stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);
            string output = Path.Combine(OutputDirectory, $"BHRClip_{stamp}.mp4");
            string concatFile = Path.Combine(TempDirectory, $"clip_{stamp}.txt");

            _ = Task.Run(() => EncodeClip(ffmpeg, framePaths, concatFile, output));
            Logger.SendInGame("Saving clip to Desktop/BHR Clips...");
        }
        catch (Exception ex)
        {
            Logger.Error(ex.ToString(), "ClipRecorder.SaveClip");
            lock (Sync) _saveInProgress = false;
        }
    }

    private static void EncodeClip(string ffmpeg, List<string> framePaths, string concatFile, string output)
    {
        try
        {
            while (true)
            {
                lock (Sync)
                {
                    if (framePaths.All(path => !PendingPaths.Contains(path))) break;
                }
                Thread.Sleep(10);
            }

            List<string> existing = framePaths.Where(File.Exists).ToList();
            if (existing.Count < CaptureFps)
                throw new InvalidOperationException("Not enough recorded frames were available for the clip.");

            using (var writer = new StreamWriter(concatFile, false, new UTF8Encoding(false)))
            {
                foreach (string path in existing)
                {
                    writer.WriteLine($"file '{EscapeConcatPath(Path.GetFullPath(path))}'");
                    writer.WriteLine($"duration {1d / CaptureFps:0.000000}");
                }
                writer.WriteLine($"file '{EscapeConcatPath(Path.GetFullPath(existing[^1]))}'");
            }

            ProcessStartInfo psi = new()
            {
                FileName = ffmpeg,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = false,
                RedirectStandardError = true,
                Arguments = $"-y -loglevel error -f concat -safe 0 -i \"{concatFile}\" -vf \"fps={CaptureFps}\" -c:v libx264 -preset veryfast -crf 23 -pix_fmt yuv420p -movflags +faststart \"{output}\""
            };

            using Process process = Process.Start(psi);
            if (process == null)
                throw new InvalidOperationException("Unable to start ffmpeg.");

            string stderr = process.StandardError.ReadToEnd();
            process.WaitForExit();

            if (process.ExitCode != 0 || !File.Exists(output))
                throw new InvalidOperationException($"ffmpeg failed with exit code {process.ExitCode}: {stderr}");

            Logger.Info($"Clip saved: {output}", "ClipRecorder");
        }
        catch (Exception ex)
        {
            Logger.Error(ex.ToString(), "ClipRecorder.EncodeClip");
        }
        finally
        {
            TryDelete(concatFile);
            lock (Sync)
            {
                foreach (string path in framePaths) PinnedFrames.Remove(path);
                _saveInProgress = false;
            }
            TrimBuffer();
        }
    }

    private static void StartWriterIfNeeded()
    {
        if (_writerTask is { IsCompleted: false }) return;
        _writerTask = Task.Run(WriterLoop);
    }

    private static void WriterLoop()
    {
        while (PendingWrites.TryDequeue(out WriteJob job))
        {
            try
            {
                File.WriteAllBytes(job.Path, job.Data);
                bool shouldDelete;
                lock (Sync)
                {
                    PendingPaths.Remove(job.Path);
                    shouldDelete = !Frames.Any(x => x.Path == job.Path) && !PinnedFrames.Contains(job.Path);
                }
                if (shouldDelete) TryDelete(job.Path);
            }
            catch (Exception ex)
            {
                Logger.Error(ex.ToString(), "ClipRecorder.Writer");
            }
        }
    }

    private static void DrainPendingWrites()
    {
        // Start a writer whenever there is work waiting. We intentionally do not
        // block the Unity main thread waiting for disk IO.
        if (!PendingWrites.IsEmpty)
            StartWriterIfNeeded();
    }

    private static string FindFfmpeg()
    {
        string[] candidates =
        [
            Path.Combine(Paths.PluginPath, "BHR", "ffmpeg.exe"),
            Path.Combine(Paths.PluginPath, "ffmpeg.exe"),
            Path.Combine(Main.DataPath, "BHR-DATA", "ffmpeg.exe"),
            "ffmpeg"
        ];

        foreach (string candidate in candidates)
        {
            if (candidate.Equals("ffmpeg", StringComparison.OrdinalIgnoreCase))
                return candidate;

            if (File.Exists(candidate))
                return candidate;
        }

        return null;
    }

    private static string EscapeConcatPath(string path)
        => Path.GetFullPath(path).Replace('\\', '/').Replace("'", "'\\''");

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch { }
    }
}
