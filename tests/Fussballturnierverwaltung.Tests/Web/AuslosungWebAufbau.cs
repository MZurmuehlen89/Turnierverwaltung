using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Tests.Praesentation;
using Fussballturnierverwaltung.Web.Components.Seiten.Turnierdurchfuehrung;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>Die Web-Seite „Turnierdurchführung“ über einem Turnier mit Gruppenphase, für die Komponententests zur
/// Auslosung (#801). Die Daten entstehen in einem eigenen Scope, damit das ViewModel sie laden muss.</summary>
internal static class AuslosungWebAufbau
{
    public const string PLATZHALTER = ".platzhalter-zeile";
    public const string EINTRAEGE = "[data-testid='Auslosung.Liste'] [role='option']";
    public const string KOPFZEILE = "[data-testid='Auslosung.Kopfzeile']";

    /// <param name="art">Legt eine Auslosung mit zwei Töpfen an; <c>null</c> = keine.</param>
    /// <param name="anpassen">Ändert die angelegte Auslosung (Id) vor dem Öffnen, z. B. Status oder Ergebnisse.</param>
    public static async Task<(IRenderedComponent<TurnierdurchfuehrungSeite> Seite, TurnierdurchfuehrungViewModel Vm)> SeiteAsync(
        BunitContext kontext, Auslosungsart? art, bool quote = false,
        Action<TurnierverwaltungDbContext, int>? anpassen = null)
    {
        using (var scope = kontext.Services.CreateScope())
        {
            var daten = scope.ServiceProvider.GetRequiredService<TurnierverwaltungDbContext>();
            AuslosungTestaufbau.Befuellen(daten, quote);
            await daten.SaveChangesAsync(Xunit.TestContext.Current.CancellationToken);
            if (art is { } auslosungsart)
            {
                var (_, auslosung) = await AuslosungTestaufbau.AuslosungAnlegenAsync(
                    daten, scope.ServiceProvider.GetRequiredService<AuslosungService>(), auslosungsart);
                if (anpassen is not null)
                {
                    anpassen(daten, auslosung.Id);
                    await daten.SaveChangesAsync(Xunit.TestContext.Current.CancellationToken);
                }
            }
        }

        var vm = kontext.Services.GetRequiredService<TurnierdurchfuehrungViewModel>();
        await vm.AktivierenAsync();
        if (vm.TabKoordinator.AusgewaehlteInstanz is null)
            vm.TabKoordinator.AusgewaehlteInstanz = vm.TabKoordinator.InstanzenGefiltert.First();
        var seite = kontext.Render<TurnierdurchfuehrungSeite>(p => p.Add(s => s.ViewModel, vm));
        seite.WaitForAssertion(() => vm.AuslosungTab.KeinTurnierGewaehlt.Should().BeFalse(), TimeSpan.FromSeconds(10));
        seite.WaitForAssertion(() => seite.FindAll(PLATZHALTER).Should().BeEmpty(), TimeSpan.FromSeconds(10));
        return (seite, vm);
    }

    public static async Task OeffnenAsync(IRenderedComponent<TurnierdurchfuehrungSeite> seite)
    {
        await seite.InvokeAsync(() => seite.Find(EINTRAEGE).Click());
        seite.WaitForAssertion(() => seite.FindAll(KOPFZEILE).Should().ContainSingle(), TimeSpan.FromSeconds(10));
    }
}
