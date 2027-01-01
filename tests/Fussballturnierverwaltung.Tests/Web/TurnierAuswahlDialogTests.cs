using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Web.Sitzung;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>„Turnier auswählen“ im Web (#801, K1): Suche, sofort wirkende Auswahl, nur Turniere.</summary>
public class TurnierAuswahlDialogTests
{
    private const string LISTE = "[data-testid='TurnierAuswahl.Liste']";

    [Fact]
    public async Task ZeigtNurTurniere_SuchtUndWaehltSofort_SchliessenBeendetDenDialog()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var anbieter = kontext.Render<MudDialogProvider>();
        var koordinator = await KoordinatorAsync(kontext);
        Task dialog = Task.CompletedTask;
        await anbieter.InvokeAsync(() => { dialog = kontext.Services.GetRequiredService<WebDialogService>().TurnierAuswahlAnzeigenAsync(koordinator); });
        anbieter.WaitForAssertion(() => Eintraege(anbieter).Should().Equal("Alpenpokal", "Bergpokal"), TimeSpan.FromSeconds(10));

        await anbieter.InvokeAsync(() => anbieter.Find("[data-testid='TurnierAuswahl.Suche']").Input("berg"));
        anbieter.WaitForAssertion(() => Eintraege(anbieter).Should().Equal("Bergpokal"));
        await anbieter.InvokeAsync(() => anbieter.Find($"{LISTE} [role='treeitem'][aria-level='2']").Click());

        koordinator.AusgewaehlteInstanz!.Name.Should().Be("Bergpokal", "die Auswahl wirkt sofort");
        dialog.IsCompleted.Should().BeFalse();

        await anbieter.InvokeAsync(() => anbieter.Find("[data-testid='TurnierAuswahl.Schliessen']").Click());

        await dialog.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Doppelklick_WaehltUndSchliesst()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var anbieter = kontext.Render<MudDialogProvider>();
        var koordinator = await KoordinatorAsync(kontext);
        Task dialog = Task.CompletedTask;
        await anbieter.InvokeAsync(() => { dialog = kontext.Services.GetRequiredService<WebDialogService>().TurnierAuswahlAnzeigenAsync(koordinator); });
        anbieter.WaitForAssertion(() => anbieter.FindAll($"{LISTE} [role='treeitem'][aria-level='2']").Should().HaveCount(2), TimeSpan.FromSeconds(10));

        await anbieter.InvokeAsync(() => anbieter.FindAll($"{LISTE} [role='treeitem'][aria-level='2']")[0].Click());
        await anbieter.InvokeAsync(() => anbieter.FindAll($"{LISTE} [role='treeitem'][aria-level='2']")[0].DoubleClick());

        await dialog.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);
        koordinator.AusgewaehlteInstanz!.Name.Should().Be("Alpenpokal");
    }

    /// <summary>#551 K9: Doppelklick auf einen Gruppenkopf schließt den Dialog nicht.</summary>
    [Fact]
    public async Task DoppelklickAufGruppenkopf_LaesstDenDialogOffen()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var anbieter = kontext.Render<MudDialogProvider>();
        var koordinator = await KoordinatorAsync(kontext);
        Task dialog = Task.CompletedTask;
        await anbieter.InvokeAsync(() => { dialog = kontext.Services.GetRequiredService<WebDialogService>().TurnierAuswahlAnzeigenAsync(koordinator); });
        anbieter.WaitForAssertion(() => Eintraege(anbieter).Should().HaveCount(2), TimeSpan.FromSeconds(10));

        await anbieter.InvokeAsync(() => anbieter.Find($"{LISTE} [data-testid='TurnierAuswahl.Gruppe']").ParentElement!.ParentElement!.DoubleClick());

        dialog.IsCompleted.Should().BeFalse();
    }

    private static IReadOnlyList<string> Eintraege(IRenderedComponent<MudDialogProvider> anbieter) =>
        [.. anbieter.FindAll($"{LISTE} [data-testid='TurnierAuswahl.Name']").Select(e => e.TextContent)];

    private static async Task<TurnierTabKoordinator> KoordinatorAsync(BunitContext kontext)
    {
        var daten = kontext.Services.GetRequiredService<TurnierverwaltungDbContext>();
        daten.TurnierInstanzen.AddRange(
            new TurnierInstanz { Name = "Bergpokal", SaisonOderJahr = "2027", Status = TurnierStatus.Geplant },
            new TurnierInstanz { Name = "Alpenpokal", SaisonOderJahr = "2027", Status = TurnierStatus.Geplant },
            new TurnierInstanz { Name = "Vorlagenpokal", SaisonOderJahr = "2027", Status = TurnierStatus.Vorlage });
        await daten.SaveChangesAsync();
        var koordinator = new TurnierTabKoordinator(kontext.Services.GetRequiredService<TurnierInstanzService>(), [new LeereSeite()]);
        await koordinator.AktivierenAsync();
        return koordinator;
    }
}
