using FunkArr.Download.Subtitles;

namespace FunkArr.Download.Tests.Subtitles;

public sealed class SrtFormatBoundaryTests
{
    private readonly SrtFormat _format = new();

    [Fact]
    public void CanParse_rejects_content_of_exactly_five_characters()
    {
        Assert.False(_format.CanParse("1-->2"));
    }

    [Fact]
    public void CanParse_accepts_content_of_six_characters()
    {
        Assert.True(_format.CanParse("1-->23"));
    }

    [Fact]
    public void CanParse_requires_leading_digit()
    {
        Assert.False(_format.CanParse("x\n00:00:01,000 --> 00:00:02,000\nHi"));
    }

    [Fact]
    public void CanParse_requires_arrow()
    {
        Assert.False(_format.CanParse("1\n00:00:01,000 00:00:02,000\nHi"));
    }

    [Fact]
    public void Parse_text_on_last_line_without_trailing_newline()
    {
        var cues = _format.Parse("1\n00:00:01,000 --> 00:00:02,000\nLast line");

        var cue = Assert.Single(cues);
        Assert.Equal("Last line", cue.Text);
    }

    [Fact]
    public void Parse_trailing_index_without_timestamp_is_ignored()
    {
        var cues = _format.Parse("1\n00:00:01,000 --> 00:00:02,000\nHi\n\n2");

        var cue = Assert.Single(cues);
        Assert.Equal("Hi", cue.Text);
    }

    [Fact]
    public void Parse_skips_non_numeric_lines_before_cue()
    {
        var cues = _format.Parse("garbage\n00:00:01,000 --> 00:00:02,000\nHi\n");

        Assert.Empty(cues);
    }

    [Fact]
    public void Parse_skips_non_numeric_line_and_keeps_following_cue()
    {
        var cues = _format.Parse("garbage\n1\n00:00:01,000 --> 00:00:02,000\nHi\n");

        var cue = Assert.Single(cues);
        Assert.Equal("Hi", cue.Text);
        Assert.Equal(TimeSpan.FromSeconds(1), cue.Start);
    }

    [Fact]
    public void Parse_index_followed_by_invalid_timestamp_skips_to_next_cue()
    {
        var cues = _format.Parse("1\nnot a timestamp\n2\n00:00:05,000 --> 00:00:06,000\nReal\n");

        var cue = Assert.Single(cues);
        Assert.Equal("Real", cue.Text);
        Assert.Equal(TimeSpan.FromSeconds(5), cue.Start);
        Assert.Equal(TimeSpan.FromSeconds(6), cue.End);
    }

    [Fact]
    public void Parse_comma_milliseconds_are_preserved()
    {
        var cues = _format.Parse("1\n01:02:03,456 --> 01:02:04,789\nHi\n");

        var cue = Assert.Single(cues);
        Assert.Equal(new TimeSpan(0, 1, 2, 3, 456), cue.Start);
        Assert.Equal(new TimeSpan(0, 1, 2, 4, 789), cue.End);
    }

    [Fact]
    public void Parse_crlf_line_endings()
    {
        var cues = _format.Parse("1\r\n00:00:01,000 --> 00:00:02,000\r\nA\r\nB\r\n\r\n2\r\n00:00:03,000 --> 00:00:04,000\r\nC\r\n");

        Assert.Equal(2, cues.Count);
        Assert.Equal("A\nB", cues[0].Text);
        Assert.Equal("C", cues[1].Text);
    }

    [Fact]
    public void Parse_timestamp_line_after_blank_line_following_garbage_is_not_a_cue()
    {
        // Without an index line the timestamp line is itself taken for the index, so its text is not a cue.
        var cues = _format.Parse("garbage\n\n00:00:01,000 --> 00:00:02,000\nHi\n");

        Assert.Empty(cues);
    }
}
