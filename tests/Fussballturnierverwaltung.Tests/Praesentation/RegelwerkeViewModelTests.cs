using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Enums;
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

    private static void Waehlen(RegelwerkeViewModel seite, string regelset) =>
        seite.AusgewaehltesRankingSet = seite.RankingSetOptionen.Single(o => o.Anzeige == regelset);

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
