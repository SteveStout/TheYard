using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace TheYard.Tests;

/// <summary>
/// The text of a PDF as Chrome writes one: each page's hex glyph codes through its font's ToUnicode map. No PDF library
/// is in the build, so the served resume is read here, by <see cref="ResumeTextTests"/> for its words and by
/// <see cref="KnowsAboutResumeTests"/> for the terms the Person claims.
/// </summary>
internal static class PdfText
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
