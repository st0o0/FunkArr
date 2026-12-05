using FunkArr.Download.Subtitles;

namespace FunkArr.Download.Tests.Subtitles;

public sealed class SrtEmitterOutputTests
{
    [Fact]
    public void Emit_exact_output_separates_cues_with_blank_line()
    {
        var cues = new List<SubtitleCue>
        {
            new(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(3), "First"),
            new(TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(7), "Second\nLine")
        };

        var srt = SrtEmitter.Emit(cues);

        Assert.Equal(
            "1\n00:00:01,000 --> 00:00:03,000\nFirst\n\n2\n00:00:05,000 --> 00:00:07,000\nSecond\nLine\n\n",
            srt);
    }

    [Fact]
    public void Emit_empty_list_returns_empty_string()
    {
        Assert.Equal(string.Empty, SrtEmitter.Emit([]));
    }

    [Fact]
    public void Emit_hours_beyond_one_day_use_total_hours()
    {
        var cues = new List<SubtitleCue>
        {
            new(TimeSpan.FromHours(25), TimeSpan.FromHours(25) + TimeSpan.FromMilliseconds(5), "Long")
        };

        Assert.Contains("25:00:00,000 --> 25:00:00,005", SrtEmitter.Emit(cues));
    }
}
