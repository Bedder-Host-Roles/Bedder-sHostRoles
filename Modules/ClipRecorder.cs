using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using BepInEx;
using BHR.Patches;
using UnityEngine;
using static BHR.Translator;

namespace BHR.Modules;

/// <summary>
/// Local PC-only rolling gameplay clip recorder.
///
/// IMPORTANT: the recorder must never make the Unity gameplay loop wait for a
/// full-screen GPU readback or JPEG encode. CaptureScreenshot queues the
/// screenshot through Unity's screenshot pipeline and returns; this class only
/// tracks the file asynchronously. If a capture is still pending, the recorder
/// drops that capture slot instead of starting another one.
/// </summary>
public static class ClipRecorder
{
    private const int DefaultCaptureFps = 30;
    private const int MinCaptureFps = 30;
    private const int MaxCaptureFps = 60;
    private const double PendingCaptureTimeoutSeconds = 5d;

    private static readonly object Sync = new();
    private static readonly Queue<BufferedFrame> Frames = new();
    private static readonly HashSet<string> PinnedFrames = [];
    private static readonly Dictionary<string, double> PendingCaptures = [];
    private static readonly string TempDirectory = Path.GetFullPath(
        Path.Combine(Main.DataPath, "BHR-DATA", "ClipBuffer"));
    private static readonly string OutputDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
        "BHR Clips");

    private static int _nextFrameId;
    private static double _nextCaptureTime;
    private static int _scheduledCaptureFps;
    private static bool _saveInProgress;

    private readonly record struct BufferedFrame(string Path, float Time);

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

        if (!Options.IsLoaded || !GameStates.IsInGame)
            return;

        if (!(ClipRecorderOptionsPatch.ClipRecorderEnabled?.GetBool() ?? false))
        {
            ResetSchedule();
            CleanupPendingCaptures();
            return;
        }

        PromoteCompletedCaptures();
        CleanupPendingCaptures();

        if (Input.GetKeyDown(KeyCode.F5))
            SaveClip();

        int captureFps = CaptureFps;
        double now = Time.realtimeSinceStartupAsDouble;

        if (_scheduledCaptureFps != captureFps || _nextCaptureTime <= 0d)
        {
            _scheduledCaptureFps = captureFps;
            _nextCaptureTime = now;
        }

        if (now < _nextCaptureTime)
            return;

        // Always advance from the current time. This prevents a hitch from
        // causing a burst of catch-up captures on subsequent frames.
        _nextCaptureTime = now + (1d / captureFps);

        // One screenshot may be pending in Unity at a time. If it has not
        // finished yet, sacrifice the recorder frame instead of blocking the
        // game waiting for the GPU/file.
        lock (Sync)
        {
            if (PendingCaptures.Count != 0)
            {
                TrimBuffer();
                return;
            }
        }

        CaptureFrame();
        TrimBuffer();
    }

    private static void CaptureFrame()
    {
        try
        {
            Directory.CreateDirectory(TempDirectory);

            string path = Path.GetFullPath(
                Path.Combine(TempDirectory, $"frame_{_nextFrameId++:D8}.png"));

            lock (Sync)
                PendingCaptures[path] = Time.realtimeSinceStartupAsDouble;

            // Do NOT call CaptureScreenshotAsTexture(), EncodeToJPG(), or wait
            // for a GPU readback here. Unity owns the screenshot operation and
            // writes the image after the frame; Tick() never waits for it.
            ScreenCapture.CaptureScreenshot(path, 1);
        }
        catch (Exception ex)
        {
            lock (Sync)
            {
                foreach (string path in PendingCaptures.Keys.ToList())
                {
                    if (!File.Exists(path))
                        PendingCaptures.Remove(path);
                }
            }

            Logger.Error(ex.ToString(), "ClipRecorder.CaptureFrame");
        }
    }

    private static void PromoteCompletedCaptures()
    {
        List<string> completed = [];

        lock (Sync)
        {
            foreach (string path in PendingCaptures.Keys)
            {
                try
                {
                    if (File.Exists(path) && new FileInfo(path).Length > 0)
                        completed.Add(path);
                }
                catch
                {
                    // The file may be in the middle of being created.
                }
            }

            foreach (string path in completed)
            {
                PendingCaptures.Remove(path);
                Frames.Enqueue(new BufferedFrame(path, Time.realtimeSinceStartup));
            }
        }
    }

    private static void CleanupPendingCaptures()
    {
        List<string> expired = [];
        double now = Time.realtimeSinceStartupAsDouble;

        lock (Sync)
        {
            foreach (var entry in PendingCaptures)
            {
                if (now - entry.Value >= PendingCaptureTimeoutSeconds)
                    expired.Add(entry.Key);
            }

            foreach (string path in expired)
                PendingCaptures.Remove(path);
        }

        foreach (string path in expired)
            TryDelete(path);
    }

    private static void ResetSchedule()
    {
        _nextCaptureTime = 0d;
        _scheduledCaptureFps = 0;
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
                if (PinnedFrames.Contains(path))
                    continue;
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
            List<string> framePaths;
            lock (Sync)
            {
                framePaths = Frames
                    .Select(x => x.Path)
                    .Where(File.Exists)
                    .ToList();

                foreach (string path in framePaths)
                    PinnedFrames.Add(path);
            }

            string ffmpeg = FindFfmpeg();
            if (ffmpeg == null)
            {
                Logger.Warn(
                    "ffmpeg was not found. Put ffmpeg.exe in BepInEx/plugins/BHR or add ffmpeg to PATH.",
                    "ClipRecorder");
                Logger.SendInGame("Clip not saved: ffmpeg.exe was not found.");

                lock (Sync)
                {
                    foreach (string path in framePaths)
                        PinnedFrames.Remove(path);

                    _saveInProgress = false;
                }

                return;
            }

            if (framePaths.Count < CaptureFps)
            {
                lock (Sync)
                {
                    foreach (string path in framePaths)
                        PinnedFrames.Remove(path);

                    _saveInProgress = false;
                }

                return;
            }

            Directory.CreateDirectory(OutputDirectory);

            string stamp = DateTime.Now.ToString(
                "yyyy-MM-dd_HH-mm-ss",
                CultureInfo.InvariantCulture);

            string output = Path.Combine(
                OutputDirectory,
                $"BHRClip_{stamp}.mp4");

            string concatFile = Path.Combine(
                TempDirectory,
                $"clip_{stamp}.txt");

            _ = Task.Run(() =>
                EncodeClip(ffmpeg, framePaths, concatFile, output));

            Logger.SendInGame("Saving clip to Desktop/BHR Clips...");
        }
        catch (Exception ex)
        {
            Logger.Error(ex.ToString(), "ClipRecorder.SaveClip");

            lock (Sync)
                _saveInProgress = false;
        }
    }

    private static void EncodeClip(
        string ffmpeg,
        List<string> framePaths,
        string concatFile,
        string output)
    {
        try
        {
            List<string> existing = framePaths
                .Where(File.Exists)
                .ToList();

            if (existing.Count < CaptureFps)
                throw new InvalidOperationException(
                    "Not enough recorded frames were available for the clip.");

            using (var writer = new StreamWriter(
                       concatFile,
                       false,
                       new UTF8Encoding(false)))
            {
                foreach (string path in existing)
                {
                    writer.WriteLine(
                        $"file '{EscapeConcatPath(Path.GetFullPath(path))}'");
                    writer.WriteLine(
                        $"duration {1d / CaptureFps:0.000000}");
                }

                writer.WriteLine(
                    $"file '{EscapeConcatPath(Path.GetFullPath(existing[^1]))}'");
            }

            ProcessStartInfo psi = new()
            {
                FileName = ffmpeg,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = false,
                RedirectStandardError = true,
                Arguments =
                    $"-y -loglevel error -f concat -safe 0 " +
                    $"-i "{ concatFile }" " +
                    $"-vf "fps = { CaptureFps }" " +
                    $"-c:v libx264 -preset veryfast -crf 23 " +
                    $"-pix_fmt yuv420p -movflags +faststart "{ output }""
            };

            using Process process = Process.Start(psi);
            if (process == null)
                throw new InvalidOperationException(
                    "Unable to start ffmpeg.");

            string stderr = process.StandardError.ReadToEnd();
            process.WaitForExit();

            if (process.ExitCode != 0 || !File.Exists(output))
                throw new InvalidOperationException(
                    $"ffmpeg failed with exit code {process.ExitCode}: {stderr}");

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
                foreach (string path in framePaths)
                    PinnedFrames.Remove(path);

                _saveInProgress = false;
            }

            TrimBuffer();
        }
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
        => Path.GetFullPath(path)
            .Replace('\\', '/')
            .Replace("'", "'\\''");

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch { }
    }
}
