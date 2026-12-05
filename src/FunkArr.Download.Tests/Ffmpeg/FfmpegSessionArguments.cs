using System.Reflection;
using FFmpeg.Rx;
using FunkArr.Download.Ffmpeg;

namespace FunkArr.Download.Tests.Ffmpeg;

internal static class FfmpegSessionArguments
{
    /// <summary>
    /// The session exposes no public command line; the serialized arguments are the only observable result of
    /// <see cref="FfmpegProcess.BuildSession"/>, so they are read from the library's private field.
    /// </summary>
    public static async Task<string> Of(FfmpegInput input)
    {
        await using var session = FfmpegProcess.BuildSession(input);

        return (string)typeof(FfmpegSession)
            .GetField("_args", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(session)!;
    }
}
