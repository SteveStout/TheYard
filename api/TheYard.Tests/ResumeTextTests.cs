using System.Text.RegularExpressions;

namespace TheYard.Tests;

/// <summary>
/// The resume's text as an ATS or a search engine reads it (ADR: The resume has an address, the addendum on the text):
/// the served PDF, read through each font's own Unicode map, holds no ligature character (U+FB00 to U+FB06, the
/// single glyph Chrome draws for "ff", "fi" and "fl"), so a search for "Staff" finds the word. No PDF library is in
/// the build, so the test reads the file itself: Chrome writes every font with a ToUnicode map and every page's text as
/// glyph codes in hex strings, and that is all an extractor reads.
/// </summary>
public class ResumeTextTests
{
    private static string Served() => Path.Combine(Repo.Root(), "api", "TheYard.Api", "wwwroot", "docs", "resume.pdf");

    // #region resume-text
    [Fact]
    public void The_served_resume_s_text_holds_no_ligature_and_says_Staff()
    {
        string text = PdfText.Of(File.ReadAllBytes(Served()));
        // Chrome places each run on its own, so the words are read with the gaps between runs taken out.
        string joined = Regex.Replace(text, @"\s+", "");

        // The whole of both pages is read, not a fragment that happens to pass.
        Assert.True(joined.Length > 3000, $"read {joined.Length} characters of the resume");
        Assert.Contains("STEVENSTOUT", joined, StringComparison.Ordinal);
        Assert.Contains("UniversityofMissouri", joined, StringComparison.Ordinal);
        int ligatures = text.Count(ch => ch is >= 'ﬀ' and <= 'ﬆ');
        Assert.True(ligatures == 0, $"the resume's text holds {ligatures} ligature characters");
        Assert.Contains("Staff", joined, StringComparison.Ordinal);
        // The resume of 9 December: the three earliest roles are one entry, and no project section stands apart from Experience.
        Assert.Contains("EARLIEREXPERIENCE", joined, StringComparison.Ordinal);
        Assert.DoesNotContain("PROJECTSHOWCASE", joined, StringComparison.Ordinal);
        // The resume of 11 December: the blue-green releases with Redis sessions were Conway's, never Storee's.
        int storee = joined.IndexOf("STOREECONSTRUCTION", StringComparison.Ordinal);
        int conway = joined.IndexOf("CONWAYINVESTMENTRESEARCH", StringComparison.Ordinal);
        int blueGreen = joined.IndexOf("Ranblue-greenreleases", StringComparison.Ordinal);
        Assert.True(storee >= 0 && conway > storee && blueGreen > conway, $"Storee at {storee}, Conway at {conway}, blue-green at {blueGreen}");
    }

    [Fact]
    public void The_served_resume_of_18_December_holds_the_state_role_inside_the_one_Senior_entry_and_the_new_lines()
    {
        string joined = Regex.Replace(PdfText.Of(File.ReadAllBytes(Served())), @"\s+", "");

        // Earlier Experience names all three employers on its company line, under one title dated 2014 - 2019, and
        // the State of Missouri line sits inside that entry, after its one title.
        int earlier = joined.IndexOf("EARLIEREXPERIENCE", StringComparison.Ordinal);
        int employers = joined.IndexOf("HunterEngineeringandStateofMissouri", StringComparison.Ordinal);
        int title = joined.IndexOf("SeniorFullStackDeveloper", StringComparison.Ordinal);
        int dates = joined.IndexOf("2014-2019", StringComparison.Ordinal);
        int state = joined.IndexOf("StateofMissouri(2014-2015)", StringComparison.Ordinal);
        Assert.True(earlier >= 0 && employers > earlier && title > employers && dates > title && state > dates,
            $"Earlier Experience at {earlier}, its employers at {employers}, the title at {title}, 2014-2019 at {dates}, the state's line at {state}");
        int nextTitle = joined.IndexOf("Developer", title + "SeniorFullStackDeveloper".Length, StringComparison.Ordinal);
        Assert.True(nextTitle < 0 || nextTitle > state, $"a second title at {nextTitle}, before the state's line at {state}");
        Assert.DoesNotContain("previouslyStateofMissouri", joined, StringComparison.Ordinal);

        // The four lines of 18 December: the definition of done at Storee, the Key Vault weekend at Conway.
        Assert.Contains("definitionofdone", joined, StringComparison.Ordinal);
        Assert.Contains("KeyVault", joined, StringComparison.Ordinal);
        // Never the monthly budget (RESUME-LOCK-2026-12-18.md, its fact locks).
        Assert.DoesNotContain("$70", joined, StringComparison.Ordinal);
    }

    [Fact]
    public void The_reader_maps_a_glyph_to_the_ligature_a_font_names()
    {
        // The same map shape Chrome writes; the old resume's map sent one glyph to U+FB00, which this would have read.
        var map = PdfText.Map("beginbfchar\n<0011> <FB00>\n<0012> <0053>\nendbfchar\nbeginbfrange\n<0020> <0022> <0061>\nendbfrange");

        Assert.Equal("ﬀ", map[0x11]);
        Assert.Equal("S", map[0x12]);
        Assert.Equal("c", map[0x22]);
    }
    // #endregion resume-text
}
