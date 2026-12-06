using Microsoft.Data.SqlClient;

namespace JobHunt.Infrastructure.Features.Campaign;

/// <summary>One row of <see cref="CampaignSql.Since"/> as a <see cref="LoggedEmail"/>: the 30-day rule's columns and the follow-up's.</summary>
internal static class SqlLoggedEmail
{
    /// <summary>The row the reader stands on.</summary>
    internal static LoggedEmail Read(SqlDataReader reader) => new(
        reader.GetInt64(0), reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetString(2), reader.GetString(3),
        DateOnly.FromDateTime(reader.GetDateTime(4)), reader.GetBoolean(5))
    {
        To = reader.GetString(6),
        Touch = reader.GetByte(7),
        Template = reader.GetString(8) + "-" + reader.GetString(9),
        Subject = reader.GetString(10),
        ThreadId = reader.IsDBNull(11) ? null : reader.GetString(11),
        RfcMessageId = reader.IsDBNull(12) ? null : reader.GetString(12),
        Bounced = reader.GetBoolean(13),
        ReplyAt = reader.IsDBNull(14) ? null : reader.GetDateTimeOffset(14),
        SentAt = reader.GetDateTimeOffset(15),
    };
}
