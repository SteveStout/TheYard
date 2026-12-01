// The model for the Foreman's four tables (ADR: The Foreman gets a model). Its own type, called from
// YardDbContext.OnModelCreating, so the Foreman's tables change here and nowhere else. On SQL Server they sit in the
// foreman schema the SQL project declares; SQLite has no schemas, so there they are plain tables of the same names.
using Microsoft.EntityFrameworkCore;

namespace TheYard.Infrastructure.Shared.Stores;

/// <summary>The Foreman's tables' part of the relational model.</summary>
public static class ForemanModel
{
    // #region foreman-model
    /// <summary>The Foreman's tables, in the foreman schema on SQL Server.</summary>
    /// <param name="model">The model being built.</param>
    /// <param name="sqlServer">True on SQL Server, false on SQLite.</param>
    internal static void Configure(ModelBuilder model, bool sqlServer)
    {
        string? schema = sqlServer ? "foreman" : null;
        model.Entity<ForemanRunRow>(run =>
        {
            run.ToTable("Run", schema);
            run.HasKey(row => row.Night);
            run.Property(row => row.Status).HasMaxLength(10).IsUnicode(false);
            run.Property(row => row.Version).HasMaxLength(40);
            run.Property(row => row.TraceId).HasMaxLength(64).IsUnicode(false);
            run.Property(row => row.Note).HasMaxLength(400);
            Price(run.Property(row => row.PriceIn));
            Price(run.Property(row => row.PriceCached));
            Price(run.Property(row => row.PriceOut));
        });
        model.Entity<ForemanFindingRow>(finding =>
        {
            finding.ToTable("Finding", schema);
            finding.HasKey(row => row.Id);
            finding.Property(row => row.Text).HasMaxLength(400);
            finding.HasIndex(row => new { row.Night, row.Ordinal }).HasDatabaseName("IX_Finding_Night");
            finding.HasOne<ForemanRunRow>().WithMany().HasForeignKey(row => row.Night).OnDelete(DeleteBehavior.NoAction);
        });
        model.Entity<ForemanGradeRow>(grade =>
        {
            grade.ToTable("Grade", schema);
            grade.HasKey(row => row.Id);
            grade.Property(row => row.Verdict).HasMaxLength(16).IsUnicode(false);
            grade.Property(row => row.RealCause).HasMaxLength(400);
            grade.HasIndex(row => row.FindingId).HasDatabaseName("IX_Grade_FindingId");
            grade.HasOne<ForemanFindingRow>().WithMany().HasForeignKey(row => row.FindingId).OnDelete(DeleteBehavior.NoAction);
        });
        model.Entity<ForemanPriceRow>(price =>
        {
            price.ToTable("Price", schema);
            price.HasKey(row => row.Id);
            price.Property(row => row.Id).ValueGeneratedNever();
            Price(price.Property(row => row.PriceIn));
            Price(price.Property(row => row.PriceCached));
            Price(price.Property(row => row.PriceOut));
        });
    }
    // #endregion foreman-model

    private static void Price(Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder<decimal> price) => price.HasPrecision(9, 4);
}
