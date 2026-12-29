using FluentAssertions;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Tests.Zugaenge;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>#847 K4: Aus den Helfer-Zugängen (#658) werden Benutzer mit derselben Id und demselben Code. Eigene Klasse, weil
/// sie die Datenbank ihrer Vorrichtung zurückdreht.</summary>
public sealed class BenutzerkontenMigrationTests(PostgresDatenbank datenbank) : IClassFixture<PostgresDatenbank>
{
    private const string VORHER = "TurnierZugaenge";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Zugaenge_WerdenBenutzer_MitGleicherIdUndGleichemCode_UndZurueck()
    {
        datenbank.VerfuegbarOderUeberspringen();
        var umgebung = new ZugangsUmgebung(datenbank.NeuerContext);
        // Drei Codes, wie #658 sie geschützt abgelegt hat
        List<Benutzerkonto> codes = [new(), new(), new()];
        codes.ForEach(k => umgebung.Geheimnisse.NeuVergeben(k, []));
        var pins = codes.Select(k => umgebung.Geheimnisse.Oeffnen(k)!.Pin).ToList();
        var frist = umgebung.Morgen;

        await using (var context = datenbank.NeuerContext())
        {
            await context.GetService<IMigrator>().MigrateAsync(VORHER, Ct);
            await context.Database.ExecuteSqlAsync($"""
                INSERT INTO "TurnierInstanzen" ("Id", "Name", "Beschreibung", "Variante", "SaisonOderJahr", "Kategorie", "Status",
                    "DynamischeTeamstaerkeAktiv", "MannschaftsartFilter")
                VALUES (71, 'Sommerturnier', '', '', '2027', 0, 0, false, 0), (72, 'Winterturnier', '', '', '2027', 0, 0, false, 0);
                INSERT INTO "TurnierZugaenge" ("Id", "TurnierInstanzId", "Bezeichnung", "SchluesselGeschuetzt", "PinGeschuetzt",
                    "GueltigBis", "Gesperrt", "GeraeteKennung")
                VALUES (11, 71, 'Anna', {codes[0].SchluesselGeschuetzt}, {codes[0].PinGeschuetzt}, {frist}, false, 'geraet-anna'),
                       (12, 72, 'Ben', {codes[1].SchluesselGeschuetzt}, {codes[1].PinGeschuetzt}, {frist}, true, NULL),
                       (15, 71, 'Cem', {codes[2].SchluesselGeschuetzt}, {codes[2].PinGeschuetzt}, {frist}, false, NULL);
                SELECT setval(pg_get_serial_sequence('"TurnierZugaenge"', 'Id'), 15);
                """, Ct);

            await context.Database.MigrateAsync(Ct);
        }

        (await umgebung.Verwaltung().AlleAbrufenAsync(Ct)).Select(b => (b.Id, b.Name, b.Zustand, b.GueltigBis, b.IstLoeschbar)).Should().Equal(
            (11, "Anna", BenutzerZustand.Angemeldet, frist, false),
            (12, "Ben", BenutzerZustand.Deaktiviert, frist, false),
            (15, "Cem", BenutzerZustand.NichtAngemeldet, frist, false));
        (await umgebung.Zuordnung().TeamAbrufenAsync(71, Ct)).Select(m => (m.BenutzerId, m.Gruppe)).Should()
            .Equal((11, Benutzergruppe.Zuschauer), (15, Benutzergruppe.Zuschauer));
        (await umgebung.Zuordnung().TeamAbrufenAsync(72, Ct)).Select(m => (m.BenutzerId, m.Gruppe)).Should()
            .Equal((12, Benutzergruppe.Zuschauer));

        // Das Cookie von früher trägt Id und Gerät, die PIN von früher meldet an
        (await umgebung.Anmeldung().PruefenAsync(11, "geraet-anna", Ct)).Fehler.Should().BeNull();
        (await umgebung.Anmeldung().MitPinAsync(pins[2], null, ct: Ct)).Geraet!.Benutzer.KontoId.Should().Be(15);
        (await umgebung.Anmeldung().MitPinAsync(pins[1], null, ct: Ct)).Fehler.Should().Be(ZugangsFehler.Deaktiviert);
        (await umgebung.ZugangAnlegenAsync("Dora")).Id.Should().BeGreaterThan(15, "die Identity zählt weiter");

        // Zurück und wieder vor: Dora hat kein Turnier und entfällt, die übrigen bleiben
        await using (var context = datenbank.NeuerContext())
        {
            await context.GetService<IMigrator>().MigrateAsync(VORHER, Ct);
            await context.Database.MigrateAsync(Ct);
        }
        (await umgebung.Verwaltung().AlleAbrufenAsync(Ct)).Select(b => b.Id).Should().Equal(11, 12, 15);
    }
}
