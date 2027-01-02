using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Turnierbaum;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Microsoft.EntityFrameworkCore;
using static Fussballturnierverwaltung.Tests.Praesentation.ViewModelTestdaten;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Nach einer Spielplanänderung zeigt der Turnierbaum ohne Rundenwechsel den neu berechneten Stand (#873).
/// Der gespeicherte Baum ist vor jeder Aktion veraltet (ein Knoten), berechnet sind es die zwei Halbfinals.</summary>
public class TurnierBaumNachSpielplanAenderungTests
{
    private const int VERALTET = 1;
    private const int HALBFINALS = 2;

    [Fact]
    public async Task NeuGenerieren_ZeigtDenNeuenBaum()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteMitBaumAsync(umgebung, VERALTET);
        umgebung.Dialog.BestaetigenAntwort = true;

        seite.SpielplanVm.NeuBefehl!.Execute(null);

        umgebung.Dialog.Bestaetigungen.Should().ContainSingle();
        seite.TurnierBaumVm.Knoten.Should().HaveCount(HALBFINALS);
    }

    [Fact]
    public async Task Aktivieren_ZeigtDenNeuenBaum()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteMitBaumAsync(umgebung, VERALTET);

        await seite.SpielplanVm.AktivierenAsync();

        seite.TurnierBaumVm.Knoten.Should().HaveCount(HALBFINALS);
    }

    [Fact]
    public async Task ErstEntstandenerBaum_WirdSichtbar()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteMitBaumAsync(umgebung, knoten: 0);
        seite.TurnierBaumVm.HatBaum.Should().BeFalse("davor gibt es keinen Baum");

        await seite.SpielplanVm.AktivierenAsync();

        seite.TurnierBaumVm.HatBaum.Should().BeTrue();
        seite.TurnierBaumVm.Knoten.Should().HaveCount(HALBFINALS);
    }

    [Fact]
    public async Task ErgebnisLoeschen_ZeigtDenNeuenBaum()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteMitBaumAsync(umgebung, VERALTET, mitErgebnis: true);
        var vm = seite.SpielplanVm;
        vm.AusgewaehlteSpiel = vm.Spiele[0];
        umgebung.Dialog.BestaetigenAntwort = true;

        vm.LoeschenBefehl!.Execute(null);

        umgebung.Dialog.Bestaetigungen.Should().ContainSingle();
        seite.TurnierBaumVm.Knoten.Should().HaveCount(HALBFINALS);
    }

    [Fact]
    public async Task SpielmengeBearbeiten_ZeigtDenNeuenBaum()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteMitBaumAsync(umgebung, VERALTET);

        await ((ISpielmengenKontext)seite.SpielplanVm).SpielmengeBearbeitenAsync(
            "Test", "Test", () => Task.CompletedTask, AuswahlDanach.Wiederherstellen, finaleAbgleichen: false);

        seite.TurnierBaumVm.Knoten.Should().HaveCount(HALBFINALS);
    }

    /// <summary>Das zweite Halbfinal-Ergebnis legt das Finale automatisch an; seine Karte zeigt das Spiel.</summary>
    [Fact]
    public async Task ErgebnisSpeichern_ZeigtDasNeueFinale()
    {
        using var umgebung = new ViewModelUmgebung();
        var instanz = await VorbelegbaresTurnierAsync(umgebung);
        await VorbelegungAbschliessenAsync(umgebung, instanz);
        FinaleAnlegen(umgebung, instanz.Id);
        HalbfinaleSpielen(umgebung);
        var seite = umgebung.Erzeugen<SpielplanUndBaumViewModel>();
        await seite.InstanzSetzenAsync(instanz);
        var vm = seite.SpielplanVm;
        vm.AusgewaehlteRunde = vm.Runden.Single(r => r.Name == HALBFINALE);
        await vm.AktivierenAsync();
        FinaleKarte(seite).SpielId.Should().BeNull("davor ist das Finale offen");

        vm.AusgewaehlteSpiel = vm.Spiele[1];
        vm.Formular.HeimToreRegulaer = "2";
        vm.SpeichernBefehl!.Execute(null);

        vm.Fehlermeldung.Should().BeNull();
        FinaleKarte(seite).SpielId.Should().NotBeNull();
    }

    private static BracketKnotenAnzeige FinaleKarte(SpielplanUndBaumViewModel seite) =>
        seite.TurnierBaumVm.Knoten.Single(k => k.RundenIndex == 1);

    private static void FinaleAnlegen(ViewModelUmgebung umgebung, int instanzId) =>
        umgebung.Vorbereiten(ctx =>
        {
            ctx.TurnierRunden.Add(new TurnierRunde
            {
                TurnierInstanzId = instanzId, Name = "Finale", Reihenfolge = 3, Rundenart = Rundenart.KoRunde,
                EingangsMannschaftsanzahl = 2, AusgangsMannschaftsanzahl = 1
            });
            var halbfinalspiele = ctx.Spiele.Where(s => s.TurnierRunde.Name == HALBFINALE).OrderBy(s => s.Spielnummer);
            var teams = ctx.Mannschaften.OrderBy(m => m.Id).Skip(2).Take(2).ToList();
            var zweites = halbfinalspiele.ToList()[1];
            zweites.HeimMannschaftId = teams[0].Id;
            zweites.AuswaertsMannschaftId = teams[1].Id;
        });

    /// <summary>Öffnet die Seite beim Halbfinale; der gespeicherte Baum hat danach <paramref name="knoten"/> Knoten.</summary>
    private static async Task<SpielplanUndBaumViewModel> SeiteMitBaumAsync(
        ViewModelUmgebung umgebung, int knoten, bool mitErgebnis = false)
    {
        var instanz = await VorbelegbaresTurnierAsync(umgebung);
        await VorbelegungAbschliessenAsync(umgebung, instanz);
        if (mitErgebnis) HalbfinaleSpielen(umgebung);

        var seite = umgebung.Erzeugen<SpielplanUndBaumViewModel>();
        await seite.InstanzSetzenAsync(instanz);
        seite.SpielplanVm.AusgewaehlteRunde = seite.SpielplanVm.Runden.Single(r => r.Name == HALBFINALE);

        BaumErsetzen(umgebung, instanz.Id, knoten);
        await seite.TurnierBaumVm.InstanzSetzenAsync(instanz);
        seite.TurnierBaumVm.Knoten.Should().HaveCount(knoten, "davor steht der veraltete Baum");
        return seite;
    }

    private static void BaumErsetzen(ViewModelUmgebung umgebung, int instanzId, int knoten) =>
        umgebung.Vorbereiten(ctx =>
        {
            ctx.TurnierBaeume.RemoveRange(
                ctx.TurnierBaeume.Include(b => b.Knoten).Where(b => b.TurnierInstanzId == instanzId));
            ctx.SaveChanges();
            if (knoten == 0) return;

            var baum = new TurnierBaum { TurnierInstanzId = instanzId };
            for (int i = 0; i < knoten; i++)
                baum.Knoten.Add(new TurnierBaumKnoten { Runde = 1 });
            ctx.TurnierBaeume.Add(baum);
        });

    private static void HalbfinaleSpielen(ViewModelUmgebung umgebung) =>
        umgebung.Vorbereiten(ctx =>
        {
            var mannschaften = ctx.Mannschaften.OrderBy(m => m.Id).Take(2).ToList();
            var spiel = ctx.Spiele.Where(s => s.TurnierRunde.Name == HALBFINALE).OrderBy(s => s.Spielnummer).First();
            spiel.HeimMannschaftId = mannschaften[0].Id;
            spiel.AuswaertsMannschaftId = mannschaften[1].Id;
            spiel.Status = SpielStatus.Abgeschlossen;
            ctx.SpielErgebnisse.Add(new SpielErgebnis
            {
                SpielId = spiel.Id, HeimToreRegulaer = 1, AuswaertsToreRegulaer = 0,
                EntscheidungArt = EntscheidungArt.RegulaereSpielzeit, SiegerMannschaftId = mannschaften[0].Id
            });
        });
}
