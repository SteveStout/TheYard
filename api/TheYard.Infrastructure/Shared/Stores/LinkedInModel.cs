// The model for LinkedIn posting's three tables (ADR: LinkedIn posting through the self-serve API), beside the blog's:
// blog.LinkedInConnection, blog.LinkedInState and blog.LinkedInPost, in the blog schema on SQL Server so no new schema
// or grant is needed; plain tables of the same names on SQLite, with their instants kept as UTC ticks there.
using Microsoft.EntityFrameworkCore;

namespace TheYard.Infrastructure.Shared.Stores;

/// <summary>LinkedIn posting's part of the relational model.</summary>
public static class LinkedInModel
{
    /// <summary>The three tables.</summary>
    internal static void ConfigureLinkedIn(ModelBuilder model, bool sqlServer)
    {
        string? schema = sqlServer ? "blog" : null;
        if (!sqlServer)
        {
            UtcTicks(model.Entity<LinkedInConnectionRow>().Property(row => row.ExpiresAt));
            UtcTicks(model.Entity<LinkedInConnectionRow>().Property(row => row.ConnectedAt));
            UtcTicks(model.Entity<LinkedInConnectionRow>().Property(row => row.UpdatedAt));
            UtcTicks(model.Entity<LinkedInStateRow>().Property(row => row.ExpiresAt));
            model.Entity<LinkedInPostRow>().Property(row => row.PostedAt)
                .HasConversion(value => value == null ? (long?)null : value.Value.UtcTicks, ticks => ticks == null ? null : new DateTimeOffset(ticks.Value, TimeSpan.Zero));
            UtcTicks(model.Entity<LinkedInPostRow>().Property(row => row.UpdatedAt));
        }
        model.Entity<LinkedInConnectionRow>(connection =>
        {
            connection.ToTable("LinkedInConnection", schema);
            connection.HasKey(row => row.Id);
            connection.Property(row => row.Id).ValueGeneratedNever();
            connection.Property(row => row.OwnerSub).HasMaxLength(100);
            connection.Property(row => row.OwnerName).HasMaxLength(200);
            connection.Property(row => row.Nonce).HasMaxLength(12);
            connection.Property(row => row.Scopes).HasMaxLength(200).IsUnicode(false);
            connection.Property(row => row.CommentRoute).HasMaxLength(8).IsUnicode(false);
        });
        model.Entity<LinkedInStateRow>(state =>
        {
            state.ToTable("LinkedInState", schema);
            state.HasKey(row => row.StateHash);
            state.Property(row => row.StateHash).HasMaxLength(32).IsFixedLength();
            state.Property(row => row.Mode).HasMaxLength(10).IsUnicode(false);
            state.Property(row => row.CookieHash).HasMaxLength(32).IsFixedLength();
        });
        model.Entity<LinkedInPostRow>(post =>
        {
            post.ToTable("LinkedInPost", schema);
            post.HasKey(row => row.PostId);
            post.Property(row => row.PostId).ValueGeneratedNever();
            post.Property(row => row.DocumentTitle).HasMaxLength(58);
            post.Property(row => row.CarouselPdf).HasMaxLength(200);
            post.Property(row => row.Status).HasMaxLength(8).IsUnicode(false);
            post.Property(row => row.DocumentUrn).HasMaxLength(200);
            post.Property(row => row.ShareUrn).HasMaxLength(200);
            post.Property(row => row.CommentState).HasMaxLength(8).IsUnicode(false);
            post.Property(row => row.LastError).HasMaxLength(400);
            post.HasOne<PostRow>().WithMany().HasForeignKey(row => row.PostId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    /// <summary>Keeps an instant as its UTC ticks, read back at offset zero.</summary>
    private static void UtcTicks(Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder<DateTimeOffset> instant) =>
        instant.HasConversion(value => value.UtcTicks, ticks => new DateTimeOffset(ticks, TimeSpan.Zero));
}
