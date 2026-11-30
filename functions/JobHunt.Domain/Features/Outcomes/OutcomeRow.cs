using System.Globalization;
using System.Text.RegularExpressions;
using JobHunt.Domain.Shared.Tracker;

namespace JobHunt.Domain.Features.Outcomes;

/// <summary>
/// One tracker row as the outcomes pass reads it: its Count and day, its cells, its opening with any leading bracketed
/// fix stamp taken off, the Gmail message and thread ids, requisition ids and Counts its Notes name, and what kind of row
/// it is. Reading only: a row is never changed.
/// </summary>
/// <param name="Count">The row's Count.</param>
/// <param name="Day">Its Date cell read as M/d/yyyy or yyyy-MM-dd, or null for a cell that is neither.</param>
/// <param name="Cells">The seven cells as written.</param>
/// <param name="Opening">The Notes with leading bracketed stamps taken off.</param>
public sealed partial record OutcomeRow(int Count, DateOnly? Day, IReadOnlyList<string> Cells, string Opening)
{
    /// <summary>The Person cell.</summary>
    public string Person => Cells[1];

    /// <summary>The Company cell.</summary>
    public string Company => Cells[2];

    /// <summary>The Communication cell.</summary>
    public string Communication => Cells[3];

    /// <summary>The Notes cell as written.</summary>
    public string Notes => Cells[6];

    /// <summary>Every Gmail message id the Notes name (sixteen hex characters), in order, thread ids included.</summary>
    public IReadOnlyList<string> GmailIds => OutcomeRowText.GmailIds(Notes);

    /// <summary>The Gmail thread ids the Notes name after the word thread.</summary>
    public IReadOnlyList<string> ThreadIds => OutcomeRowText.ThreadIds(Notes);

    /// <summary>The first requisition id the Notes name, upper case with no hyphen, or null.</summary>
    public string? ReqId => OutcomeRowText.ReqId(Notes);

    /// <summary>The Counts the Notes name as this row's own application, rejection or close ("applied 9/1, Count 12").</summary>
    public IReadOnlyList<int> BackRefs => OutcomeRowText.BackRefs(Notes);

    /// <summary>Every other Count the Notes mention: a candidate for the model, never a link.</summary>
    public IReadOnlyList<int> BareCounts => [.. OutcomeRowText.Counts(Notes).Except(BackRefs).Where(c => c != Count)];

    /// <summary>The row reads from the seven cells; null for a header, a short row or a Count that is not a number.</summary>
    public static OutcomeRow? Read(string[] cells)
    {
        if (cells.Length < 7 || !int.TryParse(TrackerCsvText.Digits(cells[0]), NumberStyles.Integer, CultureInfo.InvariantCulture, out int count) || count <= 0)
        {
            return null;
        }
        return new OutcomeRow(count, ReadDay(cells[4]), cells, OutcomeRowText.Unstamped(cells[6]));
    }

    /// <summary>A Date cell as a day: M/d/yyyy, MM/dd/yyyy or yyyy-MM-dd; null for anything else.</summary>
    public static DateOnly? ReadDay(string? cell) =>
        DateOnly.TryParseExact((cell ?? string.Empty).Trim(), ["M/d/yyyy", "MM/dd/yyyy", "yyyy-MM-dd"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;

    /// <summary>
    /// True when the row is an application: TrackerRows.IsApplication accepts it, and its opening says so rather than
    /// mentioning one (a send, an inbound, a receipt, a status or a follow-up that names an application is not one).
    /// </summary>
    public bool IsApplication =>
        TrackerRows.IsApplication([.. Cells]) && !NotAnApplication().IsMatch(Opening)
        && TrackerRows.Channel(Opening, Communication) is null
        && (Applied().IsMatch(Opening.Length > 80 ? Opening[..80] : Opening) || Person.Trim().Equals("Application", StringComparison.OrdinalIgnoreCase));

    /// <summary>True when the row books a call: the funnel's booked opening, read past a leading fix stamp.</summary>
    public bool IsBooked => Booked().IsMatch(Opening);

    /// <summary>Any sign of a booked call: a booked or scheduled call, a calendar or Calendly notice, an invite.</summary>
    public bool HasBookingSign => BookingSign().IsMatch(Notes);

    /// <summary>True when a person wrote in: the opening reads INBOUND or a received email, and the Person cell names someone.</summary>
    public bool IsHumanInbound => Inbound().IsMatch(Opening) && !Machine().IsMatch(Person);

    /// <summary>True for a generic rejection a sweep or a lane logged: no reason in it.</summary>
    public bool IsGenericRejection => Rejection().IsMatch(Opening) && Generic().IsMatch(Opening.Length > 200 ? Opening[..200] : Opening);

    /// <summary>True for a rejection that may carry a reason: the model reads it.</summary>
    public bool IsReasonedRejection => Rejection().IsMatch(Opening) && !IsGenericRejection;

    /// <summary>True for a decision row that closes the process as silent.</summary>
    public bool IsClosedSilent => Opening.StartsWith("STATUS: CLOSED-SILENT", StringComparison.OrdinalIgnoreCase);

    /// <summary>True when the opening is a withdrawal by Steve: WITHDRAWN, WITHDREW or closed by Steve.</summary>
    public bool IsWithdrawal => Withdrawal().IsMatch(Opening.Length > 80 ? Opening[..80] : Opening);

    /// <summary>True when the Notes carry cancel, filled, closed, hold or paused wording.</summary>
    public bool HasEndingWords => Ending().IsMatch(Notes);

    /// <summary>True for a row that is never an opportunity: a post, a record that is not a send, or a decision note with no company.</summary>
    public bool IsPostOrRecord => PostOrRecord().IsMatch(Opening) || Company.TrimStart().StartsWith("LinkedIn post", StringComparison.OrdinalIgnoreCase);

    /// <summary>The role the row names, read by OpportunityKeys; empty when none is found.</summary>
    public string Role => OpportunityKeys.RoleIn(Opening);

    [GeneratedRegex(@"^(?:\W*)(?:RECEIPT|ATS RECEIPT|APPLICATION RECEIPT|APPLICATION FOLLOW|REJECT|ATS REJECT|STATUS|INBOUND|REPLY|FOLLOW|CONNECTION|INVITE|NOT\b|QUEUED|BACKFILL|DRAFT|ROUND \d+ AVAILABILITY)", RegexOptions.IgnoreCase)]
    private static partial Regex NotAnApplication();

    [GeneratedRegex(@"\b(?:submitted|applied|application submitted|easy apply)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Applied();

    [GeneratedRegex(@"^(?:INTERVIEW BOOKED|CALL BOOKED|SCREEN BOOKED|BOOKED|(?:ROUND \d+ )?INTERVIEW SCHEDULED)\b")]
    private static partial Regex Booked();

    [GeneratedRegex(@"\b(?:booked|scheduled|calendly|calendar invite|invite\.ics|interview request|phone screen|recruiter screen)\b", RegexOptions.IgnoreCase)]
    private static partial Regex BookingSign();

    [GeneratedRegex(@"^(?:INBOUND|Email received|REPLY RECEIVED|RECEIVED)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Inbound();

    [GeneratedRegex(@"^\s*(?:NA|N/A|none|Application|)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex Machine();

    [GeneratedRegex(@"^(?:ATS )?REJECT(?:ION|ED)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Rejection();

    [GeneratedRegex(@"\bgeneric\b|\bno (?:real )?reason\b|\bauto-?rejection\b", RegexOptions.IgnoreCase)]
    private static partial Regex Generic();

    [GeneratedRegex(@"^(?:WITHDRAWN|WITHDREW)\b|\bclosed by Steve\b", RegexOptions.IgnoreCase)]
    private static partial Regex Withdrawal();

    [GeneratedRegex(@"\b(?:cancel\w*|filled|closed|on hold|hold|paused|freeze|frozen|no longer)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Ending();

    [GeneratedRegex(@"^(?:LINKEDIN FEED POST|LINKEDIN POST|NOT A SEND|Record, not a send)|\bRecord, not a send\b|^NOT A SEND\b", RegexOptions.IgnoreCase)]
    private static partial Regex PostOrRecord();
}
