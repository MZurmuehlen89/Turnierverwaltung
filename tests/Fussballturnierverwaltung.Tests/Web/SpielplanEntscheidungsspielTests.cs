using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Tests.Spielplan;
using Fussballturnierverwaltung.Web.Components.Seiten.Turnierdurchfuehrung;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#484 K12/K13 im Web: Das anstehende Entscheidungsspiel steht mit Überschrift in der Spielliste, die Tabelle
/// markiert die offenen Plätze und nennt die Begegnung. Die Fälle selbst prüft
/// <c>EntscheidungsspielAnzeigeTests</c>.</summary>
public class SpielplanEntscheidungsspielTests
{
    private const string ZEILE = "[data-testid='Tabelle.Zeile']";
    private const string SATZ = "[data-testid='Tabelle.Entscheidung']";

    [Fact]
    public async Task OffenesEntscheidungsspiel_StehtInListeUndTabelle()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        await LigaAnlegenAsync(kontext);
        var vm = kontext.Services.GetRequiredService<TurnierdurchfuehrungViewModel>();
        await vm.AktivierenAsync();
        vm.TabKoordinator.AusgewaehlteInstanz ??= vm.TabKoordinator.InstanzenGefiltert.First();
        var seite = kontext.Render<TurnierdurchfuehrungSeite>(p => p.Add(s => s.ViewModel, vm));
        await seite.AusloesenAsync(SpielplanWebAufbau.REITER, e => e.Click());

        await seite.AusloesenAsync(() => seite.FindAll(SpielplanWebAufbau.RUNDEN)[0], e => e.Click());

        seite.WaitForAssertion(() =>
        {
            seite.Find(".trennband").TextContent.Should().Be("Entscheidungsspiel um Platz 1 · neutraler Platz");
            seite.FindAll("[data-testid='Spiel.Kennung']").Select(k => k.TextContent).Should().Equal("Entsch.");
            seite.Find(SATZ).TextContent.Should().StartWith("Platz 1 und 2 sind offen: ");
            seite.FindAll(ZEILE).Select(z => z.ClassList.Contains("pt-platz-offen"))
                .Should().Equal(true, true, false, false);
            seite.FindAll(ZEILE)[0].TextContent.Should().Contain("1?").And.Contain("1, Platz offen");
        }, TimeSpan.FromSeconds(10));
    }

    private static async Task LigaAnlegenAsync(BunitContext kontext)
    {
        using var scope = kontext.Services.CreateScope();
        var daten = scope.ServiceProvider.GetRequiredService<TurnierverwaltungDbContext>();
        EntscheidungsspielLiga.Anlegen(daten, EntscheidungsspielFormat.Einzelspiel);
        await daten.SaveChangesAsync(Xunit.TestContext.Current.CancellationToken);
        await scope.ServiceProvider.GetRequiredService<EntscheidungsspielAutomatik>()
            .AbgleichenAsync(EntscheidungsspielLiga.INSTANZ, Xunit.TestContext.Current.CancellationToken);
    }
}
