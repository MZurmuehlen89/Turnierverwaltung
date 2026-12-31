using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fussballturnierverwaltung.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Protokollangaben : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "AngelegtAm",
                table: "Verbaende",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AngelegtVonNummer",
                table: "Verbaende",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "GeaendertAm",
                table: "Verbaende",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "GeaendertVonNummer",
                table: "Verbaende",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AngelegtAm",
                table: "TurnierInstanzen",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AngelegtVonNummer",
                table: "TurnierInstanzen",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "GeaendertAm",
                table: "TurnierInstanzen",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "GeaendertVonNummer",
                table: "TurnierInstanzen",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AngelegtAm",
                table: "SpielErgebnisse",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AngelegtVonNummer",
                table: "SpielErgebnisse",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "GeaendertAm",
                table: "SpielErgebnisse",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "GeaendertVonNummer",
                table: "SpielErgebnisse",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AngelegtAm",
                table: "Spiele",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AngelegtVonNummer",
                table: "Spiele",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "GeaendertAm",
                table: "Spiele",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "GeaendertVonNummer",
                table: "Spiele",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AngelegtAm",
                table: "Regelwerke",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AngelegtVonNummer",
                table: "Regelwerke",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "GeaendertAm",
                table: "Regelwerke",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "GeaendertVonNummer",
                table: "Regelwerke",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AngelegtAm",
                table: "Ranglisten",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AngelegtVonNummer",
                table: "Ranglisten",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "GeaendertAm",
                table: "Ranglisten",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "GeaendertVonNummer",
                table: "Ranglisten",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AngelegtAm",
                table: "Mannschaften",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AngelegtVonNummer",
                table: "Mannschaften",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "GeaendertAm",
                table: "Mannschaften",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "GeaendertVonNummer",
                table: "Mannschaften",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AngelegtAm",
                table: "Laender",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AngelegtVonNummer",
                table: "Laender",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "GeaendertAm",
                table: "Laender",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "GeaendertVonNummer",
                table: "Laender",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AngelegtAm",
                table: "Auslosungen",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AngelegtVonNummer",
                table: "Auslosungen",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "GeaendertAm",
                table: "Auslosungen",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "GeaendertVonNummer",
                table: "Auslosungen",
                type: "integer",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AngelegtAm",
                table: "Verbaende");

            migrationBuilder.DropColumn(
                name: "AngelegtVonNummer",
                table: "Verbaende");

            migrationBuilder.DropColumn(
                name: "GeaendertAm",
                table: "Verbaende");

            migrationBuilder.DropColumn(
                name: "GeaendertVonNummer",
                table: "Verbaende");

            migrationBuilder.DropColumn(
                name: "AngelegtAm",
                table: "TurnierInstanzen");

            migrationBuilder.DropColumn(
                name: "AngelegtVonNummer",
                table: "TurnierInstanzen");

            migrationBuilder.DropColumn(
                name: "GeaendertAm",
                table: "TurnierInstanzen");

            migrationBuilder.DropColumn(
                name: "GeaendertVonNummer",
                table: "TurnierInstanzen");

            migrationBuilder.DropColumn(
                name: "AngelegtAm",
                table: "SpielErgebnisse");

            migrationBuilder.DropColumn(
                name: "AngelegtVonNummer",
                table: "SpielErgebnisse");

            migrationBuilder.DropColumn(
                name: "GeaendertAm",
                table: "SpielErgebnisse");

            migrationBuilder.DropColumn(
                name: "GeaendertVonNummer",
                table: "SpielErgebnisse");

            migrationBuilder.DropColumn(
                name: "AngelegtAm",
                table: "Spiele");

            migrationBuilder.DropColumn(
                name: "AngelegtVonNummer",
                table: "Spiele");

            migrationBuilder.DropColumn(
                name: "GeaendertAm",
                table: "Spiele");

            migrationBuilder.DropColumn(
                name: "GeaendertVonNummer",
                table: "Spiele");

            migrationBuilder.DropColumn(
                name: "AngelegtAm",
                table: "Regelwerke");

            migrationBuilder.DropColumn(
                name: "AngelegtVonNummer",
                table: "Regelwerke");

            migrationBuilder.DropColumn(
                name: "GeaendertAm",
                table: "Regelwerke");

            migrationBuilder.DropColumn(
                name: "GeaendertVonNummer",
                table: "Regelwerke");

            migrationBuilder.DropColumn(
                name: "AngelegtAm",
                table: "Ranglisten");

            migrationBuilder.DropColumn(
                name: "AngelegtVonNummer",
                table: "Ranglisten");

            migrationBuilder.DropColumn(
                name: "GeaendertAm",
                table: "Ranglisten");

            migrationBuilder.DropColumn(
                name: "GeaendertVonNummer",
                table: "Ranglisten");

            migrationBuilder.DropColumn(
                name: "AngelegtAm",
                table: "Mannschaften");

            migrationBuilder.DropColumn(
                name: "AngelegtVonNummer",
                table: "Mannschaften");

            migrationBuilder.DropColumn(
                name: "GeaendertAm",
                table: "Mannschaften");

            migrationBuilder.DropColumn(
                name: "GeaendertVonNummer",
                table: "Mannschaften");

            migrationBuilder.DropColumn(
                name: "AngelegtAm",
                table: "Laender");

            migrationBuilder.DropColumn(
                name: "AngelegtVonNummer",
                table: "Laender");

            migrationBuilder.DropColumn(
                name: "GeaendertAm",
                table: "Laender");

            migrationBuilder.DropColumn(
                name: "GeaendertVonNummer",
                table: "Laender");

            migrationBuilder.DropColumn(
                name: "AngelegtAm",
                table: "Auslosungen");

            migrationBuilder.DropColumn(
                name: "AngelegtVonNummer",
                table: "Auslosungen");

            migrationBuilder.DropColumn(
                name: "GeaendertAm",
                table: "Auslosungen");

            migrationBuilder.DropColumn(
                name: "GeaendertVonNummer",
                table: "Auslosungen");
        }
    }
}
