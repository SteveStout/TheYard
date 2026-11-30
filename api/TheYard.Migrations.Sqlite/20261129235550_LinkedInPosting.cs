using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TheYard.Migrations.Sqlite
{
    /// <inheritdoc />
    public partial class LinkedInPosting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LinkedInConnection",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false),
                    OwnerSub = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    OwnerName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    SealedToken = table.Column<byte[]>(type: "BLOB", nullable: true),
                    Nonce = table.Column<byte[]>(type: "BLOB", maxLength: 12, nullable: true),
                    ExpiresAt = table.Column<long>(type: "INTEGER", nullable: false),
                    ConnectedAt = table.Column<long>(type: "INTEGER", nullable: false),
                    Scopes = table.Column<string>(type: "TEXT", unicode: false, maxLength: 200, nullable: false),
                    DocumentsAllowed = table.Column<bool>(type: "INTEGER", nullable: true),
                    CommentRoute = table.Column<string>(type: "TEXT", unicode: false, maxLength: 8, nullable: true),
                    UpdatedAt = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LinkedInConnection", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LinkedInPost",
                columns: table => new
                {
                    PostId = table.Column<int>(type: "INTEGER", nullable: false),
                    FeedText = table.Column<string>(type: "TEXT", nullable: false),
                    FirstComment = table.Column<string>(type: "TEXT", nullable: true),
                    DocumentTitle = table.Column<string>(type: "TEXT", maxLength: 58, nullable: true),
                    CarouselPdf = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    CarouselPages = table.Column<int>(type: "INTEGER", nullable: true),
                    TagsPeople = table.Column<bool>(type: "INTEGER", nullable: false),
                    Status = table.Column<string>(type: "TEXT", unicode: false, maxLength: 8, nullable: false),
                    DocumentUrn = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    ShareUrn = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    CommentState = table.Column<string>(type: "TEXT", unicode: false, maxLength: 8, nullable: false),
                    PostedAt = table.Column<long>(type: "INTEGER", nullable: true),
                    LastError = table.Column<string>(type: "TEXT", maxLength: 400, nullable: true),
                    UpdatedAt = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LinkedInPost", x => x.PostId);
                    table.ForeignKey(
                        name: "FK_LinkedInPost_Post_PostId",
                        column: x => x.PostId,
                        principalTable: "Post",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LinkedInState",
                columns: table => new
                {
                    StateHash = table.Column<byte[]>(type: "BLOB", fixedLength: true, maxLength: 32, nullable: false),
                    Mode = table.Column<string>(type: "TEXT", unicode: false, maxLength: 10, nullable: false),
                    CookieHash = table.Column<byte[]>(type: "BLOB", fixedLength: true, maxLength: 32, nullable: true),
                    ExpiresAt = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LinkedInState", x => x.StateHash);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LinkedInConnection");

            migrationBuilder.DropTable(
                name: "LinkedInPost");

            migrationBuilder.DropTable(
                name: "LinkedInState");
        }
    }
}
