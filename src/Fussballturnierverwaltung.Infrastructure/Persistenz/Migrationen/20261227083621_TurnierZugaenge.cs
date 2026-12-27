using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Fussballturnierverwaltung.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class TurnierZugaenge : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TurnierZugaenge",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TurnierInstanzId = table.Column<int>(type: "integer", nullable: false),
                    Bezeichnung = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "deutsch"),
                    SchluesselGeschuetzt = table.Column<string>(type: "text", nullable: false, collation: "deutsch"),
                    PinGeschuetzt = table.Column<string>(type: "text", nullable: false, collation: "deutsch"),
                    GueltigBis = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Gesperrt = table.Column<bool>(type: "boolean", nullable: false),
                    GeraeteKennung = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true, collation: "deutsch")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TurnierZugaenge", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TurnierZugaenge_TurnierInstanzen_TurnierInstanzId",
                        column: x => x.TurnierInstanzId,
                        principalTable: "TurnierInstanzen",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TurnierZugaenge_TurnierInstanzId",
                table: "TurnierZugaenge",
                column: "TurnierInstanzId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TurnierZugaenge");
        }
    }
}
