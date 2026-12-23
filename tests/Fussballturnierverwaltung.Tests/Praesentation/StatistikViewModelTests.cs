using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Microsoft.EntityFrameworkCore;
using static Fussballturnierverwaltung.Tests.Praesentation.ViewModelTestdaten;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Statistik-Reiter ohne Oberfläche (#806).</summary>
public class StatistikViewModelTests
{
    private const string NICHT_ERMITTELBAR = "Turniersieger nicht ermittelbar";

    [Fact]
    public async Task MeldungZumTurniersieger_BleibtStehen_WennDerTabellenverlaufGeladenWurde()
    {
        using var umgebung = new ViewModelUmgebung();
        var vm = await OhneErmittelbarenTurniersiegerAsync(umgebung);
        vm.Fehlermeldung.Should().StartWith(NICHT_ERMITTELBAR, "sonst prüft der Test nichts");

        await AuswaehlenAsync(vm, StatistikAuswertungsart.Tabellenverlauf);
        await AuswaehlenAsync(vm, StatistikAuswertungsart.Turnier);

        vm.Fehlermeldung.Should().StartWith(NICHT_ERMITTELBAR);
    }

    /// <summary>Zwei Ligen, die letzte ohne Regelwerk (auch kein Turnierstandard): Ihre Tabelle und damit der Meister
    /// sind nicht berechenbar, der Verlauf der ersten Liga lädt ohne Fehler.</summary>
    private static async Task<StatistikViewModel> OhneErmittelbarenTurniersiegerAsync(ViewModelUmgebung umgebung)
    {
        umgebung.Vorbereiten(ctx =>
        {
            var turnier = Turnier(ctx);
            turnier.Runden.Add(new TurnierRunde
                { Name = "Vorrunde", Reihenfolge = 1, Rundenart = Rundenart.Liga, Regelwerk = RegelwerkMitVerfahren(ctx, "Liga") });
            turnier.Runden.Add(new TurnierRunde { Name = "Endrunde", Reihenfolge = 2, Rundenart = Rundenart.Liga });
        });
        var instanz = await umgebung.Kontext.TurnierInstanzen.Include(i => i.Runden).SingleAsync();
        var vm = umgebung.Erzeugen<StatistikViewModel>();
        await vm.InstanzSetzenAsync(instanz, istAktiv: true);
        return vm;
    }

    // Die Auswahl lädt den Verlauf nebenläufig unter dem Schutz; wer ihn betreten darf, hat ihn abgewartet.
    private static async Task AuswaehlenAsync(StatistikViewModel vm, StatistikAuswertungsart art)
    {
        vm.AusgewaehlteAuswertung = vm.Auswertungen.Single(a => a.Art == art);
        using var schutz = await vm.TabellenVerlauf.DbContextSchutz.BetretenAsync();
    }
}
