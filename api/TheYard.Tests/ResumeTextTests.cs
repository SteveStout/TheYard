using System.Globalization;
using System.IO.Compression;
using System.Text;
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
    public void The_reader_maps_a_glyph_to_the_ligature_a_font_names()
    {
        // The same map shape Chrome writes; the old resume's map sent one glyph to U+FB00, which this would have read.
        var map = PdfText.Map("beginbfchar\n<0011> <FB00>\n<0012> <0053>\nendbfchar\nbeginbfrange\n<0020> <0022> <0061>\nendbfrange");

        Assert.Equal("ﬀ", map[0x11]);
        Assert.Equal("S", map[0x12]);
        Assert.Equal("c", map[0x22]);
    }
    // #endregion resume-text

    /// <summary>The text of a PDF as Chrome writes one: each page's hex glyph codes through its font's ToUnicode map.</summary>
    private static class PdfText
    {
        /// <summary>Every page's text, in the order the pages and their runs are written.</summary>
        public static string Of(byte[] pdf)
        {
            string file = Encoding.Latin1.GetString(pdf);
            var objects = Regex.Matches(file, @"(?m)^(\d+) 0 obj\b")
                .Select(match => (Number: int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture), Start: match.Index))
                .ToDictionary(item => item.Number, item => Body(file, item.Start));
            var fonts = objects
                .Where(item => item.Value.Contains("/Type /Font", StringComparison.Ordinal) && item.Value.Contains("/ToUnicode", StringComparison.Ordinal))
                .ToDictionary(item => item.Key, item => Map(Stream(objects[Reference(item.Value, "/ToUnicode")])));
            var text = new StringBuilder();
            foreach (string page in objects.Values.Where(body => Regex.IsMatch(body, @"/Type /Page\b") && body.Contains("/Contents", StringComparison.Ordinal)))
            {
                string resources = page.Contains("/Font", StringComparison.Ordinal) ? page : objects[Reference(page, "/Resources")];
                var named = Regex.Matches(resources, @"/(F\d+) (\d+) 0 R").ToDictionary(match => match.Groups[1].Value, match => int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture));
                IReadOnlyDictionary<int, string> font = new Dictionary<int, string>();
                foreach (Match token in Regex.Matches(Stream(objects[Reference(page, "/Contents")]), @"/(F\d+) [\d.]+ Tf|<([0-9A-Fa-f]*)>|\b(T\*|Td|TD|Tm|ET)\b"))
                {
                    if (token.Groups[1].Success)
                    {
                        font = named.TryGetValue(token.Groups[1].Value, out int number) && fonts.TryGetValue(number, out var map) ? map : new Dictionary<int, string>();
                    }
                    else if (token.Groups[2].Success)
                    {
                        string hex = token.Groups[2].Value;
                        for (int at = 0; at + 4 <= hex.Length; at += 4)
                        {
                            text.Append(font.GetValueOrDefault(int.Parse(hex.AsSpan(at, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture), ""));
                        }
                    }
                    else
                    {
                        text.Append(' ');
                    }
                }
            }
            return text.ToString();
        }

        /// <summary>A ToUnicode map's glyph codes and the text each stands for, from its bfchar and bfrange blocks.</summary>
        public static Dictionary<int, string> Map(string cmap)
        {
            var map = new Dictionary<int, string>();
            foreach (Match block in Regex.Matches(cmap, @"beginbfchar(.*?)endbfchar", RegexOptions.Singleline))
            {
                foreach (Match pair in Regex.Matches(block.Groups[1].Value, @"<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]+)>"))
                {
                    map[Hex(pair.Groups[1].Value)] = Encoding.BigEndianUnicode.GetString(Convert.FromHexString(pair.Groups[2].Value));
                }
            }
            foreach (Match block in Regex.Matches(cmap, @"beginbfrange(.*?)endbfrange", RegexOptions.Singleline))
            {
                foreach (Match range in Regex.Matches(block.Groups[1].Value, @"<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]+)>"))
                {
                    string first = Encoding.BigEndianUnicode.GetString(Convert.FromHexString(range.Groups[3].Value));
                    for (int code = Hex(range.Groups[1].Value); code <= Hex(range.Groups[2].Value); code++)
                    {
                        map[code] = first[..^1] + (char)(first[^1] + code - Hex(range.Groups[1].Value));
                    }
                }
            }
            return map;
        }

        private static int Hex(string digits) => int.Parse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

        private static int Reference(string body, string key) =>
            int.Parse(Regex.Match(body, Regex.Escape(key) + @" (\d+) 0 R").Groups[1].Value, CultureInfo.InvariantCulture);

        /// <summary>One object's text: its dictionary, and its stream's bytes, cut by the stream's own length.</summary>
        private static string Body(string file, int start)
        {
            int end = file.IndexOf("endobj", start, StringComparison.Ordinal);
            int stream = file.IndexOf("stream", start, StringComparison.Ordinal);
            if (stream < 0 || stream > end)
            {
                return file[start..end];
            }
            int length = int.Parse(Regex.Match(file[start..stream], @"/Length (\d+)").Groups[1].Value, CultureInfo.InvariantCulture);
            int data = file.IndexOf('\n', stream) + 1;
            return file[start..data] + file.Substring(data, length);
        }

        /// <summary>A stream object's data, inflated when the stream says it is compressed.</summary>
        private static string Stream(string body)
        {
            int data = body.IndexOf("stream", StringComparison.Ordinal);
            data = body.IndexOf('\n', data) + 1;
            byte[] bytes = Encoding.Latin1.GetBytes(body[data..]);
            if (!body[..data].Contains("/FlateDecode", StringComparison.Ordinal))
            {
                return Encoding.Latin1.GetString(bytes);
            }
            using var inflated = new ZLibStream(new MemoryStream(bytes), CompressionMode.Decompress);
            using var read = new MemoryStream();
            inflated.CopyTo(read);
            return Encoding.Latin1.GetString(read.ToArray());
        }
    }
}
