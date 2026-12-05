using FunkArr.Download.Ffmpeg;

namespace FunkArr.Download.Tests.Ffmpeg;

public sealed class FfmpegProcessSubtitleLanguageTests
{
    [Fact]
    public async Task BuildSession_uses_given_subtitle_language()
    {
        var input = new FfmpegInput("https://example.com/video.mp4", "/tmp/subtitle.srt", "/tmp/out.mkv", null, "fra", false);

        var args = await FfmpegSessionArguments.Of(input);

        Assert.Contains("-metadata:s:s:0 language=\"fra\"", args);
        Assert.DoesNotContain("deu", args);
    }
}
