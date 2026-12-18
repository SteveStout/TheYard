namespace JobHunt.Domain.Shared.Mail;

/// <summary>
/// A switch the Function reads from J:\dispatch\SWITCHES.md, the "Share switches" section, as well as from its app
/// settings: the box cannot write an app setting without a second sign-in factor, so a switch Steve approved is set by a
/// line on the share instead. A line is "NAME: value" or "NAME=value", backticks and a list mark allowed, and its first
/// word must be on, shadow or off; a sentence about the switch is read past.
/// </summary>
public static class ShareSwitch
{
    /// <summary>The switches file on the share.</summary>
    public const string File = "dispatch/SWITCHES.md";

    /// <summary>The first "NAME: on|shadow|off" line's value, lowercase, or null when the file has none.</summary>
    /// <param name="switches">The switches file's text, empty when it is not on the share.</param>
    /// <param name="name">The switch's name, matched in any case.</param>
    public static string? Value(string? switches, string name)
    {
        foreach (string raw in (switches ?? string.Empty).Split('\n'))
        {
            string line = raw.Replace("`", string.Empty, StringComparison.Ordinal).Trim().TrimStart('-', '*', ' ');
            if (!line.StartsWith(name, StringComparison.OrdinalIgnoreCase) || line.Length <= name.Length || line[name.Length] is not (':' or '='))
            {
                continue;
            }
            string word = line[(name.Length + 1)..].Trim().Split(' ', '\t', '.', ',', ';')[0].ToLowerInvariant();
            if (word is "on" or "shadow" or "off")
            {
                return word;
            }
        }
        return null;
    }

    /// <summary>
    /// The switch's value: the app setting when it is set at all, so a setting written in Azure always wins; otherwise the
    /// share's line; null when neither has one, which each caller reads as its own default.
    /// </summary>
    /// <param name="setting">The app setting's value, null or blank when absent.</param>
    /// <param name="switches">The switches file's text.</param>
    /// <param name="name">The switch's name.</param>
    public static string? Setting(string? setting, string? switches, string name) =>
        string.IsNullOrWhiteSpace(setting) ? Value(switches, name) : setting.Trim();
}
