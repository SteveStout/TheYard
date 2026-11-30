// A post's feed text as LinkedIn's Posts API reads it (ADR: LinkedIn posting through the self-serve API). The commentary
// is Little Text Format, where | { } @ [ ] ( ) < > # \ * _ ~ are markup and a character meant as text carries a
// backslash; left bare, a parenthesis or an underscore can cut the post short. A hashtag is written as LinkedIn's
// template so it stays a hashtag. Line breaks, emoji and Unicode bold pass through as they are. Escaped once, here.
using System.Text;

namespace TheYard.Domain.Features.Blog;

/// <summary>Turns feed text into the commentary the Posts API takes.</summary>
public static class LinkedInText
{
    /// <summary>The characters Little Text Format reserves.</summary>
    public const string Reserved = @"|{}@[]()<>#\*_~";

    /// <summary>The longest feed text LinkedIn's composer takes.</summary>
    public const int MostFeedText = 3000;

    /// <summary>The longest first comment (the HOWTO's section on comments).</summary>
    public const int MostComment = 1250;

    /// <summary>The longest document title LinkedIn keeps whole.</summary>
    public const int MostTitle = 58;

    /// <summary>
    /// The commentary for <paramref name="feed"/>: every reserved character escaped, except a hashtag, written as
    /// <c>{hashtag|\#|Word}</c>. A hashtag is a # at the start or after white space, followed by letters, digits or
    /// underscores with at least one letter; any other # ("C#", "issue #12", "#1") is text.
    /// </summary>
    /// <param name="feed">The feed text as the chat saved it.</param>
    public static string Commentary(string feed)
    {
        var text = new StringBuilder(feed.Length + 32);
        int at = 0;
        while (at < feed.Length)
        {
            if (feed[at] == '#' && (at == 0 || char.IsWhiteSpace(feed[at - 1])) && HashtagWord(feed, at + 1) is { Length: > 0 } word)
            {
                text.Append(@"{hashtag|\#|").Append(Escape(word)).Append('}');
                at += 1 + word.Length;
                continue;
            }
            char c = feed[at++];
            if (Reserved.Contains(c, StringComparison.Ordinal))
            {
                text.Append('\\');
            }
            text.Append(c);
        }
        return text.ToString();
    }

    /// <summary>Every reserved character with its backslash, nothing else changed.</summary>
    /// <param name="plain">Text meant as text.</param>
    public static string Escape(string plain)
    {
        var text = new StringBuilder(plain.Length + 8);
        foreach (char c in plain)
        {
            if (Reserved.Contains(c, StringComparison.Ordinal))
            {
                text.Append('\\');
            }
            text.Append(c);
        }
        return text.ToString();
    }

    /// <summary>The hashtag's word starting at <paramref name="from"/>: letters, digits and underscores with at least one letter; empty when there is none.</summary>
    private static string HashtagWord(string feed, int from)
    {
        int end = from;
        bool letter = false;
        while (end < feed.Length && Rune.TryGetRuneAt(feed, end, out var rune) && (Rune.IsLetterOrDigit(rune) || rune.Value == '_'))
        {
            letter |= Rune.IsLetter(rune);
            end += rune.Utf16SequenceLength;
        }
        return letter ? feed[from..end] : "";
    }
}
