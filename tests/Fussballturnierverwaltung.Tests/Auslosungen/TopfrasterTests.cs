using FluentAssertions;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Seed.Daten;
using static Fussballturnierverwaltung.Tests.Auslosungen.AuslosungTestdaten;

namespace Fussballturnierverwaltung.Tests.Auslosungen;

/// <summary>Vorgegebenes Topfraster der UEFA-Playoffs und -Achtelfinals (#468): Anlegen, Losen und Ziehung von
/// Hand.</summary>
public class TopfrasterTests
{
    private const int SEEDS = 200;

    private static TurnierRunde SeedRunde(string name) => TurnierVorlagenSeedDaten.Erstellen()
        .Single(v => v.Name == "UEFA Champions League" && v.Variante == "36 Teams · ab 2024/25")
        .Runden.Single(r => r.Name == name);

    private static Auslosung RasterAuslosung(string runde, Auslosungsart art = Auslosungsart.NachToepfen)
    {
        var turnierRunde = SeedRunde(runde);
        var auslosung = new Auslosung
        {
            Id = 1, TurnierInstanzId = 42, TurnierRundeId = 7, TurnierRunde = turnierRunde, Auslosungsart = art,
            Status = AuslosungsStatus.Vorbereitung,
        };
        Topfraster.Wirksam(turnierRunde, art)!.EinlegenIn(auslosung);
        return auslosung;
    }

    private static List<AuslosungsErgebnis> Losen(Auslosung auslosung, int startwert) => Losverfahren.Ausloesen(
        auslosung,
        new LosVorbereitung(
            new RegelKontext(false, false, false, HeimrechtNachSetzliste: true, false, false, MitRueckspiel: true),
            new Dictionary<int, string>(), new Dictionary<int, int>()),
        new Random(startwert));

    private static string Liga(int platz) => $"Platz {platz} (Ligaphase)";

    // ── Anlegen und Zurücksetzen (K2) ────────────────────────────────────────

    [Theory]
    [InlineData("Playoff-Runde")]
    [InlineData("Achtelfinale")]
    public async Task Erstellen_LegtDasRasterInAchtToepfeAZweiEin_UndZuruecksetzenStelltEsWiederHer(string name)
    {
        var runde = SeedRunde(name);
        runde.Id = 7;
        var repo = new FakeAuslosungRepository();
        var runden = new FakeTurnierRundeRepository();
        runden.Speichern(runde);
        var service = AuslosungDienste.Service(repo, runden);

        var auslosung = await service.ErstellenAsync(
            new AuslosungErstellenEingabe(42, 7, name, Auslosungsart.NachToepfen, IstAutomatisch: false));

        var raster = Topfraster.AusJson(runde.TopfrasterJson)!;
        var erwartet = raster.Toepfe.Select(t => t.ToList()).ToList();
        auslosung.Lostoepfe.Should().HaveCount(8);
        auslosung.Lostoepfe.Select(t => t.Eintraege.Select(e => e.PlatzhalterName!).ToList())
            .Should().BeEquivalentTo(erwartet, o => o.WithStrictOrdering());

        auslosung.TurnierRunde = runde;
        foreach (var topf in auslosung.Lostoepfe) topf.Eintraege.Clear();
        await service.AlleToepfeZuruecksetzenAsync(auslosung.Id);

        auslosung.Lostoepfe.Select(t => t.Eintraege.Select(e => e.PlatzhalterName!).ToList())
            .Should().BeEquivalentTo(erwartet, o => o.WithStrictOrdering());
    }

    [Fact]
    public void Wirksam_AndereTeilnehmerzahlOderArtOhneTopfpaare_IstUnwirksam()
    {
        var runde = SeedRunde("Playoff-Runde");

        Topfraster.Wirksam(runde, Auslosungsart.Zufall).Should().BeNull();
        runde.EingangsMannschaftsanzahl = 8;
        Topfraster.Wirksam(runde, Auslosungsart.NachToepfen).Should().BeNull();
    }

    [Fact]
    public void LostoepfeNachWechsel_LiefertDieZahlDesRasters() =>
        AuslosungsartVorgabe.LostoepfeNachWechsel(Auslosungsart.NachToepfen, 2, SeedRunde("Playoff-Runde"))
            .Should().Be(8);

    // ── Losen (K3, K4, K6) ───────────────────────────────────────────────────

    [Fact]
    public void Playoff_JedesPlatzpaarTrifftNurAufSeinGegenpaar_GesetzteImHinspielAuswaerts()
    {
        (int Gesetzt, int Gegner)[] paare = [(9, 23), (11, 21), (13, 19), (15, 17)];
        var gegnerVon = new Dictionary<int, HashSet<string>>();
        for (int startwert = 0; startwert < SEEDS; startwert++)
        {
            var ergebnisse = Losen(RasterAuslosung("Playoff-Runde"), startwert);
            foreach (var (gesetzt, gegner) in paare)
                foreach (int platz in new[] { gesetzt, gesetzt + 1 })
                {
                    var spiel = ergebnisse.Single(e => e.AuswaertsPlatzhalterName == Liga(platz));
                    spiel.HeimPlatzhalterName.Should().BeOneOf(Liga(gegner), Liga(gegner + 1));
                    if (!gegnerVon.TryGetValue(platz, out var gesehen)) gegnerVon[platz] = gesehen = [];
                    gesehen.Add(spiel.HeimPlatzhalterName);
                }
        }

        gegnerVon.Values.Should().OnlyContain(g => g.Count == 2, "beide möglichen Gegner kommen vor");
    }

    [Fact]
    public void Achtelfinale_PlatzImBaumWirdGelost_EinsUndZweiInVerschiedenenHaelften()
    {
        var spielnummernVonEins = new HashSet<int>();
        for (int startwert = 0; startwert < SEEDS; startwert++)
        {
            var ergebnisse = Losen(RasterAuslosung("Achtelfinale"), startwert);
            int eins = ergebnisse.Single(e => e.AuswaertsPlatzhalterName == Liga(1)).PaarungsNummer;
            int zwei = ergebnisse.Single(e => e.AuswaertsPlatzhalterName == Liga(2)).PaarungsNummer;
            new[] { eins, zwei }.Should().BeEquivalentTo(
                new[] { 1, 2 }, "die Paarungen 1 und 2 liegen in verschiedenen Hälften (1–7, 2–8)");
            spielnummernVonEins.Add(eins);
        }

        spielnummernVonEins.Should().BeEquivalentTo(new[] { 1, 2 }, "Platz 1 liegt mal auf dem Weg von 7, mal von 8");
    }

    [Fact]
    public void OhneRaster_ZiehtBeiGleichemSeedDieselbenPaarungenWieVorher()
    {
        var auslosung = NeueAuslosung(
            Rundenart.KoRunde, Auslosungsart.NachToepfen, [TopfMitTeams(1, 1, 4), TopfMitTeams(2, 5, 4)]);

        var ergebnisse = Losen(auslosung, startwert: 5);

        ergebnisse.Select(e => (e.HeimMannschaftId, e.AuswaertsMannschaftId)).Should().Equal(GOLD);
    }

    // ── Ziehung von Hand (K9) ────────────────────────────────────────────────

    [Fact]
    public void ZiehungVonHand_HaeltDasRasterEin()
    {
        var ziehung = ManuelleZiehung.Starten(
            RasterAuslosung("Achtelfinale", Auslosungsart.Manuell),
            new LosVorbereitung(
                new RegelKontext(false, false, false, false, false, false, MitRueckspiel: true),
                new Dictionary<int, string>(), new Dictionary<int, int>()),
            Qualifikanten.Keine);

        while (!ziehung.IstFertig)
            ziehung.Waehlen(ziehung.Ansage.Optionen.Last(o => o.IstFrei).Wert);

        var topf = ziehung.Toepfe.SelectMany((t, i) => t.Teilnehmer.Select(n => (n, i))).ToDictionary(x => x.n, x => x.i);
        ziehung.Paarungen.Should().HaveCount(8).And.OnlyContain(p =>
            topf[p.Heim] / 2 == topf[p.Auswaerts!.Value] / 2 && topf[p.Heim] != topf[p.Auswaerts.Value]);
        ziehung.Paarungen.Select(p => topf[p.Heim] / 2).Should().Equal(0, 0, 1, 1, 2, 2, 3, 3);
    }

    private static readonly (int?, int?)[] GOLD = [(6, 1), (5, 2), (7, 3), (8, 4)];

    // ── Einlegen in vorhandene Töpfe ──────────────────────────────────────────

    [Fact]
    public void EinlegenIn_ErsetztDenInhalt_LegtFehlendeToepfeAnUndEntferntUeberzaehlige()
    {
        var raster = new Topfraster([["A"], ["B"]]);
        var auslosung = new Auslosung();

        raster.EinlegenIn(auslosung);
        auslosung.Lostoepfe.Select(t => (t.Reihenfolge, t.Name)).Should().Equal((1, "Topf 1"), (2, "Topf 2"));

        var erster = auslosung.Lostoepfe.First();
        erster.Eintraege.Add(new LostopfEintrag { PlatzhalterName = "von Hand" });
        auslosung.Lostoepfe.Add(new Lostopf { Name = "Topf 3", Reihenfolge = 3 });
        raster.EinlegenIn(auslosung);

        auslosung.Lostoepfe.Should().HaveCount(2);
        auslosung.Lostoepfe.First().Should().BeSameAs(erster);
        auslosung.Lostoepfe.Select(t => string.Join(",", t.Eintraege.Select(e => e.PlatzhalterName)))
            .Should().Equal("A", "B");
    }

    [Fact]
    public void AusJson_UnlesbarerText_IstKeinRaster() => Topfraster.AusJson("{ kaputt").Should().BeNull();
}
