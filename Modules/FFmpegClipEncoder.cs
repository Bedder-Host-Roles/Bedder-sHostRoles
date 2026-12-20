using System;
using System.IO;
using BepInEx;
using FFmpeg;
using FFmpeg.Codecs;
using FFmpeg.Formats;
using FFmpeg.Images;
using FFmpeg.Utils;

namespace BHR.Modules;

/// <summary>
/// In-process FFmpeg encoder used by the rolling clip recorder.
/// Native FFmpeg DLLs are loaded directly; no ffmpeg.exe is spawned.
/// </summary>
internal static class FFmpegClipEncoder
{
    private static readonly object Sync = new();
    private static bool _initialized;

    public static void Encode(string input, string output, int fps)
    {
        lock (Sync)
        {
            if (!_initialized)
            {
                FFmpegLoader.Initialize(Path.Combine(Paths.PluginPath, "ffmpeg", "win-x64"));
                _initialized = true;
            }
        }

        using MediaSource source = MediaSource.Open(input);

        int videoStream = source.FindBestStream(MediaType.Video);
        if (videoStream < 0)
            throw new InvalidOperationException("No video stream was found in the clip frame sequence.");

        foreach (AVStream stream in source.Streams)
            stream.Discard = DiscardFlags.All;

        source.Streams[videoStream].Discard = DiscardFlags.Default;

        using AVFrame sourceFrame = AVFrame.Allocate();
        AVResult32 result = source.ReadAndDecodeAVFrame(sourceFrame);
        if (result.IsError)
            throw new InvalidOperationException($"Unable to decode the first clip frame: {result}");

        Codec codec = Codec.FindEncoder("libx264")
            ?? throw new InvalidOperationException(
                "The bundled FFmpeg build does not contain the libx264 encoder.");

        using CodecContext encoder = CodecContext.Allocate(codec);
        encoder.Width = sourceFrame.Width;
        encoder.Height = sourceFrame.Height;
        encoder.PixelFormat = PixelFormat.YUV420P;
        encoder.TimeBase = new(1, fps);
        encoder.SetOption("preset", "veryfast");
        encoder.SetOption("crf", 23);
        encoder.Open(null).ThrowIfError();

        using MediaSink sink = MediaSink.Create(output)
            ?? throw new InvalidOperationException("Unable to create the MP4 output file.");

        _ = sink.AddStream(encoder);

        int frameIndex = 0;
        using AVFrame converted = AVFrame.Allocate();
        converted.PixelFormat = encoder.PixelFormat;
        converted.Width = encoder.Width;
        converted.Height = encoder.Height;
        converted.CreateBuffer();

        while (true)
        {
            SwsContext.Convert(sourceFrame, converted, SwsAlgorithm.Bicubic());
            converted.TimeBase = new(1, fps);
            converted.PresentationTimestamp = frameIndex++;
            sink.WriteFrame(converted, 0).ThrowIfError();

            result = source.ReadAndDecodeAVFrame(sourceFrame);
            if (result == AVResult32.EndOfFile)
                break;

            if (result.IsError)
                throw new InvalidOperationException($"Unable to decode a clip frame: {result}");
        }

        sink.Close();
    }
}
