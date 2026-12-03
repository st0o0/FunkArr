using System.Reflection;
using FFmpeg.Rx;
using FunkArr.Download.Ffmpeg;

namespace FunkArr.Download.Tests.Ffmpeg;

public sealed class RemuxerTests
{
    private const string CommonPrefix = "-progress pipe:1 -user_agent \"Mozilla/5.0\" ";

    private static async Task<string> BuildArguments(FfmpegInput input)
    {
        await using var session = FfmpegProcess.BuildSession(input);

        // The session exposes no public command line; the serialized arguments are the only observable result.
        return (string)typeof(FfmpegSession)
            .GetField("_args", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(session)!;
    }

    [Fact]
    public async Task BuildSession_direct_mp4_copies_streams_without_bitstream_filter()
    {
        var input = new FfmpegInput("https://example.com/video.mp4", null, "/tmp/out.mkv", null, null, false);

        var args = await BuildArguments(input);

        Assert.Equal(
            CommonPrefix + "-i https://example.com/video.mp4 -map 0:v:0 -map 0:a:0 -c:v copy -c:a copy -y \"/tmp/out.mkv\" ",
            args);
    }

    [Fact]
    public async Task BuildSession_hls_adds_aac_adtstoasc_bitstream_filter()
    {
        var input = new FfmpegInput("https://example.com/stream.m3u8", null, "/tmp/out.mkv", null, null, true);

        var args = await BuildArguments(input);

        Assert.Equal(
            CommonPrefix + "-i https://example.com/stream.m3u8 -map 0:v:0 -map 0:a:0 -c:v copy -c:a copy "
            + "-bsf:a aac_adtstoasc=no_validation=1 -y \"/tmp/out.mkv\" ",
            args);
    }

    [Fact]
    public async Task BuildSession_with_subtitle_maps_second_input_as_srt()
    {
        var input = new FfmpegInput("https://example.com/video.mp4", "/tmp/subtitle.srt", "/tmp/out.mkv", null, null, false);

        var args = await BuildArguments(input);

        Assert.Equal(
            CommonPrefix + "-i https://example.com/video.mp4 -i \"/tmp/subtitle.srt\" -map 0:v:0 -map 0:a:0 -map 1:s "
            + "-c:v copy -c:a copy -c:s srt -metadata:s:s:0 language=\"deu\" -disposition:s:0 0 -y \"/tmp/out.mkv\" ",
            args);
    }

    [Fact]
    public async Task BuildSession_with_proxy_sets_http_proxy_before_input()
    {
        var input = new FfmpegInput("https://example.com/video.mp4", null, "/tmp/out.mkv", "http://proxy:8888", null, false);

        var args = await BuildArguments(input);

        Assert.Equal(
            CommonPrefix + "-http_proxy http://proxy:8888 -i https://example.com/video.mp4 -map 0:v:0 -map 0:a:0 "
            + "-c:v copy -c:a copy -y \"/tmp/out.mkv\" ",
            args);
    }

    [Fact]
    public async Task BuildSession_hls_with_subtitle_combines_subtitle_mapping_and_bitstream_filter()
    {
        var input = new FfmpegInput("https://example.com/stream.m3u8", "/tmp/subtitle.srt", "/tmp/out.mkv", null, "deu", true);

        var args = await BuildArguments(input);

        Assert.Equal(
            CommonPrefix + "-i https://example.com/stream.m3u8 -i \"/tmp/subtitle.srt\" -map 0:v:0 -map 0:a:0 -map 1:s "
            + "-c:v copy -c:a copy -c:s srt -bsf:a aac_adtstoasc=no_validation=1 "
            + "-metadata:s:s:0 language=\"deu\" -disposition:s:0 0 -y \"/tmp/out.mkv\" ",
            args);
    }

    [Fact]
    public async Task BuildSession_enables_progress_reporting_on_stdout()
    {
        var input = new FfmpegInput("https://example.com/video.mp4", null, "/tmp/out.mkv", null, null, false);

        var args = await BuildArguments(input);

        Assert.StartsWith("-progress pipe:1 ", args);
    }

    [Fact]
    public void RemuxOptions_IsHls_true_for_m3u8()
    {
        var options = RemuxOptions.Create("https://example.com/stream.m3u8", "/tmp/out.mkv");
        Assert.True(options.IsHls);
    }

    [Fact]
    public void RemuxOptions_IsHls_true_for_uppercase_M3U8()
    {
        var options = RemuxOptions.Create("https://example.com/stream.M3U8", "/tmp/out.mkv");
        Assert.True(options.IsHls);
    }

    [Fact]
    public void RemuxOptions_IsHls_false_for_mp4()
    {
        var options = RemuxOptions.Create("https://example.com/video.mp4", "/tmp/out.mkv");
        Assert.False(options.IsHls);
    }

    [Fact]
    public void RemuxOptions_Create_sets_required_fields()
    {
        var options = RemuxOptions.Create("https://example.com/video.mp4", "/tmp/out.mkv");

        Assert.Equal("https://example.com/video.mp4", options.VideoUrl);
        Assert.Equal("/tmp/out.mkv", options.OutputPath);
        Assert.Null(options.SubtitleUrl);
        Assert.Null(options.Channel);
    }

    [Fact]
    public void RemuxOptions_WithSubtitle_returns_new_instance()
    {
        var original = RemuxOptions.Create("https://example.com/video.mp4", "/tmp/out.mkv");
        var withSub = original.WithSubtitle("https://example.com/subs.ttml");

        Assert.Null(original.SubtitleUrl);
        Assert.Equal("https://example.com/subs.ttml", withSub.SubtitleUrl);
    }

    [Fact]
    public void RemuxOptions_WithChannel_returns_new_instance()
    {
        var original = RemuxOptions.Create("https://example.com/video.mp4", "/tmp/out.mkv");
        var withChannel = original.WithChannel("SRF");

        Assert.Null(original.Channel);
        Assert.Equal("SRF", withChannel.Channel);
    }

    [Fact]
    public void RemuxOptions_fluent_chaining()
    {
        var options = RemuxOptions.Create("https://example.com/video.mp4", "/tmp/out.mkv")
            .WithSubtitle("https://example.com/subs.ttml")
            .WithChannel("ORF");

        Assert.Equal("https://example.com/video.mp4", options.VideoUrl);
        Assert.Equal("/tmp/out.mkv", options.OutputPath);
        Assert.Equal("https://example.com/subs.ttml", options.SubtitleUrl);
        Assert.Equal("ORF", options.Channel);
    }
}
