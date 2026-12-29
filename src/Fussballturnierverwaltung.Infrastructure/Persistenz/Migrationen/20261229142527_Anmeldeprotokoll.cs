using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Fussballturnierverwaltung.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Anmeldeprotokoll : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Anmeldeprotokoll",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ZeitUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Ereignis = table.Column<int>(type: "integer", nullable: false),
                    Weg = table.Column<int>(type: "integer", nullable: true),
                    BenutzerNummer = table.Column<int>(type: "integer", nullable: true),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "deutsch"),
                    Netzadresse = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false, collation: "deutsch"),
                    Geraet = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false, collation: "deutsch"),
                    NeuesGeraet = table.Column<bool>(type: "boolean", nullable: false),
                    Grund = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "deutsch")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Anmeldeprotokoll", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Anmeldeprotokoll_BenutzerNummer",
                table: "Anmeldeprotokoll",
                column: "BenutzerNummer");

            migrationBuilder.CreateIndex(
                name: "IX_Anmeldeprotokoll_ZeitUtc",
                table: "Anmeldeprotokoll",
                column: "ZeitUtc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Anmeldeprotokoll");
        }
    }
}
