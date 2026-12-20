using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Web.Components.Formular;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#798 K3: die Suchbox (ARIA-Combobox) über einem <see cref="MannschaftsfilterViewModel"/> – Tippen filtert,
/// Pfeiltasten, Enter, Escape, Klick und Fokusverlust. Was „bestätigt“ bedeutet, prüft <c>MannschaftsfilterViewModelTests</c>.</summary>
public class SuchAuswahlTests
{
    private const string FELD = "[data-testid='Test.Suche']";

    [Fact]
    public void OhneFokus_IstDieListeZu()
    {
        using var kontext = new BunitContext();
        var (box, _, _) = Rendern(kontext);

        box.Find(FELD).GetAttribute("aria-expanded").Should().Be("false");
        box.FindAll("[role='listbox']").Should().BeEmpty();
        box.Find(FELD).GetAttribute("role").Should().Be("combobox");
    }

    [Fact]
    public async Task Fokus_ZeigtAlleVorschlaege()
    {
        using var kontext = new BunitContext();
        var (box, _, _) = Rendern(kontext);

        await box.AusloesenAsync(FELD, e => e.Focus());

        box.Find(FELD).GetAttribute("aria-expanded").Should().Be("true");
        Namen(box).Should().Equal("Augsburg", "Bayern", "Celtic");
    }

    [Fact]
    public async Task Tippen_FiltertDieVorschlaege()
    {
        using var kontext = new BunitContext();
        var (box, vm, _) = Rendern(kontext);

        await box.AusloesenAsync(FELD, e => e.Input("bay"));

        Namen(box).Should().Equal("Bayern");
        vm.SuchText.Should().Be("bay");
    }

    [Fact]
    public async Task OhneTreffer_StehtKeinTrefferDa()
    {
        using var kontext = new BunitContext();
        var (box, _, _) = Rendern(kontext);

        await box.AusloesenAsync(FELD, e => e.Input("zzz"));

        box.Find("[data-testid='Test.Suche.KeinTreffer']").TextContent.Should().Be("Kein Treffer");
        box.FindAll("[role='option']").Should().BeEmpty();
    }

    [Fact]
    public async Task Pfeiltasten_WaehlenEinenVorschlag_UndEnterBestaetigtIhn()
    {
        using var kontext = new BunitContext();
        var (box, _, gewaehlt) = Rendern(kontext);
        await box.AusloesenAsync(FELD, e => e.Focus());

        await box.AusloesenAsync(FELD, e => e.KeyDown("ArrowDown"));
        await box.AusloesenAsync(FELD, e => e.KeyDown("ArrowDown"));

        var aktiv = box.Find("[role='option'][aria-selected='true']");
        aktiv.TextContent.Trim().Should().Be("Bayern");
        box.Find(FELD).GetAttribute("aria-activedescendant").Should().Be(aktiv.Id);

        await box.AusloesenAsync(FELD, e => e.KeyDown("Enter"));

        gewaehlt.Should().Equal("Bayern");
        box.Find(FELD).GetAttribute("aria-expanded").Should().Be("false");
    }

    [Fact]
    public async Task PfeilHoch_BleibtAmErstenVorschlag()
    {
        using var kontext = new BunitContext();
        var (box, _, _) = Rendern(kontext);
        await box.AusloesenAsync(FELD, e => e.Focus());
        await box.AusloesenAsync(FELD, e => e.KeyDown("ArrowDown"));

        await box.AusloesenAsync(FELD, e => e.KeyDown("ArrowUp"));

        box.Find("[role='option'][aria-selected='true']").TextContent.Trim().Should().Be("Augsburg");
    }

    [Fact]
    public async Task EnterOhneGewaehltenVorschlag_NimmtDenErstenTreffer()
    {
        using var kontext = new BunitContext();
        var (box, _, gewaehlt) = Rendern(kontext);
        await box.AusloesenAsync(FELD, e => e.Input("cel"));

        await box.AusloesenAsync(FELD, e => e.KeyDown("Enter"));

        gewaehlt.Should().Equal("Celtic");
    }

    [Fact]
    public async Task Escape_SchliesstDieListe()
    {
        using var kontext = new BunitContext();
        var (box, _, gewaehlt) = Rendern(kontext);
        await box.AusloesenAsync(FELD, e => e.Focus());

        await box.AusloesenAsync(FELD, e => e.KeyDown("Escape"));

        box.FindAll("[role='listbox']").Should().BeEmpty();
        gewaehlt.Should().BeEmpty();
    }

    [Fact]
    public async Task Klick_AufEinenVorschlag_Waehlt()
    {
        using var kontext = new BunitContext();
        var (box, _, gewaehlt) = Rendern(kontext);
        await box.AusloesenAsync(FELD, e => e.Focus());

        await box.AusloesenAsync(() => box.FindAll("[role='option']").First(o => o.TextContent.Contains("Celtic")), e => e.Click());

        gewaehlt.Should().Equal("Celtic");
    }

    [Fact]
    public async Task Fokusverlust_SchliesstDieListe_UndVerwirftDieEingabe()
    {
        using var kontext = new BunitContext();
        var (box, vm, gewaehlt) = Rendern(kontext);
        await box.AusloesenAsync(FELD, e => e.Input("bay"));

        await box.AusloesenAsync(FELD, e => e.Blur());

        box.FindAll("[role='listbox']").Should().BeEmpty();
        vm.SuchText.Should().BeEmpty("ohne Wahl zeigt die Box wieder den Ausgangstext");
        gewaehlt.Should().BeEmpty();
    }

    [Fact]
    public async Task LangeListen_ZeigenNurDieErstenVorschlaege()
    {
        using var kontext = new BunitContext();
        var viele = Enumerable.Range(1, 250).Select(i => new Mannschaft { Id = i, Name = $"Klub {i:000}", Kurzname = $"K{i}" }).ToList();
        var (box, _, _) = Rendern(kontext, viele);

        await box.AusloesenAsync(FELD, e => e.Focus());

        box.FindAll("[role='option']").Should().HaveCount(100);
        box.Find(".suchauswahl-mehr").TextContent.Should().Contain("150 weitere");
    }

    [Fact]
    public async Task Vorschlag_MitWappen_ZeigtDasBild()
    {
        using var kontext = new BunitContext();
        var (box, _, _) = Rendern(kontext,
            [new Mannschaft { Id = 1, Name = "Augsburg", Kurzname = "FCA", Wappen = [1, 2, 3] }]);

        await box.AusloesenAsync(FELD, e => e.Focus());

        box.Find("[role='option'] img.bild").GetAttribute("src").Should().StartWith("/bild/");
    }

    [Fact]
    public async Task KlickNachDerWahl_ZeigtWiederAlleVorschlaege()
    {
        using var kontext = new BunitContext();
        var (box, vm, _) = Rendern(kontext);
        vm.WahlAngefordert = option =>
        {
            vm.Anzeigen(option);
            return Task.CompletedTask;
        };
        await box.AusloesenAsync(FELD, e => e.Input("bay"));
        await box.AusloesenAsync("[role='option']", e => e.Click());

        await box.AusloesenAsync(FELD, e => e.Click());

        Namen(box).Should().Equal("Augsburg", "Bayern", "Celtic");
    }

    [Fact]
    public async Task Enter_MitUnveraenderterWahl_AendertNichts()
    {
        using var kontext = new BunitContext();
        var (box, vm, gewaehlt) = Rendern(kontext);
        vm.Anzeigen(new MannschaftsOption(2, "Bayern", null));
        await box.AusloesenAsync(FELD, e => e.Focus());

        await box.AusloesenAsync(FELD, e => e.KeyDown("Enter"));

        gewaehlt.Should().BeEmpty();
        vm.SuchText.Should().Be("Bayern");
    }

    // ── Hilfen ─────────────────────────────────────────────

    private static IReadOnlyList<string> Namen(IRenderedComponent<SuchAuswahl> box) =>
        [.. box.FindAll("[role='option']").Select(o => o.TextContent.Trim())];

    private static (IRenderedComponent<SuchAuswahl> Box, MannschaftsfilterViewModel ViewModel, List<string> Gewaehlt) Rendern(
        BunitContext kontext, IReadOnlyList<Mannschaft>? mannschaften = null)
    {
        kontext.JSInterop.Mode = JSRuntimeMode.Loose;
        kontext.Services.AddSingleton(new Fussballturnierverwaltung.Web.Bilder.BildAblage());
        var gewaehlt = new List<string>();
        var vm = new MannschaftsfilterViewModel(mitAlleOption: false);
        vm.WahlAngefordert = option =>
        {
            if (option is not null) gewaehlt.Add(option.Name);
            return Task.CompletedTask;
        };
        vm.TeilnehmerSetzen(mannschaften ??
        [
            new Mannschaft { Id = 1, Name = "Augsburg", Kurzname = "FCA" },
            new Mannschaft { Id = 2, Name = "Bayern", Kurzname = "FCB" },
            new Mannschaft { Id = 3, Name = "Celtic", Kurzname = "CEL" },
        ]);
        var box = kontext.Render<SuchAuswahl>(p => p
            .Add(s => s.ViewModel, vm).Add(s => s.Bezeichnung, "Hinzufügen").Add(s => s.Kennung, "Test.Suche"));
        return (box, vm, gewaehlt);
    }
}
