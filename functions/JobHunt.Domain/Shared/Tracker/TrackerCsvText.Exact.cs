using System.Text;

namespace JobHunt.Domain.Shared.Tracker;

/// <summary>
/// The tracker's CSV read character for character, as Python's csv.reader reads it. TextFieldParser, which Parse
/// keeps for the merger, drops an empty line inside a quoted field ("a\n\nb" reads "a\nb"), so a cell copied out
/// of the master through it is not the cell the master holds. The Sheet mirror copies cells, so it reads this way.
/// </summary>
public static partial class TrackerCsvText
{
    /// <summary>
    /// Every record of the text with each field exactly as written between its quotes: line breaks, empty lines,
    /// commas and doubled quotes inside a quoted field are kept, and an empty line between records is skipped.
    /// A quote that is not at a field's start, or a stray character after a closing quote, is kept as text.
    /// </summary>
    /// <param name="text">The CSV, a byte order mark already removed.</param>
    public static List<string[]> ParseExact(string text)
    {
        var rows = new List<string[]>();
        var fields = new List<string>();
        var field = new StringBuilder();
        bool quoted = false, started = false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (quoted)
            {
                if (c != '"')
                {
                    field.Append(c);
                }
                else if (i + 1 < text.Length && text[i + 1] == '"')
                {
                    field.Append('"');
                    i++;
                }
                else
                {
                    quoted = false;
                }
                continue;
            }
            switch (c)
            {
                case '"' when field.Length == 0:
                    quoted = true;
                    started = true;
                    break;
                case ',':
                    fields.Add(field.ToString());
                    field.Clear();
                    started = true;
                    break;
                case '\r' or '\n':
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                    {
                        i++;
                    }
                    EndRecord(rows, fields, field, ref started);
                    break;
                default:
                    field.Append(c);
                    started = true;
                    break;
            }
        }
        EndRecord(rows, fields, field, ref started);
        return rows;
    }

    private static void EndRecord(List<string[]> rows, List<string> fields, StringBuilder field, ref bool started)
    {
        if (started || field.Length > 0)
        {
            fields.Add(field.ToString());
            rows.Add([.. fields]);
        }
        fields.Clear();
        field.Clear();
        started = false;
    }
}
