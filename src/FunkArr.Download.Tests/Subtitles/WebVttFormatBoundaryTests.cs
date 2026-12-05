using FunkArr.Download.Subtitles;

namespace FunkArr.Download.Tests.Subtitles;

public sealed class WebVttFormatBoundaryTests
{
    private readonly WebVttFormat _format = new();

    [Fact]
    public void Parse_without_header_returns_no_cues()
    {
        var cues = _format.Parse("junk\n00:00:01.000 --> 00:00:02.000\nHi\n");

        Assert.Empty(cues);
    }

    [Fact]
    public void Parse_cue_directly_after_header()
    {
        var cues = _format.Parse("WEBVTT\n00:00:01.000 --> 00:00:02.000\nHi\n");

        var cue = Assert.Single(cues);
        Assert.Equal("Hi", cue.Text);
    }

    [Fact]
    public void Parse_skips_lines_before_header()
    {
        var cues = _format.Parse("junk\nmore junk\nWEBVTT\n\n00:00:01.000 --> 00:00:02.000\nHi\n");

        var cue = Assert.Single(cues);
        Assert.Equal("Hi", cue.Text);
    }

    [Fact]
    public void Parse_header_line_is_not_treated_as_cue()
    {
        var cues = _format.Parse("WEBVTT 00:00:01.000 --> 00:00:02.000\nHeader text\n\n00:00:05.000 --> 00:00:06.000\nReal\n");

        var cue = Assert.Single(cues);
        Assert.Equal("Real", cue.Text);
        Assert.Equal(TimeSpan.FromSeconds(5), cue.Start);
    }

    [Fact]
    public void Parse_note_block_containing_timestamp_is_skipped()
    {
        var vtt = "WEBVTT\n\nNOTE\n00:00:01.000 --> 00:00:02.000\nnot a cue\n\n00:00:05.000 --> 00:00:06.000\nReal\n";

        var cues = _format.Parse(vtt);

        var cue = Assert.Single(cues);
        Assert.Equal("Real", cue.Text);
    }

    [Fact]
    public void Parse_style_block_containing_timestamp_is_skipped()
    {
        var vtt = "WEBVTT\n\nSTYLE\n00:00:01.000 --> 00:00:02.000\nnot a cue\n\n00:00:05.000 --> 00:00:06.000\nReal\n";

        var cues = _format.Parse(vtt);

        var cue = Assert.Single(cues);
        Assert.Equal("Real", cue.Text);
    }

    [Fact]
    public void Parse_note_block_at_end_without_trailing_newline()
    {
        var cues = _format.Parse("WEBVTT\n\nNOTE\ncomment");

        Assert.Empty(cues);
    }

    [Fact]
    public void Parse_cue_text_on_last_line_without_trailing_newline()
    {
        var cues = _format.Parse("WEBVTT\n\n00:00:01.000 --> 00:00:02.000\nLast");

        var cue = Assert.Single(cues);
        Assert.Equal("Last", cue.Text);
    }

    [Fact]
    public void Parse_skips_cue_without_text()
    {
        var cues = _format.Parse("WEBVTT\n\n00:00:01.000 --> 00:00:02.000\n\n00:00:03.000 --> 00:00:04.000\nReal\n");

        var cue = Assert.Single(cues);
        Assert.Equal("Real", cue.Text);
        Assert.Equal(TimeSpan.FromSeconds(3), cue.Start);
    }

    [Fact]
    public void Parse_skips_cue_with_only_tags()
    {
        var cues = _format.Parse("WEBVTT\n\n00:00:01.000 --> 00:00:02.000\n<b></b>\n");

        Assert.Empty(cues);
    }

    [Fact]
    public void Parse_hour_timestamps_with_milliseconds()
    {
        var cues = _format.Parse("WEBVTT\n\n01:02:03.456 --> 01:02:04.789\nHi\n");

        var cue = Assert.Single(cues);
        Assert.Equal(new TimeSpan(0, 1, 2, 3, 456), cue.Start);
        Assert.Equal(new TimeSpan(0, 1, 2, 4, 789), cue.End);
    }

    [Theory]
    [InlineData("NOTE")]
    [InlineData("STYLE")]
    public void Parse_block_header_line_containing_timestamp_is_not_a_cue(string keyword)
    {
        var vtt = $"WEBVTT\n\n{keyword} 00:00:01.000 --> 00:00:02.000\nnot a cue\n\n00:00:05.000 --> 00:00:06.000\nReal\n";

        var cue = Assert.Single(_format.Parse(vtt));

        Assert.Equal("Real", cue.Text);
        Assert.Equal(TimeSpan.FromSeconds(5), cue.Start);
    }
}
