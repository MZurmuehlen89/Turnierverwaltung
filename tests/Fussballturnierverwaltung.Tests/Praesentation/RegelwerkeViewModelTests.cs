using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Zustandslogik der Regelwerkpflege ohne Oberfläche (#782): Live-Prüfung des Punktesystems (#602), Hinweis
/// zum direkten Vergleich (#628) und Löschen nach Bestätigung. Speichern mit Neuladen, Feldmarkierung und Bindungen
/// bleiben den GUI-Szenarien.</summary>
public class RegelwerkeViewModelTests
{
    private const string WIEDERHOLT = "Mit Wiederholung";
    private const string OHNE_WIEDERHOLUNG = "Ohne Wiederholung";
    private const string OHNE_VERGLEICH = "Ohne direkten Vergleich";

    [Fact]
    public async Task SiegNichtMehrWertAlsUnentschieden_SperrtSpeichernUndMarkiertDenSieg()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteOeffnenAsync(umgebung);
        seite.NeuCommand.Execute(null);
        seite.Name = "Testregel";

        seite.PunkteSieg = 1;

        seite.FormularFehler.Should().ContainSingle().Which.Feld.Should().Be("PunkteFuerSieg");
        seite.FormularFehler[0].Text.Should().StartWith("Punkte für Sieg (1) müssen größer als für Unentschieden (1) sein");
        seite.SpeichernCommand.CanExecute(null).Should().BeFalse();

        seite.PunkteSieg = 3;

        seite.FormularFehler.Should().BeEmpty();
        seite.SpeichernCommand.CanExecute(null).Should().BeTrue();
    }

    [Fact]
    public async Task Regelset_ZeigtDenHinweisZumDirektenVergleich()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteOeffnenAsync(umgebung);
        seite.NeuCommand.Execute(null);

        seite.HatDirektVergleichHinweis.Should().BeFalse("ohne Regelset gibt es keinen Hinweis");

        Waehlen(seite, WIEDERHOLT);
        seite.DirektVergleichHinweis.Should().Contain("Mini-Tabelle").And.Contain("neu gerechnet");

        Waehlen(seite, OHNE_WIEDERHOLUNG);
        seite.DirektVergleichHinweis.Should().Contain("Mini-Tabelle").And.Contain("folgenden Kriterien");

        Waehlen(seite, OHNE_VERGLEICH);
        seite.HatDirektVergleichHinweis.Should().BeFalse();
    }

    [Fact]
    public async Task Loeschen_EntferntErstNachBestaetigung()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteOeffnenAsync(umgebung);
        seite.Ausgewaehltes = seite.Regelwerke.Single();

        await seite.LoeschenCommand.ExecuteAsync(null);

        seite.Regelwerke.Should().ContainSingle("ein „Nein“ lässt das Regelwerk stehen");

        umgebung.Dialog.BestaetigenAntwort = true;
        await seite.LoeschenCommand.ExecuteAsync(null);

        seite.Regelwerke.Should().BeEmpty();
        umgebung.Dialog.Bestaetigungen.Should().HaveCount(2);
    }

    [Fact]
    public async Task Auswahl_FuelltDasFormular_SortiertOhneAenderungUndPrueftNeu()
    {
        using var umgebung = new ViewModelUmgebung();
        umgebung.Vorbereiten(ctx =>
        {
            var set = Regelset("Set", new RankingRegel { Name = "Tordifferenz", Regelart = RankingRegelArt.Tordifferenz }, wiederholen: false);
            ctx.RankingRegelSets.Add(set);
            var voll = new Regelwerk
            {
                Name = "A Voll", Beschreibung = "Alles gesetzt", GueltigVon = new DateOnly(1990, 1, 1),
                GueltigBis = new DateOnly(2000, 12, 31), RankingRegelSet = set
            };
            voll.PunkteRegeln.Add(new PunkteRegel { PunkteFuerSieg = 2, PunkteFuerUnentschieden = 2, PunkteFuerNiederlage = 1 });
            voll.Entscheidungsverfahren.Add(new EntscheidungsVerfahren { Reihenfolge = 2, VerfahrenArt = VerfahrenArt.Elfmeterschiessen });
            voll.Entscheidungsverfahren.Add(new EntscheidungsVerfahren { Reihenfolge = 1, VerfahrenArt = VerfahrenArt.GoldenGoal });
            ctx.Regelwerke.Add(voll);
            ctx.Regelwerke.Add(new Regelwerk { Name = "B Kahl", RankingRegelSetId = 999 });
        });
        var seite = umgebung.Erzeugen<RegelwerkeViewModel>();
        await seite.AktivierenAsync();

        seite.Ausgewaehltes = seite.Regelwerke.Single(r => r.Name == "A Voll");

        Formular(seite).Should().Be((true, "A Voll", "Alles gesetzt", "1990", "2000", 2, 2, 1, "Set"));
        seite.AusgewaehlteVerfahren.Should().Equal(VerfahrenArt.GoldenGoal, VerfahrenArt.Elfmeterschiessen);
        seite.FormularFehler.Should().ContainSingle("Sieg und Unentschieden sind gleich viel wert")
            .Which.Feld.Should().Be("PunkteFuerSieg");
        UnveraendertPruefen(seite);

        seite.Ausgewaehltes = seite.Regelwerke.Single(r => r.Name == "B Kahl");

        Formular(seite).Should().Be((true, "B Kahl", "", "", "", 3, 1, 0, "— Keines —"));
        seite.AusgewaehlteVerfahren.Should().BeEmpty();
        seite.FormularFehler.Should().BeEmpty();
        UnveraendertPruefen(seite);

        // Aus dem Repository kommen die Verfahren schon sortiert; das Formular sortiert auch selbst.
        var unsortiert = new Regelwerk { Name = "C Unsortiert" };
        unsortiert.Entscheidungsverfahren.Add(new EntscheidungsVerfahren { Reihenfolge = 2, VerfahrenArt = VerfahrenArt.Losentscheid });
        unsortiert.Entscheidungsverfahren.Add(new EntscheidungsVerfahren { Reihenfolge = 1, VerfahrenArt = VerfahrenArt.SilverGoal });
        seite.Ausgewaehltes = unsortiert;

        seite.AusgewaehlteVerfahren.Should().Equal(VerfahrenArt.SilverGoal, VerfahrenArt.Losentscheid);

        seite.Ausgewaehltes = seite.Regelwerke.Single(r => r.Name == "A Voll");
        seite.Ausgewaehltes = null;

        Formular(seite).Should().Be((false, "", "", "", "", 3, 1, 0, "— Keines —"));
        seite.AusgewaehlteVerfahren.Should().BeEmpty();
        seite.FormularFehler.Should().BeEmpty();
        UnveraendertPruefen(seite);
    }

    private static (bool, string, string, string, string, int, int, int, string) Formular(RegelwerkeViewModel s) =>
        (s.FormularAktiv, s.Name, s.Beschreibung, s.GueltigVon, s.GueltigBis, s.PunkteSieg, s.PunkteUnentschieden,
            s.PunkteNiederlage, s.AusgewaehltesRankingSet.Anzeige);

    private static void UnveraendertPruefen(RegelwerkeViewModel seite)
    {
        seite.IstNeuModus.Should().BeFalse();
        seite.Fehlermeldung.Should().BeNull();
        seite.HatUngespeicherteAenderungen.Should().BeFalse();
        seite.AbbrechenCommand.CanExecute(null).Should().BeFalse();
    }

    private static void Waehlen(RegelwerkeViewModel seite, string regelset) =>
        seite.AusgewaehltesRankingSet = seite.RankingSetOptionen.Single(o => o.Anzeige == regelset);

    // Ohne ListView (Web) wird die Auswahl beim Neuladen nicht geleert, und EF liefert dieselbe Instanz wieder (#818)
    [Fact]
    public async Task AenderungGespeichert_IstNichtsMehrUngespeichert()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteOeffnenAsync(umgebung);
        seite.Ausgewaehltes = seite.Regelwerke.Single();
        seite.Name = "Umbenannt";

        await seite.SpeichernCommand.ExecuteAsync(null);

        seite.Fehlermeldung.Should().BeNull();
        seite.HatUngespeicherteAenderungen.Should().BeFalse("die Änderung ist gespeichert");
    }

    // ── Auswahlwechsel mit ungespeicherten Änderungen (#812) ──────────────────

    [Fact]
    public async Task Listenwechsel_Abbrechen_LaesstAuswahlUndEingabeStehen()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await MitAenderungAmErstenAsync(umgebung);

        Waehlen(seite.Regelwerke, "Zweites", seite);

        seite.Ausgewaehltes!.Name.Should().Be("Erstes");
        seite.Name.Should().Be("Geändert");
        seite.HatUngespeicherteAenderungen.Should().BeTrue();
        umgebung.Dialog.Rueckfragen.Should().Be(1);
    }

    [Fact]
    public async Task Listenwechsel_Verwerfen_ZeigtDenNeuenEintrag()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await MitAenderungAmErstenAsync(umgebung);
        umgebung.Dialog.UngespeichertAntwort = UngespeichertAntwort.Verwerfen;

        Waehlen(seite.Regelwerke, "Zweites", seite);

        seite.Name.Should().Be("Zweites");
        seite.Ausgewaehltes!.Name.Should().Be("Zweites");
        seite.HatUngespeicherteAenderungen.Should().BeFalse();
    }

    [Fact]
    public async Task Listenwechsel_Speichern_SpeichertUndZeigtDenNeuenEintrag()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await MitAenderungAmErstenAsync(umgebung);
        umgebung.Dialog.UngespeichertAntwort = UngespeichertAntwort.Speichern;

        Waehlen(seite.Regelwerke, "Zweites", seite);

        seite.Regelwerke.Select(r => r.Name).Should().BeEquivalentTo("Geändert", "Zweites");
        seite.Name.Should().Be("Zweites");
        seite.Ausgewaehltes!.Name.Should().Be("Zweites");
        seite.HatUngespeicherteAenderungen.Should().BeFalse();
    }

    [Fact]
    public async Task Listenwechsel_SpeichernMitMeldung_BleibtBeimAltenEintrag()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await MitAenderungAmErstenAsync(umgebung);
        seite.Name = "";
        umgebung.Dialog.UngespeichertAntwort = UngespeichertAntwort.Speichern;

        Waehlen(seite.Regelwerke, "Zweites", seite);

        seite.Ausgewaehltes!.Name.Should().Be("Erstes");
        seite.Name.Should().BeEmpty();
        seite.HatUngespeicherteAenderungen.Should().BeTrue();
    }

    [Fact]
    public async Task Listenwechsel_SpeichernScheitertInDerDatenbank_BleibtBeimAltenEintrag()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await MitAenderungAmErstenAsync(umgebung);
        umgebung.Vorbereiten(ctx => ctx.Regelwerke.Remove(ctx.Regelwerke.Single(r => r.Name == "Erstes")));
        umgebung.Dialog.UngespeichertAntwort = UngespeichertAntwort.Speichern;

        Waehlen(seite.Regelwerke, "Zweites", seite);

        seite.Fehlermeldung.Should().NotBeNull();
        seite.Name.Should().Be("Geändert");
        seite.Ausgewaehltes!.Name.Should().Be("Erstes");
    }

    [Fact]
    public async Task Listenwechsel_OhneAenderungen_FragtNicht()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await MitAenderungAmErstenAsync(umgebung);
        seite.AbbrechenCommand.Execute(null);

        Waehlen(seite.Regelwerke, "Zweites", seite);
        Waehlen(seite.Regelwerke, "Erstes", seite);

        umgebung.Dialog.Rueckfragen.Should().Be(0);
        seite.Name.Should().Be("Erstes");
    }

    // Die ListView leert die Auswahl, wenn die Suche den Eintrag ausblendet
    [Fact]
    public async Task SucheBlendetEintragAus_FormularBleibtUndSpeichernTrifftIhn()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await MitAenderungAmErstenAsync(umgebung);

        seite.Suchbegriff = "Zweites";
        seite.Ausgewaehltes = null;

        seite.Name.Should().Be("Geändert");
        umgebung.Dialog.Rueckfragen.Should().Be(0);

        await seite.SpeichernCommand.ExecuteAsync(null);

        seite.Fehlermeldung.Should().BeNull();
        seite.Regelwerke.Select(r => r.Name).Should().BeEquivalentTo("Geändert", "Zweites");
        seite.HatUngespeicherteAenderungen.Should().BeFalse();
    }

    [Fact]
    public async Task Neu_FragtBeiAenderungen_AbbrechenLaesstAllesStehen()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await MitAenderungAmErstenAsync(umgebung);

        await seite.NeuCommand.ExecuteAsync(null);

        umgebung.Dialog.Rueckfragen.Should().Be(1);
        seite.IstNeuModus.Should().BeFalse();
        seite.Name.Should().Be("Geändert");
        seite.Ausgewaehltes!.Name.Should().Be("Erstes");

        umgebung.Dialog.UngespeichertAntwort = UngespeichertAntwort.Verwerfen;
        await seite.NeuCommand.ExecuteAsync(null);

        seite.IstNeuModus.Should().BeTrue();
        seite.Name.Should().BeEmpty();
        seite.Ausgewaehltes.Should().BeNull();
    }

    private static void Waehlen(IEnumerable<Regelwerk> regelwerke, string name, RegelwerkeViewModel seite) =>
        seite.Ausgewaehltes = regelwerke.Single(r => r.Name == name);

    /// <summary>Zwei Regelwerke, das erste gewählt und umbenannt.</summary>
    private static async Task<RegelwerkeViewModel> MitAenderungAmErstenAsync(ViewModelUmgebung umgebung)
    {
        umgebung.Vorbereiten(ctx =>
        {
            ViewModelTestdaten.RegelwerkOhneVerfahren(ctx, "Erstes");
            ViewModelTestdaten.RegelwerkOhneVerfahren(ctx, "Zweites");
        });
        var seite = umgebung.Erzeugen<RegelwerkeViewModel>();
        await seite.AktivierenAsync();
        Waehlen(seite.Regelwerke, "Erstes", seite);
        seite.Name = "Geändert";
        return seite;
    }

    /// <summary>Die Seite mit einem Regelwerk und drei Ranking-Regelsets.</summary>
    private static async Task<RegelwerkeViewModel> SeiteOeffnenAsync(ViewModelUmgebung umgebung)
    {
        umgebung.Vorbereiten(ctx =>
        {
            ViewModelTestdaten.RegelwerkOhneVerfahren(ctx, "Vorhanden");
            var vergleich = new RankingRegel { Name = "Direkter Vergleich", Regelart = RankingRegelArt.DirekterVergleichPunkte };
            var differenz = new RankingRegel { Name = "Tordifferenz", Regelart = RankingRegelArt.Tordifferenz };
            ctx.RankingRegelSets.AddRange(
                Regelset(WIEDERHOLT, vergleich, wiederholen: true),
                Regelset(OHNE_WIEDERHOLUNG, vergleich, wiederholen: false),
                Regelset(OHNE_VERGLEICH, differenz, wiederholen: false));
        });
        var seite = umgebung.Erzeugen<RegelwerkeViewModel>();
        await seite.AktivierenAsync();
        return seite;
    }

    private static RankingRegelSet Regelset(string name, RankingRegel regel, bool wiederholen)
    {
        var set = new RankingRegelSet { Name = name, DirektenVergleichWiederholen = wiederholen };
        set.Eintraege.Add(new RankingRegelSetEintrag { RankingRegel = regel, Reihenfolge = 1 });
        return set;
    }
}
