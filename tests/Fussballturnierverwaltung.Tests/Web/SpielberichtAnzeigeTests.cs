using AngleSharp.Dom;
using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Simulation;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Web.Components.Anzeige;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#805 K5, K11: Der Spielbericht im Web – Spielkopf, Zeitstrahl, Zeitleiste, Karten nebeneinander und
/// Platzhalter. Die Zeilen kommen aus der echten <see cref="Zeitleiste"/>.</summary>
public class SpielberichtAnzeigeTests
{
    private const string KARTE = "Spielbericht.Spiel";

    // ── Spielkopf ─────────────────────────────────────────────────────────

    [Fact]
    public async Task OhneEreignisse_NurDerSpielkopf()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();

        var karte = Karte(kontext, new SpielBeinAnsicht(Kopf(), []));

        Text(karte, "SpielKopf.Kontext").Should().Be("Pokal · Finale");
        Text(karte, "SpielKopf.HeimName").Should().Be("Nordheim");
        Text(karte, "SpielKopf.HeimUntertitel").Should().Be("Oberliga");
        Text(karte, "SpielKopf.AuswaertsName").Should().Be("Südheim");
        Text(karte, "SpielKopf.AuswaertsUntertitel").Should().Be("Landesliga");
        Text(karte, "SpielKopf.Score").Should().Be("2:1");
        Text(karte, "SpielKopf.Entscheidung").Should().Be("nach Verlängerung");
        Text(karte, "SpielKopf.Zwischenstaende").Should().Be("HZ 0:0 · 90' 1:1 · n.V. 2:1");
        karte.FindAll("ol, .zeitstrahl").Should().BeEmpty();
        karte.Find("article").GetAttribute("aria-label").Should().Be("Nordheim gegen Südheim 2:1");
    }

    [Fact]
    public async Task SpielkopfOhneZusaetze_LaesstSieWeg()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var kopf = Kopf() with { Kontext = null, HeimUntertitel = null, AuswaertsUntertitel = null, Entscheidung = null, Zwischenstaende = null };

        var karte = Karte(kontext, new SpielBeinAnsicht(kopf, []));

        foreach (var kennung in new[] { "Kontext", "HeimUntertitel", "AuswaertsUntertitel", "Entscheidung", "Zwischenstaende" })
            karte.FindAll($"[data-testid='SpielKopf.{kennung}']").Should().BeEmpty(kennung);
    }

    // ── Zeitleiste ────────────────────────────────────────────────────────

    [Fact]
    public async Task Zeitleiste_JedeArtUndJederTrenner()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();

        var karte = Karte(kontext, AlleArten());

        karte.FindAll(".zeitleiste .trenner").Select(Inhalt).Should().Equal(
            "ANPFIFF", "HALBZEIT · 1:0", "90 MINUTEN · 1:1", "HALBZEIT VERLÄNGERUNG", "ENDE VERLÄNGERUNG · 2:2",
            "ELFMETERSCHIESSEN · 5:4", "ABPFIFF · 2:2 (5:4 i.E.)");
        karte.FindAll(".trenner-elfmeter").Should().ContainSingle();
        karte.FindAll(".trenner-start, .trenner-ende").Should().HaveCount(2);
        Arten(karte, "Spielbericht.HeimEreignis").Should().Equal(
            "Tor", "Großchance", "Taktikwechsel", "Golden Goal", "Elfmeter verwandelt");
        Arten(karte, "Spielbericht.AuswaertsEreignis").Should().Equal(
            "Gelbe Karte", "Silver Goal", "Rote Karte", "Elfmeter verschossen");
    }

    [Fact]
    public async Task Zeitleiste_JedeZeileNenntMinuteEreignisUndMannschaft()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();

        var karte = Karte(kontext, AlleArten());

        var zeilen = karte.FindAll("ol.zeitleiste > li.ereignis").Select(Inhalt).ToList();
        zeilen[0].Should().Be("10' Tor per Kopfball, Nordheim");
        zeilen[1].Should().Be("20' Gelbe Karte, Südheim");
    }

    [Fact]
    public async Task Symbole_SindVorDemVorlesenVerborgen_UndToreHervorgehoben()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();

        var karte = Karte(kontext, AlleArten());

        karte.FindAll(".ereignis-symbol").Should().NotBeEmpty().And.OnlyContain(s => s.GetAttribute("aria-hidden") == "true");
        foreach (var art in new[] { "tor", "gelb", "rot", "verschossen", "chance" })
            karte.FindAll($".zeitleiste .ereignis-symbol.symbol-{art}").Should().NotBeEmpty(art);
        karte.FindAll(".ereignis-minute.tor").Select(Inhalt).Should().Equal("10'", "93'", "110'", "121'");
    }

    // ── Zeitstrahl ────────────────────────────────────────────────────────

    [Fact]
    public async Task Zeitstrahl_ZweiAbschnitte_MarkerImAnteilIhresAbschnitts()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var ergebnis = new SimulationsErgebnis(1, 1, null, null, null, null, EntscheidungArt.RegulaereSpielzeit, []);
        var ansicht = Ansicht(ergebnis, Ereignis(54, EreignisArt.Tor, heim: true), Ereignis(9, EreignisArt.Tor, heim: false));

        var karte = Karte(kontext, ansicht);

        karte.Find(".zeitstrahl-flaeche").GetAttribute("style").Should().Contain("grid-template-columns:45fr 45fr");
        karte.FindAll(".zeitstrahl-abschnitt").Should().HaveCount(2);
        var heim = karte.Find("[data-testid='Zeitstrahl.HeimMarker']");
        heim.ParentElement!.Should().BeSameAs(karte.FindAll(".zeitstrahl-abschnitt")[1]);
        heim.GetAttribute("style").Should().Contain("left:20%");
        heim.GetAttribute("title").Should().Be("54' Tor – Nordheim");
        var gast = karte.Find("[data-testid='Zeitstrahl.AuswaertsMarker']");
        gast.ParentElement!.Should().BeSameAs(karte.FindAll(".zeitstrahl-abschnitt")[0]);
        gast.GetAttribute("style").Should().Contain("left:20%");
        karte.FindAll(".elfmeter").Should().BeEmpty();
    }

    [Fact]
    public async Task Zeitstrahl_VerlaengerungUndElfmeter_JeSeiteWieDieZeitleiste()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();

        var karte = Karte(kontext, AlleArten());

        karte.Find(".zeitstrahl-flaeche").GetAttribute("style").Should().Contain("grid-template-columns:45fr 45fr 15fr 15fr");
        MarkerArten(karte, "Zeitstrahl.HeimMarker").Should().Equal("Tor", "Großchance", "Golden Goal");
        MarkerArten(karte, "Zeitstrahl.AuswaertsMarker").Should().Equal("Gelbe Karte", "Silver Goal", "Rote Karte");
        karte.FindAll("[data-testid='Zeitstrahl.HeimElfmeter'] > span").Select(p => p.ClassName).Should().Equal("treffer");
        karte.FindAll("[data-testid='Zeitstrahl.AuswaertsElfmeter'] > span").Select(p => p.ClassName).Should().Equal("fehlschuss");
    }

    // Der Zeitstrahl wiederholt nur die Zeitleiste darunter – vorgelesen wird diese.
    [Fact]
    public async Task Zeitstrahl_WirdNichtVorgelesen()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();

        var karte = Karte(kontext, AlleArten());

        karte.Find(".zeitstrahl").GetAttribute("aria-hidden").Should().Be("true");
    }

    // ── Spalten, Platzhalter, Leerzustand, Ansage ─────────────────────────

    [Fact]
    public async Task OhneSpalten_Leertext()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();

        var bericht = kontext.Render<Spielbericht>(p => p.Add(b => b.LeerText, "Noch nichts simuliert."));

        bericht.Find(".spielbericht-leer").TextContent.Should().Be("Noch nichts simuliert.");
        bericht.FindAll("article").Should().BeEmpty();
        bericht.Find("[role='status']").TextContent.Should().BeEmpty();
    }

    [Fact]
    public async Task Spalten_KartenUndPlatzhalterInReihenfolge()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();

        var bericht = kontext.Render<Spielbericht>(p => p.Add(b => b.LeerText, "leer").Add(b => b.Spalten,
        [
            new SpielberichtSpalte("Einzelspiel.Hinspiel", new SpielBeinAnsicht(Kopf(), [])),
            new SpielberichtSpalte("Einzelspiel.Rueckspiel", new SpielBeinAnsicht(Kopf() with { Score = "0:0" }, [])),
            new SpielberichtSpalte("Einzelspiel.WiederholungsspielAusstehend", Platzhalter: "Steht noch aus.")
        ]));

        bericht.Find(".spielbericht-spalten").GetAttribute("data-spalten").Should().Be("3");
        bericht.FindAll(".spielbericht-spalten > *").Select(s => s.GetAttribute("data-testid")).Should().Equal(
            "Einzelspiel.Hinspiel", "Einzelspiel.Rueckspiel", "Einzelspiel.WiederholungsspielAusstehend");
        bericht.Find("[data-testid='Einzelspiel.WiederholungsspielAusstehend']").TextContent.Trim().Should().Be("Steht noch aus.");
        bericht.FindAll(".spielbericht-leer").Should().BeEmpty();
    }

    // K11: die Region bleibt stehen, nur ihr Text wechselt – so liest der Screenreader das neue Ergebnis.
    [Fact]
    public async Task NeuesErgebnis_WirdAngesagt()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var bericht = kontext.Render<Spielbericht>(p => p.Add(b => b.LeerText, "leer"));
        var region = bericht.Find("[role='status']");

        bericht.Render(p => p.Add(b => b.Spalten,
        [
            new SpielberichtSpalte(KARTE, new SpielBeinAnsicht(Kopf(), [])),
            new SpielberichtSpalte("Spielbericht.Wiederholungsspiel",
                new SpielBeinAnsicht(Kopf() with { Kontext = "Wiederholungsspiel", Score = "3:0", Entscheidung = null }, [])),
            new SpielberichtSpalte("x", Platzhalter: "folgt")
        ]));

        region.TextContent.Should().Be("Wiederholungsspiel: Nordheim gegen Südheim 3:0");

        bericht.Render(p => p.Add(b => b.Spalten, [new SpielberichtSpalte(KARTE, new SpielBeinAnsicht(Kopf(), []))]));
        region.TextContent.Should().Be("Pokal · Finale: Nordheim gegen Südheim 2:1, nach Verlängerung");
    }

    // Zweimal 1:0 derselben Paarung: Ohne Änderung am Text bliebe der Screenreader beim zweiten Mal stumm.
    [Fact]
    public async Task GleichesErgebnisEinerNeuenSimulation_AendertDenAnsagetext()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var erster = new SpielBeinAnsicht(Kopf(), []);
        var bericht = kontext.Render<Spielbericht>(p => p.Add(b => b.LeerText, "leer"));
        var region = bericht.Find("[role='status']");
        void Zeigen(SpielBeinAnsicht ansicht) =>
            bericht.Render(p => p.Add(b => b.Spalten, [new SpielberichtSpalte(KARTE, ansicht)]));

        Zeigen(erster);
        var angesagt = region.TextContent;
        Zeigen(erster);
        region.TextContent.Should().Be(angesagt, "bloßes Neuzeichnen ist kein neues Ergebnis");

        Zeigen(new SpielBeinAnsicht(Kopf(), []));
        var erneut = region.TextContent;
        erneut.Should().NotBe(angesagt).And.StartWith(angesagt);

        Zeigen(new SpielBeinAnsicht(Kopf(), []));
        region.TextContent.Should().Be(angesagt, "beim dritten Mal wechselt er zurück");
    }

    // ── Testdaten ─────────────────────────────────────────────────────────

    private static SpielKopf Kopf() => new(
        "Pokal · Finale",
        "Nordheim", null, "Oberliga", "NOR",
        "Südheim", null, "Landesliga", "SÜD",
        "2:1", "nach Verlängerung", "HZ 0:0 · 90' 1:1 · n.V. 2:1");

    private static ZeitleistenEreignis Ereignis(int minute, EreignisArt art, bool heim, string beschreibung = "") =>
        new(minute, null, art, heim, beschreibung, false);

    private static SpielBeinAnsicht Ansicht(SimulationsErgebnis ergebnis, params ZeitleistenEreignis[] ereignisse) =>
        new(Kopf(), Zeitleiste.Erstellen(ergebnis, ereignisse, new SpielSeite(null, "Nordheim"), new SpielSeite(null, "Südheim")));

    // Verlängerung und Elfmeterschießen mit jeder Ereignisart.
    private static SpielBeinAnsicht AlleArten() => Ansicht(
        new SimulationsErgebnis(1, 1, 1, 1, 5, 4, EntscheidungArt.Elfmeterschiessen, []),
        Ereignis(10, EreignisArt.Tor, heim: true, "Tor per Kopfball"),
        Ereignis(20, EreignisArt.GelbeKarte, heim: false, "Gelbe Karte"),
        Ereignis(50, EreignisArt.Grosschance, heim: true),
        Ereignis(60, EreignisArt.Taktikwechsel, heim: true, "Alles nach vorn"),
        Ereignis(93, EreignisArt.SilverGoal, heim: false),
        Ereignis(100, EreignisArt.RoteKarte, heim: false),
        Ereignis(110, EreignisArt.GoldenGoal, heim: true),
        Ereignis(121, EreignisArt.ElfmeterTor, heim: true),
        Ereignis(122, EreignisArt.ElfmeterVerschossen, heim: false));

    private static IRenderedComponent<SpielberichtKarte> Karte(BunitContext kontext, SpielBeinAnsicht ansicht) =>
        kontext.Render<SpielberichtKarte>(p => p.Add(k => k.Ansicht, ansicht).Add(k => k.Kennung, KARTE));

    private static string Text(IRenderedComponent<SpielberichtKarte> karte, string kennung) =>
        karte.Find($"[data-testid='{kennung}']").TextContent.Trim();

    // Zeilenumbrüche des Markups zählen nicht.
    private static string Inhalt(IElement element) =>
        string.Join(' ', element.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static IEnumerable<string> Arten(IRenderedComponent<SpielberichtKarte> karte, string kennung) =>
        karte.FindAll($"[data-testid='{kennung}']").Select(Inhalt);

    private static IEnumerable<string?> MarkerArten(IRenderedComponent<SpielberichtKarte> karte, string kennung) =>
        karte.FindAll($"[data-testid='{kennung}']").Select(m => m.GetAttribute("data-art"));
}
