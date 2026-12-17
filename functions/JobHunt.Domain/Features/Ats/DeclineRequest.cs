using System.Globalization;
using System.Text.Json;

namespace JobHunt.Domain.Features.Ats;

/// <summary>What the drafter wrote beside the marker for a decided no, or the screen for a RED one.</summary>
/// <param name="Class">The class.</param>
/// <param name="Role">The role title as the sender wrote it.</param>
/// <param name="FirstName">The person's first name.</param>
/// <param name="Quote">The sentence of the message that shows the class, quoted; for RED, the screen's reason.</param>
public sealed record DeclineRequest(DeclineClass Class, string Role, string FirstName, string Quote)
{
    /// <summary>The thread's subject, kept only for a RED decline, which has no marker.</summary>
    public string Subject { get; init; } = "";

    /// <summary>The message's Message-ID, kept only for a RED decline.</summary>
    public string InReplyTo { get; init; } = "";

    /// <summary>The thread, the address and the name, kept only for a RED decline.</summary>
    public string Thread { get; init; } = "";

    /// <summary>The address the decline goes to, kept only for a RED decline.</summary>
    public string To { get; init; } = "";

    /// <summary>The sender's display name, kept only for a RED decline.</summary>
    public string Name { get; init; } = "";

    /// <summary>P: what the pitch offers, plainly ("a financial advisor").</summary>
    public string Offer { get; init; } = "";

    /// <summary>R: the channel the role was talked about on before ("email").</summary>
    public string Channel { get; init; } = "";

    /// <summary>R: his earlier reason, restated from his own sent words.</summary>
    public string Reason { get; init; } = "";

    /// <summary>R: the condition his earlier pass named, or empty.</summary>
    public string Condition { get; init; } = "";

    /// <summary>R: the tracker Count of the row holding his earlier pass.</summary>
    public string Earlier { get; init; } = "";

    /// <summary>H: the days a week on site the sender states, 0 for an onsite role with no days named.</summary>
    public int Days { get; init; }

    /// <summary>H: the place as the sender writes it.</summary>
    public string Place { get; init; } = "";

    /// <summary>B: the pay exactly as the sender wrote it ("$60 an hour", "$130K to $160K"), copied from the quote.</summary>
    public string Figure { get; init; } = "";

    /// <summary>B: the sentence of the message stating days in person or on site, copied exactly, or empty.</summary>
    public string Onsite { get; init; } = "";

    /// <summary>B: the company the role is at, as the thread writes it ("Fenn/Morrow"), or empty.</summary>
    public string Client { get; init; } = "";

    /// <summary>B on LinkedIn: true when the item read a message of Steve's in the conversation (email reads its thread itself).</summary>
    public bool SteveWrote { get; init; }

    /// <summary>LinkedIn: the conversation's address as the drafter read it, for the box's sending lane.</summary>
    public string ThreadUrl { get; init; } = "";

    /// <summary>The file beside the marker: the drafter's for A, B, P, R and H, the pass's own for C.</summary>
    /// <param name="id">The Gmail message id.</param>
    public static string Path(string id) => $"{ReplyDraft.Folder}/{id}.decline.json";

    /// <summary>Written when a decided no was held by a gate in `on`: the reason, and the draft item is written instead.</summary>
    /// <param name="id">The Gmail message id.</param>
    public static string HeldPath(string id) => $"{ReplyDraft.Folder}/{id}.decline.held";

    /// <summary>
    /// The file read, or null when it does not read: a JSON object with class "A", "B", "P", "R", "H" or "C", first_name and
    /// quote, each a non-empty string; role for A and B, and figure for B (onsite, client and steve_wrote when they apply); offer for P; channel, reason and earlier for R; place for H (days
    /// a number, or none); for C the thread fields too. A drafter's file naming C is not read: only the pass hands a
    /// message over as RED.
    /// </summary>
    /// <param name="json">The file's text.</param>
    /// <param name="drafter">True for a file the drafter wrote.</param>
    public static DeclineRequest? Read(string json, bool drafter = true)
    {
        try
        {
            using var doc = JsonDocument.Parse(json ?? string.Empty);
            var root = doc.RootElement;
            JsonElement v = default;
            bool has(string name) => root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out v);
            string Field(string name) => has(name) && v.ValueKind == JsonValueKind.String ? v.GetString()!.Trim() : string.Empty;
            bool steve = has("steve_wrote") && (v.ValueKind == JsonValueKind.True || (v.ValueKind == JsonValueKind.String && string.Equals(v.GetString(), "true", StringComparison.OrdinalIgnoreCase)));
            int days = has("days") && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int n) ? n
                : int.TryParse(Field("days"), NumberStyles.None, CultureInfo.InvariantCulture, out int m) ? m : 0;
            DeclineClass? kind = Field("class").ToUpperInvariant() switch
            {
                "A" => DeclineClass.OffTarget,
                "B" => DeclineClass.Rate,
                "P" => DeclineClass.Pitch,
                "R" => DeclineClass.Repeat,
                "H" => DeclineClass.InPerson,
                "C" when !drafter => DeclineClass.Red,
                _ => null,
            };
            bool whole = kind switch
            {
                DeclineClass.Pitch => Field("offer").Length > 0,
                DeclineClass.Repeat => Field("channel").Length > 0 && Field("reason").Length > 0 && Field("earlier").Length > 0,
                DeclineClass.InPerson => Field("place").Length > 0 && days is >= 0 and <= 5,
                DeclineClass.Rate => Field("role").Length > 0 && Field("figure").Length > 0,
                null => false,
                _ => Field("role").Length > 0,
            };
            return kind is { } k && whole && Field("first_name").Length > 0 && Field("quote").Length > 0
                ? new DeclineRequest(k, Field("role"), Field("first_name"), Field("quote"))
                {
                    Subject = Field("subject"), InReplyTo = Field("in_reply_to"), Thread = Field("thread"), To = Field("to"), Name = Field("name"),
                    Offer = Field("offer"), Channel = Field("channel"), Reason = Field("reason"), Condition = Field("condition"), Earlier = Field("earlier"),
                    Days = days, Place = Field("place"), ThreadUrl = Field("thread_url"),
                    Figure = Field("figure"), Onsite = Field("onsite"), Client = Field("client"), SteveWrote = steve,
                }
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The file's text, for the pass's own RED file.</summary>
    public string Json() => JsonSerializer.Serialize(new Dictionary<string, string>
    {
        ["class"] = DeclineTemplate.Letter(Class), ["role"] = Role, ["first_name"] = FirstName, ["quote"] = Quote,
        ["subject"] = Subject, ["in_reply_to"] = InReplyTo, ["thread"] = Thread, ["to"] = To, ["name"] = Name,
    });
}
