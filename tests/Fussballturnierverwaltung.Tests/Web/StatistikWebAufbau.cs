using Bunit;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Tests.Praesentation;
using Fussballturnierverwaltung.Web.Components.Seiten.Turnierdurchfuehrung;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>Der Web-Reiter „Statistik“ (#806) über dem Turnier aus zwei Vierergruppen und Halbfinale
/// (<see cref="ViewModelTestdaten"/>). Die Daten entstehen in einem eigenen Scope, damit das ViewModel sie laden muss.
/// Die Umgebung bietet den Reiter an; in der App folgt das mit den Sprüngen.</summary>
internal static class StatistikWebAufbau
{
    public static BunitContext Umgebung() =>
        KomponentenUmgebung.Erstellen(dienste => dienste.AddSingleton(TurnierReiterAngebot.ALLE));

    /// <param name="mitErgebnissen">Alle Gruppenspiele sind gespielt, sonst nur ausgelost.</param>
    /// <param name="anpassen">Ändert die angelegten Daten, bevor das ViewModel sie lädt.</param>
    public static async Task<(IRenderedComponent<StatistikReiter> Reiter, StatistikViewModel Vm)> ReiterAsync(
        BunitContext kontext, bool mitErgebnissen = true, Action<TurnierverwaltungDbContext>? anpassen = null)
    {
        await AnlegenAsync(kontext, mitErgebnissen, anpassen);

        var vm = kontext.Services.GetRequiredService<StatistikViewModel>();
        var instanz = await kontext.Services.GetRequiredService<TurnierverwaltungDbContext>()
            .TurnierInstanzen.Include(i => i.Runden).SingleAsync(Xunit.TestContext.Current.CancellationToken);
        await vm.InstanzSetzenAsync(instanz, istAktiv: true);
        return (kontext.Render<StatistikReiter>(p => p.Add(r => r.ViewModel, vm).Add(r => r.HatTurnier, true)), vm);
    }

    private static async Task AnlegenAsync(
        BunitContext kontext, bool mitErgebnissen, Action<TurnierverwaltungDbContext>? anpassen)
    {
        using var scope = kontext.Services.CreateScope();
        var daten = scope.ServiceProvider.GetRequiredService<TurnierverwaltungDbContext>();
        ViewModelTestdaten.VorbelegbaresTurnierAnlegen(daten);
        await daten.SaveChangesAsync(Xunit.TestContext.Current.CancellationToken);

        var instanz = daten.TurnierInstanzen.Single();
        await ViewModelTestdaten.GruppenAuslosenAsync(daten, scope.ServiceProvider.GetRequiredService<AuslosungService>(), instanz);
        if (mitErgebnissen) SpieleSpielen(daten);
        anpassen?.Invoke(daten);
        await daten.SaveChangesAsync(Xunit.TestContext.Current.CancellationToken);
    }

    // Verschiedene Ergebnisse samt Halbzeitstand, damit die Ranglisten sich unterscheiden
    private static void SpieleSpielen(TurnierverwaltungDbContext daten)
    {
        var spiele = daten.Spiele.Where(s => s.HeimMannschaftId != null).OrderBy(s => s.Id).ToList();
        foreach (var (spiel, i) in spiele.Select((s, i) => (s, i)))
        {
            int heim = i % 4, auswaerts = i % 3;
            spiel.Status = SpielStatus.Abgeschlossen;
            daten.SpielErgebnisse.Add(new SpielErgebnis
            {
                SpielId = spiel.Id, HeimToreRegulaer = heim, AuswaertsToreRegulaer = auswaerts,
                HalbzeitHeimTore = heim / 2, HalbzeitAuswaertsTore = (auswaerts + 1) / 2,
                SiegerMannschaftId = heim > auswaerts ? spiel.HeimMannschaftId
                    : auswaerts > heim ? spiel.AuswaertsMannschaftId : null
            });
        }
    }
}
