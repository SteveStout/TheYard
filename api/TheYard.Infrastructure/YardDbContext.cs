// YardDbContext holds the tables and the model: how each row maps to its table on either provider,
// and why the two providers differ where they do. The parts of the model with jobs of their own are
// types beside it in Shared/Stores, each called from OnModelCreating:
//   YardColumns.cs     the named column widths and the auction-start converter
//   StandingsModel.cs  the Standings table
//   CatalogueModel.cs  the Catalogue table, the hundred thousand the store pages, and its words
//   BlogModel.cs       the blog's five tables
//   ActivityModel.cs   the activity counters
//   CostModel.cs       the kept bill
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using TheYard.Infrastructure.Shared.Stores;

namespace TheYard.Infrastructure;

/// <summary>
/// The relational store (ADR: The relational store, ADR: The SQL Server
/// backend). Three tables of its own, plus Identity's: the seed catalogue, the
/// photo manifest, and the bids, which are the only rows in here that change
/// after startup.
///
/// The context lives in Infrastructure because it is an adapter. Nothing above
/// this layer references EF Core except the composition root, which is the one
/// place that is supposed to: wiring an adapter means naming it. Application
/// and Domain do not, and the three ports they read through are the same three
/// whether Azure SQL Database is underneath them, a SQLite file is, or a pair
/// of JSON files is.
///
/// One model, two providers. The differences are real and they are all in
/// <see cref="OnModelCreating"/>, guarded by <c>IsSqlServer()</c>: a
/// <c>rowversion</c> column, a clustered index chosen for the query the
/// catalogue actually runs, and two column types SQLite does not have. That is
/// also why migrations are generated per provider into their own assemblies:
/// the two models are not the same model, so they cannot share one snapshot.
/// </summary>
public sealed class YardDbContext(DbContextOptions<YardDbContext> options)
    : IdentityDbContext<YardUser>(options)
{
    /// <summary>The 200-record seed catalogue. Read whole, once, at startup.</summary>
    public DbSet<VehicleRow> Vehicles => Set<VehicleRow>();

    /// <summary>The vendored stock-photo manifest. Read whole, once, at startup.</summary>
    public DbSet<PhotoRow> Photos => Set<PhotoRow>();

    /// <summary>One buyer's standing on one vehicle. The only table that changes after startup.</summary>
    public DbSet<BidRow> Bids => Set<BidRow>();

    /// <summary>One standing per vehicle, the price everybody's bids are measured against.</summary>
    public DbSet<StandingRow> Standings => Set<StandingRow>();

    /// <summary>Requests per store per UTC hour (ADR: Site activity, and the line an address does not cross).</summary>
    public DbSet<ActivityHourRow> ActivityHours => Set<ActivityHourRow>();

    /// <summary>Requests per visitor token per store per UTC day, behind a key on the way out.</summary>
    public DbSet<ActivityVisitorRow> ActivityVisitors => Set<ActivityVisitorRow>();

    /// <summary>All hundred thousand vehicles with their slot, read a page at a time.</summary>
    public DbSet<CatalogueRow> Catalogue => Set<CatalogueRow>();

    /// <summary>Every word of every vehicle's searchable text, one row each, what a typed word is sought in.</summary>
    public DbSet<CatalogueWordRow> CatalogueWords => Set<CatalogueWordRow>();

    /// <summary>The blog's posts.</summary>
    public DbSet<PostRow> Posts => Set<PostRow>();

    /// <summary>The posts' images.</summary>
    public DbSet<PostImageRow> PostImages => Set<PostImageRow>();

    /// <summary>The posts' tags.</summary>
    public DbSet<PostTagRow> PostTags => Set<PostTagRow>();

    /// <summary>The read log.</summary>
    public DbSet<PostViewRow> PostViews => Set<PostViewRow>();

    /// <summary>The event log.</summary>
    public DbSet<PostEventRow> PostEvents => Set<PostEventRow>();

    // #region model
    /// <summary>
    /// The model for both providers: Identity's tables with their keys
    /// narrowed, the catalogue, the photos, the bids and the activity
    /// counters, with the SQL Server only parts behind one flag.
    /// </summary>
    protected override void OnModelCreating(ModelBuilder model)
    {
        // Identity's own tables first. Skipping this call is the classic way to
        // get a context that compiles, migrates, and has nowhere to put a user.
        base.OnModelCreating(model);

        // The two providers differ in what they can express, not in what the
        // application means. Everything below that is inside this flag is a
        // SQL Server feature SQLite has no equivalent for.
        bool sqlServer = Database.IsSqlServer();

        // Identity's key columns, narrowed from its default of 450. A clustered
        // index key is capped at 900 bytes on SQL Server and nvarchar(450) is
        // 900 bytes on its own, so Identity's own composite keys are over the
        // cap out of the box: at the default widths PK_AspNetUserTokens is
        // 2,700 bytes and PK_Bids is 1,028, each of which fails an insert on a
        // long enough value. The ids this
        // application creates are GUIDs. The widths here exist to match
        // api/TheYard.Database, which is the authority, and a test holds them
        // to it (ADR: Data first, and the database in source control).
        model.Entity<YardUser>().Property(user => user.Id).HasMaxLength(YardColumns.IdentityKeyLength);
        model.Entity<IdentityRole>().Property(role => role.Id).HasMaxLength(YardColumns.IdentityKeyLength);
        model.Entity<IdentityUserClaim<string>>().Property(claim => claim.UserId).HasMaxLength(YardColumns.IdentityKeyLength);
        model.Entity<IdentityRoleClaim<string>>().Property(claim => claim.RoleId).HasMaxLength(YardColumns.IdentityKeyLength);
        model.Entity<IdentityUserLogin<string>>(login =>
        {
            login.Property(row => row.LoginProvider).HasMaxLength(YardColumns.IdentityKeyLength);
            login.Property(row => row.ProviderKey).HasMaxLength(YardColumns.IdentityKeyLength);
            login.Property(row => row.UserId).HasMaxLength(YardColumns.IdentityKeyLength);
        });
        model.Entity<IdentityUserRole<string>>(role =>
        {
            role.Property(row => row.UserId).HasMaxLength(YardColumns.IdentityKeyLength);
            role.Property(row => row.RoleId).HasMaxLength(YardColumns.IdentityKeyLength);
        });
        model.Entity<IdentityUserToken<string>>(token =>
        {
            token.Property(row => row.UserId).HasMaxLength(YardColumns.IdentityKeyLength);
            token.Property(row => row.LoginProvider).HasMaxLength(YardColumns.IdentityKeyLength);
            token.Property(row => row.Name).HasMaxLength(YardColumns.IdentityKeyLength);
        });

        model.Entity<VehicleRow>(vehicle =>
        {
            vehicle.ToTable("Vehicles");

            // Natural keys throughout. A vehicle already has an id the rest of
            // the system uses, a photo already has a unique file name, and a
            // bid is one per buyer per vehicle by definition, so a surrogate
            // key here would be a second identity to keep in step with the
            // first.
            vehicle.HasKey(row => row.Id);

            // Insertion order, kept explicitly. The synthetic scale-up expands
            // the seed catalogue deterministically from its order, so a set
            // that came back in a different order would be a different hundred
            // thousand vehicles. A table has no order of its own; this column
            // is what makes the answer the same every time.
            vehicle.Property(row => row.Seq).IsRequired();
            vehicle.HasIndex(row => row.Seq).IsUnique();

            // Which index is clustered is not decided here. On SQL Server the
            // physical design belongs to the SQL project, which puts the
            // clustered index on Seq because that is the only column this table
            // is ever read in order of, and leaves the primary key
            // nonclustered. This model maps to that schema and does not build it
            // (ADR: Data first, and the database in source control).

            vehicle.Property(row => row.Id).HasMaxLength(YardColumns.IdLength);

            // Seventeen characters, from a defined alphabet, by ISO 3779. This
            // is the one string in the catalogue whose length and character set
            // are fixed by a standard rather than by whatever the dataset
            // happens to hold, so it is the one that gets varchar rather than
            // nvarchar. Not fixed-length: nchar pads on read, and a padded
            // string would stop matching the record it came from.
            vehicle.Property(row => row.Vin).HasMaxLength(17).IsUnicode(false);

            vehicle.Property(row => row.Make).HasMaxLength(64);
            vehicle.Property(row => row.Model).HasMaxLength(64);
            vehicle.Property(row => row.Trim).HasMaxLength(64);
            vehicle.Property(row => row.BodyStyle).HasMaxLength(32);
            vehicle.Property(row => row.ExteriorColor).HasMaxLength(32);
            vehicle.Property(row => row.InteriorColor).HasMaxLength(32);
            vehicle.Property(row => row.Engine).HasMaxLength(128);
            vehicle.Property(row => row.Transmission).HasMaxLength(64);
            vehicle.Property(row => row.Drivetrain).HasMaxLength(16);
            vehicle.Property(row => row.FuelType).HasMaxLength(32);
            vehicle.Property(row => row.ConditionReport).HasMaxLength(1024);
            vehicle.Property(row => row.TitleStatus).HasMaxLength(32);
            vehicle.Property(row => row.Province).HasMaxLength(64);
            vehicle.Property(row => row.City).HasMaxLength(64);
            vehicle.Property(row => row.SellingDealership).HasMaxLength(128);
            vehicle.Property(row => row.Lot).HasMaxLength(32);

            if (sqlServer)
            {
                // A grade between 1.0 and 5.0 to one decimal place. `float` can
                // represent 2.7 only approximately, and this number is compared
                // and displayed rather than accumulated, so the exact type is
                // the right one. The CLR property stays `double` because that is
                // what the domain record uses and the persistence layer does not
                // get to change the domain's shape.
                vehicle.Property(row => row.ConditionGrade).HasConversion<decimal>().HasPrecision(3, 1);

                // An instant, stored as an instant. The dataset carries it as
                // `2026-04-05T19:00:00`, which is a local wall-clock time with no
                // zone, so `datetime2(0)` is exactly the type for it: seconds
                // precision, no offset, and sortable and comparable in the
                // database rather than only in C#. The property stays a string
                // for the same reason the grade stays a double.
                vehicle.Property(row => row.AuctionStart)
                    .HasConversion(YardColumns.AuctionStartToDateTime)
                    .HasColumnType("datetime2(0)");
            }

            // DamageNotes and Images are primitive collections: EF stores each
            // as a JSON array in one column. They are read and written whole and
            // never queried into, which is the case a JSON column is for. The
            // day something filters on a damage note is the day this becomes a
            // table, and not before (ADR: The SQL Server backend).
        });

        model.Entity<PhotoRow>(photo =>
        {
            photo.ToTable("Photos");
            photo.HasKey(row => row.File);
            photo.Property(row => row.Seq).IsRequired();
            photo.HasIndex(row => row.Seq).IsUnique();

            photo.Property(row => row.File).HasMaxLength(128);
            photo.Property(row => row.Style).HasMaxLength(32);
            photo.Property(row => row.Title).HasMaxLength(256);
        });

        model.Entity<BidRow>(bid =>
        {
            bid.ToTable("Bids");

            // A bid belongs to a person and to a vehicle, and one person has one
            // standing bid per vehicle, so the pair is the key
            // (ADR: Accounts and per-user bids).
            bid.HasKey(row => new { row.UserId, row.VehicleId });

            // Identity's key column is nvarchar(450) on SQL Server, and a
            // foreign key has to match the column it points at.
            bid.Property(row => row.UserId).HasMaxLength(YardColumns.IdentityKeyLength);
            bid.Property(row => row.VehicleId).HasMaxLength(YardColumns.IdLength);

            // A real foreign key, and the only one this model can honestly
            // carry. Deleting an account takes its bids with it, which is the
            // right answer and is the database's answer rather than something
            // the application has to remember to do.
            bid.HasOne<YardUser>()
                .WithMany()
                .HasForeignKey(row => row.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            // There is deliberately no foreign key from VehicleId to Vehicles.
            // The catalogue in this table is 200 rows expanded in memory to
            // 100,000 by SyntheticVehicleSource, and a visitor bids on the
            // expanded set, so 99.8 per cent of legitimate bids name a vehicle
            // id that has no row here. A constraint would reject them. The
            // constraint becomes correct the day the expansion is persisted,
            // and writing it before then would be writing a rule the
            // application breaks on purpose (ADR: The SQL Server backend).

            // No index on UserId either, and its absence is the point: the
            // primary key is (UserId, VehicleId), so its leading column already
            // answers every "what has this person bid on" query. An index on
            // UserId would be a second copy of the first half of the key,
            // costing a write on every bid and earning nothing.

            // The concurrency token. Two containers, or two requests that get
            // past one container's lock, can both read this row and both decide
            // to write it; the token is what makes the second write fail
            // instead of silently overwriting the first.
            var version = bid.Property(row => row.RowVersion);
            if (sqlServer)
            {
                // SQL Server keeps the token itself: `rowversion` is a database
                // generated, monotonically increasing 8-byte value, and nothing
                // in the application can forget to bump it.
                version.IsRowVersion();
            }
            else
            {
                // SQLite has no rowversion. The token still exists and still
                // fails a stale write; the difference is that the store assigns
                // it, which is why EfBidStore sets one on every save.
                version.IsConcurrencyToken();
            }
        });

        ActivityModel.Configure(model);
        CostModel.Configure(model);

        StandingsModel.ConfigureStandings(model);
        CatalogueModel.ConfigureCatalogue(model, sqlServer);
        BlogModel.ConfigureBlog(model, sqlServer);
        LinkedInModel.ConfigureLinkedIn(model, sqlServer);
        ForemanModel.Configure(model, sqlServer);
        CatalogueModel.ConfigureCatalogueWords(model);
    }
    // #endregion model
}
