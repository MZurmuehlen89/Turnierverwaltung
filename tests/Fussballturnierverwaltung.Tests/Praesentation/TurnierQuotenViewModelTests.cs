using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Ranglisten;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Zustandslogik der Landes-Quoten im Turnierkopf ohne Oberfläche (#782): was das GUI-Szenario
/// <c>Kontingente</c> und <c>KontingentOhnePyramide</c> bisher mit App, Klicks und PostgreSQL geprüft haben — Auswahl
/// je Zeile, Platzbereich in „ergibt“, freie Plätze, Pokalsieger, Land ohne Pyramide, Fehler an „ab Platz“. Die Länder
/// stehen im Speicher: Auswahl und Prüfung brauchen keine Datenbank. Speichern mit Neuladen bleibt dem GUI-Szenario.
/// Die Auswahl der übrigen Zeilen gleicht sich erst auf dem Oberflächentakt ab (#335), die Tests führen ihn per
/// <see cref="SammelKontext"/> aus.</summary>
public class TurnierQuotenViewModelTests
{
    private const string BUNDESLIGA = "1 · Bundesliga";
    private const string PASST_NICHT = "Deutschland: 20 Team(s) ab Platz 1 passen nicht in Spielklasse 1.";

    [Fact]
    public async Task Kontingente_ErgebenPlatzbereich_DieFolgezeileSchliesstAn_UndGanzesLandFaelltWeg()
    {
        using var umgebung = new ViewModelUmgebung();
        using var kontext = new SammelKontext();
        var quoten = await QuotenOeffnenAsync(umgebung, Deutschland());

        var erste = ZeileMitLand(quoten, kontext, Deutschland());
        erste.Spielklasse.Should().Be(LandesQuoteZeile.GanzesLand, "eine einzige Zeile beginnt mit dem ganzen Land");
        erste.Ergibt.Should().Be("—");

        Waehlen(erste, BUNDESLIGA, kontext);
        erste.Anzahl = 4;
        erste.Ergibt.Should().Be("Bundesliga, Plätze 1–4");

        var zweite = ZeileMitLand(quoten, kontext, Deutschland());
        zweite.Spielklasse.Anzeige.Should().Be(BUNDESLIGA, "die Folgezeile schlägt die oberste Klasse vor");
        zweite.AbPlatz.Should().Be(5, "sie schließt hinter dem ersten Kontingent an");
        zweite.Ergibt.Should().Be("Bundesliga, Platz 5");
        zweite.Anzahl = 2;
        zweite.Ergibt.Should().Be("Bundesliga, Plätze 5–6");

        erste.SpielklassenOptionen.Should().NotContain(LandesQuoteZeile.GanzesLand, "Deutschland hat schon ein Kontingent");
        zweite.SpielklassenOptionen.Should().NotContain(LandesQuoteZeile.GanzesLand);
        quoten.LandesFreiePlaetze.Should().Be("30 freie Plätze", "36 Plätze in der Ligaphase, 6 davon für Deutschland");
    }

    [Fact]
    public async Task EntfernenGibtGanzesLandWiederFrei_UndMeldetDieAenderung()
    {
        using var umgebung = new ViewModelUmgebung();
        using var kontext = new SammelKontext();
        var quoten = await QuotenOeffnenAsync(umgebung, Deutschland());
        var erste = ZeileMitLand(quoten, kontext, Deutschland());
        Waehlen(erste, BUNDESLIGA, kontext);
        var zweite = ZeileMitLand(quoten, kontext, Deutschland());
        int geaendert = 0;
        quoten.Geaendert += () => geaendert++;

        quoten.LandesQuoteEntfernenCommand.Execute(zweite);

        quoten.LandesQuotenZeilen.Should().ContainSingle().Which.Should().BeSameAs(erste);
        geaendert.Should().BeGreaterThan(0, "das Entfernen ist eine Nutzeränderung");
        erste.SpielklassenOptionen.Should().Contain(LandesQuoteZeile.GanzesLand,
            "ohne weitere Zeile des Landes gilt „ganzes Land“ wieder");
    }

    [Fact]
    public async Task Pokalsieger_NebenKontingent_SchlaegtNachrueckenVor_HatFesteAnzahl_UndKommtNurEinmalVor()
    {
        using var umgebung = new ViewModelUmgebung();
        using var kontext = new SammelKontext();
        var quoten = await QuotenOeffnenAsync(umgebung, Deutschland());
        var erste = ZeileMitLand(quoten, kontext, Deutschland());
        Waehlen(erste, BUNDESLIGA, kontext);
        erste.Anzahl = 4;

        var zweite = ZeileMitLand(quoten, kontext, Deutschland());
        zweite.SpielklassenOptionen.Should().Contain(LandesQuoteZeile.PokalsiegerOption);
        zweite.Spielklasse = LandesQuoteZeile.PokalsiegerOption;
        kontext.AllesAusfuehren();

        zweite.AbPlatz.Should().Be(5, "nachgerückt wird hinter dem Bundesliga-Kontingent");
        zweite.Anzahl.Should().Be(1);
        zweite.AnzahlWaehlbar.Should().BeFalse("der Pokalsieger hat genau einen Platz");
        zweite.Ergibt.Should().Be("VfB Stuttgart, sonst Bundesliga ab Platz 5");

        var dritte = ZeileMitLand(quoten, kontext, Deutschland());
        dritte.SpielklassenOptionen.Should().NotContain(LandesQuoteZeile.PokalsiegerOption,
            "Deutschland hat schon ein Pokalsieger-Kontingent");
    }

    [Fact]
    public async Task LandOhnePyramide_HatKeineSpielklasse_UndWirdNichtNochEinmalAngeboten()
    {
        using var umgebung = new ViewModelUmgebung();
        using var kontext = new SammelKontext();
        var griechenland = new Land { Id = 2, Name = "Griechenland" };
        var quoten = await QuotenOeffnenAsync(umgebung, Deutschland(), griechenland);

        var erste = ZeileMitLand(quoten, kontext, griechenland);
        erste.SpielklasseWaehlbar.Should().BeFalse("ohne Pyramide gibt es keine Spielklasse");
        erste.Spielklasse.Should().Be(LandesQuoteZeile.GanzesLand);
        erste.Ergibt.Should().Be("—");

        quoten.LandesQuoteHinzufuegenCommand.Execute(null);
        var zweite = quoten.LandesQuotenZeilen[^1];
        zweite.LandOptionen.Select(l => l.Name).Should().Equal(["Deutschland"], "Griechenland hat schon eine Quote");
    }

    [Fact]
    public async Task KontingentPasstNicht_SetztDenFehlerAnAbPlatz_UndSperrtNichtDieAndereZeile()
    {
        using var umgebung = new ViewModelUmgebung();
        using var kontext = new SammelKontext();
        var quoten = await QuotenOeffnenAsync(umgebung, Deutschland());
        var zeile = ZeileMitLand(quoten, kontext, Deutschland());
        Waehlen(zeile, BUNDESLIGA, kontext);

        zeile.Anzahl = 20;
        var meldungen = quoten.MeldungenAktualisieren();

        meldungen.Should().ContainSingle(m => m.Text == PASST_NICHT && m.Feld == "AbPlatz" && m.Zeile == 0);
        zeile.Meldungen.Should().ContainSingle().Which.Feld.Should().Be("AbPlatz");
        zeile.Ergibt.Should().Be("passt nicht");
        FluentActions.Invoking(quoten.GepruefteEingaben).Should().Throw<Exception>("ungültige Quoten werden nicht gespeichert");

        zeile.Anzahl = 4;

        quoten.MeldungenAktualisieren().Should().BeEmpty();
        zeile.Meldungen.Should().BeEmpty();
    }

    // ── Bausteine ─────────────────────────────────────────────────────────────

    /// <summary>Deutschland mit Ligapyramide: Bundesliga bis Platz 18, 2. Bundesliga bis Platz 36, Pokalsieger VfB Stuttgart.
    /// Immer dieselbe Id: Quote und Land werden über sie verbunden.</summary>
    private static Land Deutschland()
    {
        var rangliste = new Rangliste { Name = "Deutschland", Pokalsieger = new Mannschaft { Name = "VfB Stuttgart" } };
        rangliste.Abschnitte.Add(new RanglistenAbschnitt { Name = "Bundesliga", Spielklasse = 1, BisPlatz = 18 });
        rangliste.Abschnitte.Add(new RanglistenAbschnitt { Name = "2. Bundesliga", Spielklasse = 2, BisPlatz = 36 });
        return new Land { Id = 1, Name = "Deutschland", Rangliste = rangliste };
    }

    /// <summary>Quoten-Bereich eines Turniers mit 36 Plätzen in der ersten Runde (Conference League) und diesen Ländern.</summary>
    private static async Task<TurnierQuotenViewModel> QuotenOeffnenAsync(ViewModelUmgebung umgebung, params Land[] laender)
    {
        var quoten = umgebung.Erzeugen<TurnierQuotenViewModel>();
        quoten.StammdatenSetzen([], laender);
        await quoten.LadenAsync(turnierInstanzId: 0, ersteRundeEingang: 36);
        return quoten;
    }

    /// <summary>Fügt eine Zeile hinzu und wählt das Land; der Abgleich der Auswahl läuft auf dem Takt.</summary>
    private static LandesQuoteZeile ZeileMitLand(TurnierQuotenViewModel quoten, SammelKontext kontext, Land land)
    {
        quoten.LandesQuoteHinzufuegenCommand.Execute(null);
        var zeile = quoten.LandesQuotenZeilen[^1];
        zeile.Land = quoten.AlleLaender.Single(l => l.Id == land.Id);
        kontext.AllesAusfuehren();
        return zeile;
    }

    private static void Waehlen(LandesQuoteZeile zeile, string spielklasse, SammelKontext kontext)
    {
        zeile.Spielklasse = zeile.SpielklassenOptionen.Single(o => o.Anzeige == spielklasse);
        kontext.AllesAusfuehren();
    }
}
