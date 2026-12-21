using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MusicBuddyAPI.Migrations;

/// <inheritdoc />
public partial class _20261221093547_AddRadioStations : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "RadioStations",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                UserId = table.Column<int>(type: "INTEGER", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                StreamUrl = table.Column<string>(type: "TEXT", nullable: false),
                HomepageUrl = table.Column<string>(type: "TEXT", nullable: true),
                FaviconUrl = table.Column<string>(type: "TEXT", nullable: true),
                Tags = table.Column<string>(type: "TEXT", nullable: true),
                CountryCode = table.Column<string>(type: "TEXT", nullable: true),
                StationUuid = table.Column<string>(type: "TEXT", nullable: true),
                SortOrder = table.Column<int>(type: "INTEGER", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RadioStations", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_RadioStations_UserId_SortOrder",
            table: "RadioStations",
            columns: new[] { "UserId", "SortOrder" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "RadioStations");
    }
}
