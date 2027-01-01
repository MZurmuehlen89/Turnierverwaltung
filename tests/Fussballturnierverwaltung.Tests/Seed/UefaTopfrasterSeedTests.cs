using FluentAssertions;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Seed;
using Fussballturnierverwaltung.Infrastructure.Seed.Daten;

namespace Fussballturnierverwaltung.Tests.Seed;

/// <summary>Raster und fester Baum der UEFA-Klubwettbewerbe ab 2024/25 (#468): Seed und Nachrüstung.</summary>
public class UefaTopfrasterSeedTests
{
    private static TurnierInstanz Vorlage(string name = "UEFA Champions League") => TurnierVorlagenSeedDaten.Erstellen()
        .Single(v => v.Name == name && v.Variante == "36 Teams · ab 2024/25");

    private static TurnierRunde Runde(TurnierInstanz vorlage, string name) => vorlage.Runden.Single(r => r.Name == name);

    private static List<(string?, string?)> Paarungen(TurnierInstanz vorlage, string runde) =>
        [.. vorlage.Auslosungen.Single(a => a.TurnierRunde == Runde(vorlage, runde)).Ergebnisse
            .OrderBy(e => e.PaarungsNummer).Select(e => (e.HeimPlatzhalterName, e.AuswaertsPlatzhalterName))];

    private static (string?, string?) Sieger(string runde, int heim, int auswaerts) =>
        ($"Sieger {runde} {heim}", $"Sieger {runde} {auswaerts}");

    private static string L(int platz) => $"Platz {platz} (Ligaphase)";

    private static string P(int spiel) => $"Sieger Playoff-Runde {spiel}";

    // ── Seed (K1) ────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("UEFA Champions League")]
    [InlineData("UEFA Europa League")]
    [InlineData("UEFA Conference League")]
    public void Vorlage_TraegtRasterUndFestenBaum(string name)
    {
        var vorlage = Vorlage(name);

        Topfraster.AusJson(Runde(vorlage, "Playoff-Runde").TopfrasterJson)!.Toepfe.Should().BeEquivalentTo(
            new[]
            {
                new[] { L(9), L(10) }, [L(23), L(24)], [L(11), L(12)], [L(21), L(22)],
                [L(13), L(14)], [L(19), L(20)], [L(15), L(16)], [L(17), L(18)],
            }, o => o.WithStrictOrdering());
        Topfraster.AusJson(Runde(vorlage, "Achtelfinale").TopfrasterJson)!.Toepfe.Should().BeEquivalentTo(
            new[]
            {
                new[] { L(1), L(2) }, [P(7), P(8)], [L(3), L(4)], [P(5), P(6)],
                [L(5), L(6)], [P(3), P(4)], [L(7), L(8)], [P(1), P(2)],
            }, o => o.WithStrictOrdering());
        Paarungen(vorlage, "Viertelfinale").Should().Equal(
            Sieger("Achtelfinale", 7, 1), Sieger("Achtelfinale", 5, 3),
            Sieger("Achtelfinale", 6, 4), Sieger("Achtelfinale", 8, 2));
        Paarungen(vorlage, "Halbfinale").Should().Equal(Sieger("Viertelfinale", 2, 1), Sieger("Viertelfinale", 3, 4));
        Paarungen(vorlage, "Finale").Should().Equal(Sieger("Halbfinale", 1, 2));
        vorlage.Runden.Where(r => r.PaarungFestVorgegeben).Should().HaveCount(3)
            .And.OnlyContain(r => r.VorgegebeneAuslosungsart == null);
    }

    // ── Nachrüstung (K7) ─────────────────────────────────────────────────────

    private static TurnierInstanz Bestand()
    {
        var bestand = Vorlage();
        int id = 1;
        foreach (var runde in bestand.Runden)
        {
            runde.Id = id++;
            runde.TopfrasterJson = null;
            if (!runde.PaarungFestVorgegeben) continue;
            runde.PaarungFestVorgegeben = false;
            runde.VorgegebeneAuslosungsart = Auslosungsart.Zufall;
        }
        bestand.Auslosungen.Clear();
        bestand.Beschreibung = bestand.Beschreibung.Replace(TurnierVorlagenSeedDaten.FESTER_BAUM_ZUSATZ, "");
        return bestand;
    }

    [Fact]
    public void Nachruesten_UnveraenderteVorlage_BekommtRasterUndBaum_ZweiterLaufAendertNichts()
    {
        var bestand = Bestand();
        var soll = Vorlage();

        var vorbelegungen = SeedVorlagenAbgleich.UefaBaumUebertragen(bestand, soll);

        vorbelegungen.Should().HaveCount(3);
        Runde(bestand, "Playoff-Runde").TopfrasterJson.Should().Be(Runde(soll, "Playoff-Runde").TopfrasterJson);
        Runde(bestand, "Achtelfinale").TopfrasterJson.Should().Be(Runde(soll, "Achtelfinale").TopfrasterJson);
        Runde(bestand, "Viertelfinale").VorgegebeneAuslosungsart.Should().BeNull();
        bestand.Beschreibung.Should().Be(soll.Beschreibung);
        foreach (var vorbelegung in vorbelegungen) bestand.Auslosungen.Add(vorbelegung);
        SeedVorlagenAbgleich.UefaBaumUebertragen(bestand, soll).Should().BeEmpty();
    }

    public static TheoryData<string> Anpassungen =>
        ["Art", "Regeln", "RegelnViertelfinale", "Ligaphase", "Teilnehmer", "AuslosungPlayoff", "AuslosungFinale"];

    [Theory]
    [MemberData(nameof(Anpassungen))]
    public void Nachruesten_AngepassteVorlageOderVorhandeneAuslosung_BleibtUnveraendert(string anpassung)
    {
        var bestand = Bestand();
        switch (anpassung)
        {
            case "Art": Runde(bestand, "Halbfinale").VorgegebeneAuslosungsart = null; break;
            case "Regeln": Runde(bestand, "Playoff-Runde").VorgegebeneAuslosungsregeln = []; break;
            case "RegelnViertelfinale":
                Runde(bestand, "Viertelfinale").VorgegebeneAuslosungsregeln = [AuslosungsRegelArt.KeinGleichesLand]; break;
            case "Ligaphase": Runde(bestand, "Ligaphase").Name = "Gruppenrunde"; break;
            case "Teilnehmer": Runde(bestand, "Achtelfinale").EingangsMannschaftsanzahl = 8; break;
            case "AuslosungPlayoff":
                bestand.Auslosungen.Add(new Auslosung { TurnierRundeId = Runde(bestand, "Playoff-Runde").Id }); break;
            default:
                bestand.Auslosungen.Add(new Auslosung { TurnierRundeId = Runde(bestand, "Finale").Id }); break;
        }

        SeedVorlagenAbgleich.UefaBaumUebertragen(bestand, Vorlage()).Should().BeEmpty();

        bestand.Runden.Should().OnlyContain(r => r.TopfrasterJson == null && !r.PaarungFestVorgegeben);
    }
}
