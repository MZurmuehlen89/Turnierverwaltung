using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Tests.Zugaenge;
using Fussballturnierverwaltung.Web.Components.Seiten;
using Fussballturnierverwaltung.Web.Components.Shell;
using Fussballturnierverwaltung.Web.Sitzung;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>Seite „Import / Export“ im Browser (#807, K9, K10): Sperren, Turnierauswahl und Menüeintrag.</summary>
public sealed class ImportExportSeiteTests
{
    private static readonly string[] _knoepfe =
    [
        "ImportExport.MannschaftenImportieren", "ImportExport.MannschaftenExportieren",
        "ImportExport.SpielplanExportieren", "ImportExport.TurnierJsonExportieren",
    ];

    private static async Task<(IRenderedComponent<ImportExportSeite> Seite, ImportExportViewModel Vm)> Rendern(
        BunitContext kontext, params TurnierInstanz[] turniere)
    {
        var db = kontext.Services.GetRequiredService<TurnierverwaltungDbContext>();
        db.AddRange(turniere);
        await db.SaveChangesAsync(Xunit.TestContext.Current.CancellationToken);
        var vm = kontext.Services.GetRequiredService<ImportExportViewModel>();
        await vm.AktivierenAsync();
        var seite = kontext.Render<CascadingValue<Befehlsausfuehrung>>(p => p
            .Add(c => c.Value, new Befehlsausfuehrung(NullLogger.Instance))
            .AddChildContent<ImportExportSeite>(k => k.Add(s => s.ViewModel, vm)))
            .FindComponent<ImportExportSeite>();
        return (seite, vm);
    }

    private static string[] Gesperrte(IRenderedComponent<ImportExportSeite> seite) =>
        [.. _knoepfe.Where(k => seite.Find($"[data-testid='{k}']").GetAttribute("aria-disabled") == "true")];

    [Fact]
    public async Task OhneTurnier_HinweisUndTurnierExporteGesperrt_VorlagenFehlenInDerAuswahl()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();

        var (seite, _) = await Rendern(kontext, new TurnierInstanz { Name = "Vorlage", Status = TurnierStatus.Vorlage });

        seite.Find("h1").TextContent.Should().Be("Import / Export", "die Befehlsleiste zeigt für diese Seite keinen Titel");
        seite.Markup.Should().Contain("Noch keine Turniere vorhanden.");
        seite.FindAll("[data-testid='ImportExport.Turnier'] option").Select(o => o.TextContent)
            .Should().Equal("Kein Turnier gewählt");
        Gesperrte(seite).Should().Equal("ImportExport.SpielplanExportieren", "ImportExport.TurnierJsonExportieren");
    }

    [Fact]
    public async Task MitTurnier_AuswahlGibtDieTurnierExporteFrei_WaehrendEinesVorgangsSindAlleGesperrt()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await Rendern(kontext, new TurnierInstanz { Name = "Cup", Status = TurnierStatus.Laufend });
        Gesperrte(seite).Should().Equal("ImportExport.SpielplanExportieren", "ImportExport.TurnierJsonExportieren");

        await seite.AusloesenAsync("[data-testid='ImportExport.Turnier']", e => e.Change("0"));

        seite.WaitForAssertion(() => Gesperrte(seite).Should().BeEmpty());
        await seite.InvokeAsync(() => vm.IstLadend = true);
        seite.WaitForAssertion(() => Gesperrte(seite).Should().Equal(_knoepfe));
    }

    /// <summary>#659 K7: Die Turnierleitung exportiert nur ihr Turnier, Mannschaften gehören zu den Stammdaten.</summary>
    [Fact]
    public async Task Turnierleitung_ExportiertNurIhrTurnier_OhneDenMannschaftsTeil()
    {
        await using var kontext = KomponentenUmgebung.Erstellen(d =>
            d.AddBenutzer(ZugangsUmgebung.Mitglied(Benutzergruppe.Turnierleitung, 1)));

        var (seite, _) = await Rendern(kontext,
            new TurnierInstanz { Id = 1, Name = "Eigenes", Status = TurnierStatus.Laufend },
            new TurnierInstanz { Id = 2, Name = "Fremdes", Status = TurnierStatus.Laufend });

        _knoepfe.Where(k => seite.FindAll($"[data-testid='{k}']").Count > 0).Should().Equal(_knoepfe[2..]);
        seite.FindAll("[data-testid='ImportExport.Turnier'] option").Select(o => o.TextContent)
            .Should().NotContain("Fremdes").And.HaveCount(2);
    }

    [Fact]
    public async Task Menue_BietetImportExportWieWinUiAn_UndDieSeiteIstZugeordnet()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var navigation = kontext.Services.GetRequiredService<Fussballturnierverwaltung.Praesentation.Navigation.INavigationService>();

        var gruppe = new WebNavigationsMenue().Erstellen(navigation).Single(g => g.Titel == "Import / Export");

        gruppe.Eintraege.Should().ContainSingle().Which.AutomationId.Should().EndWith("ImportExport");
        SeitenZuordnung.Komponente(typeof(ImportExportViewModel)).Should().Be(typeof(ImportExportSeite));
    }
}
