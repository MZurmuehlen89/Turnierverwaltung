using Bunit;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Tests.Praesentation;
using Fussballturnierverwaltung.Web.Components.Seiten.Turnierdurchfuehrung;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>Die Web-Seite „Turnierdurchführung“ im Reiter „Spielplan“ (#803) über dem Turnier aus zwei Vierergruppen
/// und Halbfinale (<see cref="ViewModelTestdaten"/>). Die Daten entstehen in einem eigenen Scope, damit das ViewModel
/// sie laden muss.</summary>
internal static class SpielplanWebAufbau
{
    public const string REITER = "[data-testid='Turnierdurchfuehrung.Reiter.Spielplan']";
    public const string RUNDEN = "[data-testid='Spielplan.Runden'] [role='option']";
    public const string ZEILEN = "[data-testid='Spielplan.Spiele'] [role='row']";
    public const string HINWEIS = "[data-testid='Spielplan.Hinweis']";

    /// <param name="vorbelegt">Die Vorbelegung des Halbfinales ist abgeschlossen: Dort stehen Platzhalter-Spiele.</param>
    /// <param name="anpassen">Ändert die angelegten Daten vor dem Öffnen.</param>
    public static async Task<(IRenderedComponent<TurnierdurchfuehrungSeite> Seite, SpielplanViewModel Vm)> SeiteAsync(
        BunitContext kontext, bool vorbelegt = false, Action<TurnierverwaltungDbContext>? anpassen = null)
    {
        await AnlegenAsync(kontext, vorbelegt, anpassen);

        var vm = kontext.Services.GetRequiredService<TurnierdurchfuehrungViewModel>();
        await vm.AktivierenAsync();
        if (vm.TabKoordinator.AusgewaehlteInstanz is null)
            vm.TabKoordinator.AusgewaehlteInstanz = vm.TabKoordinator.InstanzenGefiltert.First();
        var seite = kontext.Render<TurnierdurchfuehrungSeite>(p => p.Add(s => s.ViewModel, vm));
        await seite.AusloesenAsync(REITER, e => e.Click());

        var spielplan = vm.SpielplanUndBaumTab.SpielplanVm;
        seite.WaitForAssertion(() => Assert.Equal(2, seite.FindAll(RUNDEN).Count), TimeSpan.FromSeconds(10));
        return (seite, spielplan);
    }

    private static async Task AnlegenAsync(BunitContext kontext, bool vorbelegt, Action<TurnierverwaltungDbContext>? anpassen)
    {
        using var scope = kontext.Services.CreateScope();
        var daten = scope.ServiceProvider.GetRequiredService<TurnierverwaltungDbContext>();
        ViewModelTestdaten.VorbelegbaresTurnierAnlegen(daten);
        await daten.SaveChangesAsync(Xunit.TestContext.Current.CancellationToken);

        var instanz = daten.TurnierInstanzen.Single();
        var service = scope.ServiceProvider.GetRequiredService<AuslosungService>();
        await ViewModelTestdaten.GruppenAuslosenAsync(daten, service, instanz);
        if (vorbelegt) await ViewModelTestdaten.VorbelegungAbschliessenAsync(daten, service, instanz);
        if (anpassen is null) return;

        anpassen(daten);
        await daten.SaveChangesAsync(Xunit.TestContext.Current.CancellationToken);
    }

    public static async Task RundeWaehlenAsync(IRenderedComponent<TurnierdurchfuehrungSeite> seite, string runde)
    {
        await seite.AusloesenAsync(() => seite.FindAll(RUNDEN).Single(o => o.TextContent.Trim() == runde), e => e.Click());
        seite.WaitForAssertion(
            () => Assert.Contains($"SPIELE · {runde}", seite.Find("[data-testid='Spielplan.Kopfzeile']").TextContent),
            TimeSpan.FromSeconds(10));
    }
}
