using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Tests.Praesentation;
using Fussballturnierverwaltung.Web.Components.Seiten.Turniere;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#800 K2/K3/K4/K7: Zustände und Platzieren im Web-Reiter „Vorbelegung“. Die Logik prüfen die
/// ViewModel-Tests, das echte Ziehen Playwright.</summary>
public class VorbelegungReiterTests
{
    private const string HINWEIS = "[data-testid='Vorbelegung.Hinweis']";
    private const string PLAETZE = "[data-testid='Vorbelegung.Platz']";
    private const string VERFUEGBAR = "[data-testid='Vorbelegung.Verfuegbar'] [role='option']";
    private const string STATUS = "[data-testid='Vorbelegung.Status']";

    [Theory]
    [InlineData(false, false, "Dieses Turnier hat noch keine Runden. Im Tab 'Runden' anlegbar.")]
    [InlineData(true, false, "Keine Runde ist als 'Paarung fest vorgegeben' markiert. Im Tab 'Runden' aktivierbar (ab der zweiten Runde).")]
    [InlineData(true, true, "Runde links auswählen")]
    public async Task Zustaende_HabenJeEinenHinweis(bool mitRunde, bool festePaarung, string erwartet)
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (reiter, _) = await RendernAsync(kontext, mitRunde ? [Runde(festePaarung)] : []);

        reiter.Find(HINWEIS).TextContent.Should().Be(erwartet);
    }

    [Fact]
    public async Task GescheitertesLaden_ZeigtNurDieMeldung()
    {
        await using var kontext = KomponentenUmgebung.Erstellen(dienste =>
            dienste.AddScoped(_ => AusfallendeAbfrage.Als<IAuslosungRepository>()));

        var (reiter, _) = await RendernAsync(kontext, [Runde(true)]);

        reiter.Find("[data-testid='Vorbelegung.Fehlermeldung']").TextContent.Should().Be(Nutzermeldung.UNERWARTET);
        reiter.FindAll(HINWEIS).Should().BeEmpty();
        reiter.FindAll("[data-testid='Vorbelegung.Runden']").Should().BeEmpty();
    }

    [Fact]
    public async Task OhneTurnier_ZeigtDenHinweisDerWinUi()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var vm = kontext.Services.GetRequiredService<VorbelegungViewModel>();

        var reiter = kontext.Render<VorbelegungReiter>(p => p.Add(r => r.ViewModel, vm));

        reiter.Find(HINWEIS).TextContent.Should().Be("Bitte zuerst ein Turnier im Turnierkopf auswählen");
    }

    [Fact]
    public async Task Platzieren_PerWaehlenUndKlick_PerEingabetaste_UndEntfernen()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (reiter, _) = await RendernAsync(kontext, [Runde(true)]);
        await OeffnenAsync(reiter);
        var namen = reiter.FindAll(VERFUEGBAR).Select(e => e.TextContent.Trim()).ToList();
        namen.Should().HaveCount(4);

        await reiter.InvokeAsync(() => reiter.FindAll(VERFUEGBAR)[1].Click());
        await reiter.InvokeAsync(() => reiter.FindAll(PLAETZE)[0].Click());

        reiter.WaitForAssertion(() => Platznamen(reiter)[0].Should().Be(namen[1]));
        reiter.WaitForAssertion(() => reiter.FindAll(VERFUEGBAR).Should().HaveCount(3));
        reiter.Find(STATUS).TextContent.Should().Contain("1 / 4");

        await reiter.InvokeAsync(() => reiter.FindAll(VERFUEGBAR)[0].Click());
        await reiter.InvokeAsync(() => reiter.Find("[data-testid='Vorbelegung.Verfuegbar']").KeyDown(new KeyboardEventArgs { Key = "Enter" }));
        await reiter.InvokeAsync(() => reiter.Find("[data-testid='Vorbelegung.Verfuegbar']").KeyDown(new KeyboardEventArgs { Key = "Enter" }));

        reiter.WaitForAssertion(() => Platznamen(reiter).Should().Equal(namen[1], namen[0], namen[2], "…"));

        await reiter.InvokeAsync(() => reiter.FindAll("[data-testid='Vorbelegung.Entfernen']")[1].Click());

        reiter.WaitForAssertion(() => Platznamen(reiter)[1].Should().Be("…"));
        reiter.FindAll(VERFUEGBAR).Select(e => e.TextContent.Trim()).Should().Equal(namen[0], namen[3]);
    }

    [Fact]
    public async Task Ziehen_AufBesetztenPlatz_ErsetztDenTeilnehmer()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (reiter, _) = await RendernAsync(kontext, [Runde(true)]);
        await OeffnenAsync(reiter);
        var namen = reiter.FindAll(VERFUEGBAR).Select(e => e.TextContent.Trim()).ToList();

        await reiter.InvokeAsync(() => reiter.FindAll(VERFUEGBAR)[0].DragStart());
        await reiter.InvokeAsync(() => reiter.FindAll(PLAETZE)[0].Drop());
        reiter.WaitForAssertion(() => Platznamen(reiter)[0].Should().Be(namen[0]));
        await reiter.InvokeAsync(() => reiter.FindAll(VERFUEGBAR)[2].DragStart());
        await reiter.InvokeAsync(() => reiter.FindAll(PLAETZE)[0].Drop());

        reiter.WaitForAssertion(() => Platznamen(reiter)[0].Should().Be(namen[3]));
        reiter.FindAll(VERFUEGBAR).Select(e => e.TextContent.Trim()).Should().Equal(namen[0], namen[1], namen[2]);
    }

    private static List<string> Platznamen(IRenderedComponent<VorbelegungReiter> reiter) =>
        [.. reiter.FindAll(PLAETZE).Select(e => e.TextContent.Trim())];

    // Suchen und Auslösen gemeinsam über InvokeAsync: Die Seite zeichnet nach ihren asynchronen Aufrufen selbst neu, ein
    // vorher gefundenes Element trägt dann veraltete Handler (UnknownEventHandlerIdException, nur unter Last).
    private static async Task OeffnenAsync(IRenderedComponent<VorbelegungReiter> reiter)
    {
        await reiter.InvokeAsync(() => reiter.Find("[data-testid='Vorbelegung.Runden'] [role='option']").Click());
        reiter.WaitForAssertion(() => reiter.FindAll(PLAETZE).Should().HaveCount(4));
    }

    private static TurnierRunde Runde(bool festePaarung) => new()
    {
        Name = "Halbfinale", Reihenfolge = 1, Rundenart = Rundenart.KoRunde, EingangsMannschaftsanzahl = 4,
        AusgangsMannschaftsanzahl = 2, PaarungFestVorgegeben = festePaarung,
    };

    private static async Task<(IRenderedComponent<VorbelegungReiter> Reiter, VorbelegungViewModel Vm)> RendernAsync(
        BunitContext kontext, IReadOnlyList<TurnierRunde> runden)
    {
        var db = kontext.Services.GetRequiredService<TurnierverwaltungDbContext>();
        var turnier = new TurnierInstanz
        {
            Name = "Stadtpokal", Status = TurnierStatus.Vorlage, SaisonOderJahr = "2026", Runden = [.. runden],
        };
        db.Add(turnier);
        await db.SaveChangesAsync(Xunit.TestContext.Current.CancellationToken);
        var vm = kontext.Services.GetRequiredService<VorbelegungViewModel>();
        await vm.InstanzSetzenAsync(turnier);
        return (kontext.Render<VorbelegungReiter>(p => p.Add(r => r.ViewModel, vm)), vm);
    }
}
