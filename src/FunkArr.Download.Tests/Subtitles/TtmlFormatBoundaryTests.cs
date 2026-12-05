using FunkArr.Download.Subtitles;

namespace FunkArr.Download.Tests.Subtitles;

public sealed class TtmlFormatBoundaryTests
{
    [Fact]
    public void Parse_plain_namespace_free_document()
    {
        var ttml = """
            <?xml version="1.0"?>
            <tt><body><div>
              <p begin="1s" end="3s">Plain</p>
            </div></body></tt>
            """;

        var cues = new TtmlFormat().Parse(ttml);

        var cue = Assert.Single(cues);
        Assert.Equal("Plain", cue.Text);
        Assert.Equal(TimeSpan.FromSeconds(1), cue.Start);
        Assert.Equal(TimeSpan.FromSeconds(3), cue.End);
    }

    [Fact]
    public void Parse_mixed_namespaced_and_plain_paragraphs()
    {
        var ttml = """
            <tt xmlns="http://www.w3.org/ns/ttml" xmlns:x="urn:x"><body><div>
              <p begin="1s" end="2s">Namespaced</p>
              <x:wrap xmlns=""><p begin="3s" end="4s">Plain</p></x:wrap>
            </div></body></tt>
            """;

        var cues = new TtmlFormat().Parse(ttml);

        Assert.Equal(["Namespaced", "Plain"], cues.Select(c => c.Text).ToArray());
    }

    [Fact]
    public void Parse_ignores_paragraph_with_begin_but_no_end_or_dur()
    {
        var ttml = """
            <tt xmlns="http://www.w3.org/ns/ttml"><body><div>
              <p begin="1s">No end</p>
              <p begin="2s" end="3s">Valid</p>
            </div></body></tt>
            """;

        var cues = new TtmlFormat().Parse(ttml);

        var cue = Assert.Single(cues);
        Assert.Equal("Valid", cue.Text);
    }

    [Fact]
    public void Parse_ignores_paragraph_with_end_but_no_begin()
    {
        var ttml = """
            <tt xmlns="http://www.w3.org/ns/ttml"><body><div>
              <p end="1s">No begin</p>
              <p begin="2s" end="3s">Valid</p>
            </div></body></tt>
            """;

        var cues = new TtmlFormat().Parse(ttml);

        var cue = Assert.Single(cues);
        Assert.Equal("Valid", cue.Text);
    }

    [Fact]
    public void Parse_document_without_paragraphs_returns_empty()
    {
        var ttml = """<tt xmlns="http://www.w3.org/ns/ttml"><body><div/></body></tt>""";

        Assert.Empty(new TtmlFormat().Parse(ttml));
    }

    [Fact]
    public void Parse_zero_start_of_programme_falls_back_to_auto_detection()
    {
        var ttml = """
            <tt xmlns="http://www.w3.org/ns/ttml" xmlns:ebuttm="urn:ebu:tt:metadata">
              <head><metadata><ebuttm:documentMetadata>
                <ebuttm:documentStartOfProgramme>00:00:00.000</ebuttm:documentStartOfProgramme>
              </ebuttm:documentMetadata></metadata></head>
              <body><div>
                <p begin="10:00:05.000" end="10:00:07.000">Shifted</p>
              </div></body>
            </tt>
            """;

        var cue = Assert.Single(new TtmlFormat().Parse(ttml));

        Assert.Equal(TimeSpan.FromSeconds(0), cue.Start);
        Assert.Equal(TimeSpan.FromSeconds(2), cue.End);
    }

    [Fact]
    public void Parse_first_begin_exactly_at_threshold_is_not_shifted()
    {
        var ttml = """
            <tt xmlns="http://www.w3.org/ns/ttml"><body><div>
              <p begin="00:30:00.000" end="00:30:02.000">At threshold</p>
            </div></body></tt>
            """;

        var cue = Assert.Single(new TtmlFormat().Parse(ttml));

        Assert.Equal(TimeSpan.FromMinutes(30), cue.Start);
        Assert.Equal(TimeSpan.FromMinutes(30) + TimeSpan.FromSeconds(2), cue.End);
    }

    [Fact]
    public void Parse_first_begin_just_above_threshold_is_shifted()
    {
        var ttml = """
            <tt xmlns="http://www.w3.org/ns/ttml"><body><div>
              <p begin="00:30:01.000" end="00:30:03.000">Above threshold</p>
            </div></body></tt>
            """;

        var cue = Assert.Single(new TtmlFormat().Parse(ttml));

        Assert.Equal(TimeSpan.Zero, cue.Start);
        Assert.Equal(TimeSpan.FromSeconds(2), cue.End);
    }

    [Fact]
    public void Parse_offset_uses_earliest_begin_not_document_order()
    {
        var ttml = """
            <tt xmlns="http://www.w3.org/ns/ttml"><body><div>
              <p begin="01:00:10.000" end="01:00:12.000">Later</p>
              <p begin="01:00:00.000" end="01:00:02.000">Earlier</p>
            </div></body></tt>
            """;

        var cues = new TtmlFormat().Parse(ttml);

        Assert.Equal(TimeSpan.FromSeconds(10), cues[0].Start);
        Assert.Equal(TimeSpan.Zero, cues[1].Start);
    }

    [Theory]
    [InlineData("1.5s", 1500)]
    [InlineData("00:00:01.500", 1500)]
    [InlineData("00:00:01,500", 1500)]
    [InlineData("00:00:02", 2000)]
    [InlineData("01:02:03.004", 3723004)]
    [InlineData("00:01", 60000)]
    [InlineData("1.00:00:00", 86400000)]
    [InlineData("garbage", 0)]
    [InlineData("xs", 0)]
    public void ParseTimestamp_supported_formats(string value, long expectedMilliseconds)
    {
        Assert.Equal(TimeSpan.FromMilliseconds(expectedMilliseconds), TtmlFormat.ParseTimestamp(value));
    }
}
