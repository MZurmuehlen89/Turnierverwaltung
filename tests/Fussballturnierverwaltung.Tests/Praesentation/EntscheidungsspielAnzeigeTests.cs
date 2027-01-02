using FluentAssertions;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Application.Statistiken;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Tests.Spielplan;
using Microsoft.EntityFrameworkCore;
using static Fussballturnierverwaltung.Tests.Spielplan.EntscheidungsspielLiga;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>#484 K12/K13: Entscheidungsspiele in der Spielliste, offene Plätze und Hinweissatz unter der Tabelle.</summary>
public class EntscheidungsspielAnzeigeTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Spielliste_ZeigtHinUndRueckspielHinterDemLetztenSpieltag()
    {
        using var umgebung = await LigaAsync(EntscheidungsspielFormat.HinUndRueckspiel, EntscheidungsspielOrt.BesserPlatzierter);

        var vm = await SpielplanAsync(umgebung);

        vm.Fokus.Optionen.Select(o => o.Anzeige).Should().Equal("Alle Spieltage", "1. Spieltag", "Entscheidungsspiel");
        vm.Fokus.AusgewaehlteOption = vm.Fokus.Optionen[^1];
        vm.Fokus.Spiele.Select(s => s.SpieltagAnzeige).Should().Equal("Hinspiel", "Rückspiel");
        vm.Fokus.Spiele.Select(s => s.GruppenKopf).Should().Equal("Entscheidungsspiel um Platz 1", null);
        vm.Fokus.GewaehlterSpieltag.Should().BeNull("Entscheidungsspiele sind kein Spieltag");
    }

    [Fact]
    public async Task Spielliste_Einzelspiel_NenntDenNeutralenPlatzUnterAllenSpieltagen()
    {
        using var umgebung = await LigaAsync(EntscheidungsspielFormat.Einzelspiel);

        var vm = await SpielplanAsync(umgebung);
        vm.Fokus.AusgewaehlteOption = vm.Fokus.Optionen[0];

        var zeile = vm.Fokus.Spiele[^1];
        zeile.SpieltagAnzeige.Should().Be("Entsch.");
        zeile.GruppenKopf.Should().Be("Entscheidungsspiel um Platz 1 · neutraler Platz");
        vm.Fokus.Spiele.SkipLast(1).Should().OnlyContain(s => s.GruppenKopf == null);
    }

    [Fact]
    public async Task Spielliste_ZeigtUnterDemRueckspielDasGesamtergebnis()
    {
        using var umgebung = await LigaAsync(EntscheidungsspielFormat.HinUndRueckspiel, EntscheidungsspielOrt.BesserPlatzierter);
        ImElfmeterschiessen(umgebung);

        var vm = await SpielplanAsync(umgebung);
        vm.Fokus.AusgewaehlteOption = vm.Fokus.Optionen[^1];

        vm.Fokus.Spiele[^1].GesamtText.Should().StartWith("Gesamt 1:1");
    }

    [Fact]
    public void Mannschaftsseite_NenntDasEntscheidungsspiel()
    {
        var spiel = new Spiel { EntscheidetPlatz = 1, TurnierRunde = new TurnierRunde { Name = "Liga", Rundenart = Rundenart.Liga } };
        var sicht = new MannschaftsSpiel(new Mannschaft(), true, false, 1, 0, null, null, 0, 0, new PunkteRegel(), spiel);

        MannschaftsSeitenBuilder.RundenText(sicht, []).Should().Be("Liga · Entscheidungsspiel");
    }

    [Fact]
    public async Task Tabelle_MarkiertOffenePlaetzeUndNenntDieBegegnung()
    {
        using var umgebung = await LigaAsync(EntscheidungsspielFormat.HinUndRueckspiel, EntscheidungsspielOrt.BesserPlatzierter);
        var (besser, schlechter) = Paarung(umgebung);

        var vm = await TabelleAsync(umgebung);

        vm.LigaTabelleAnzeige.Select(e => e.RangAnzeige).Should().Equal("1?", "2?", "3", "4");
        vm.LigaTabelleAnzeige[0].RangBeschreibung.Should().Be("1, Platz offen");
        vm.LigaEntscheidungshinweise.Should().Equal(
            $"Platz 1 und 2 sind offen: {besser} und {schlechter} spielen in Hin- und Rückspiel um Platz 1.");
    }

    [Fact]
    public async Task Tabelle_NachDemElfmeterschiessenNenntSieDenAusgang()
    {
        using var umgebung = await LigaAsync(EntscheidungsspielFormat.HinUndRueckspiel, EntscheidungsspielOrt.BesserPlatzierter);
        var (besser, schlechter) = Paarung(umgebung);
        ImElfmeterschiessen(umgebung);

        var vm = await TabelleAsync(umgebung);

        vm.LigaTabelleAnzeige.Select(e => e.RangAnzeige).Should().Equal("1", "2", "3", "4");
        vm.LigaEntscheidungshinweise.Should().Equal(
            $"Entscheidungsspiel um Platz 1: {besser} gewinnt gegen {schlechter}, gesamt 1:1, 4:3 im Elfmeterschießen.");
    }

    [Theory]
    [InlineData(2, 1, 0, "{0} gewinnt 2:1 gegen {1}.")]
    [InlineData(0, 2, 0, "{1} gewinnt 2:0 gegen {0}.")]
    [InlineData(1, 1, 1, "{0} gewinnt 2:1 (1:1) n.V. gegen {1}.")]
    public async Task Tabelle_EinzelspielNenntDasErgebnisAusSichtDesSiegers(
        int heimTore, int auswaertsTore, int toreVerlaengerung, string erwartet)
    {
        using var umgebung = await LigaAsync(EntscheidungsspielFormat.Einzelspiel);
        var (besser, schlechter) = Paarung(umgebung);
        Spielen(umgebung, s => !s.IstRueckspiel, heimTore, auswaertsTore, spiel =>
        {
            if (toreVerlaengerung == 0) return;
            spiel.Ergebnis!.HeimToreVerlaengerung = toreVerlaengerung;
            spiel.Ergebnis.AuswaertsToreVerlaengerung = 0;
            spiel.Ergebnis.EntscheidungArt = EntscheidungArt.Verlaengerung;
            spiel.Ergebnis.SiegerMannschaftId = spiel.HeimMannschaftId;
        });

        var vm = await TabelleAsync(umgebung);

        vm.LigaEntscheidungshinweise.Should().Equal(
            "Entscheidungsspiel um Platz 1: " + string.Format(erwartet, besser, schlechter));
    }

    // ── Aufbau ────────────────────────────────────────────────────────────────

    private static async Task<ViewModelUmgebung> LigaAsync(
        EntscheidungsspielFormat format, EntscheidungsspielOrt ort = EntscheidungsspielOrt.Neutral)
    {
        var umgebung = new ViewModelUmgebung();
        umgebung.Vorbereiten(ctx => Anlegen(ctx, format, ort));
        await umgebung.Erzeugen<EntscheidungsspielAutomatik>().AbgleichenAsync(INSTANZ, Ct);
        return umgebung;
    }

    private static async Task<SpielplanViewModel> SpielplanAsync(ViewModelUmgebung umgebung)
    {
        var vm = umgebung.Erzeugen<SpielplanViewModel>();
        await vm.InstanzSetzenAsync(umgebung.Kontext.TurnierInstanzen.Single(i => i.Id == INSTANZ));
        vm.AusgewaehlteRunde = vm.Runden.Single(r => r.Id == RUNDE);
        return vm;
    }

    private static async Task<RundenTabellenViewModel> TabelleAsync(ViewModelUmgebung umgebung)
    {
        var runden = umgebung.Kontext.TurnierRunden.ToList();
        var vm = umgebung.Erzeugen<RundenTabellenViewModel>();
        await vm.FokusRundeSetzenAsync(runden.Single(r => r.Id == RUNDE), runden);
        return vm;
    }

    /// <summary>Besser und schlechter Platzierter: Das entscheidende Spiel hat den besser Platzierten zu Hause.</summary>
    private static (string Besser, string Schlechter) Paarung(ViewModelUmgebung umgebung)
    {
        var letztes = Entscheidungsspiele(umgebung.Kontext)[^1];
        return ($"Team {letztes.HeimMannschaftId}", $"Team {letztes.AuswaertsMannschaftId}");
    }

    // Hin 1:0, Rück 1:0, also 1:1; der besser Platzierte gewinnt das Elfmeterschießen 4:3.
    private static void ImElfmeterschiessen(ViewModelUmgebung umgebung)
    {
        Spielen(umgebung, s => !s.IstRueckspiel, 1, 0);
        Spielen(umgebung, s => s.IstRueckspiel, 1, 0, spiel =>
        {
            spiel.Ergebnis!.HeimElfmetertore = 4;
            spiel.Ergebnis.AuswaertsElfmetertore = 3;
            spiel.Ergebnis.EntscheidungArt = EntscheidungArt.Elfmeterschiessen;
        });
    }

    private static void Spielen(
        ViewModelUmgebung umgebung, Func<Spiel, bool> welches, int heimTore, int auswaertsTore,
        Action<Spiel>? anpassen = null) =>
        umgebung.Vorbereiten(ctx =>
        {
            var spiel = Entscheidungsspiele(ctx).Single(welches);
            ErgebnisSetzen(ctx, spiel.Id, heimTore, auswaertsTore);
            anpassen?.Invoke(spiel);
        });
}
