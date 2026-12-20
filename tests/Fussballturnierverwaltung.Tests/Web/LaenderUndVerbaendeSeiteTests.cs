using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Web.Components.Seiten;
using Fussballturnierverwaltung.Web.Components.Shell;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#797 K1: Länder &amp; Verbände im Browser – Zustände (lädt, leer, Filter ohne Treffer, kein Formular, Fehler),
/// Reiter → Befehle, Kennungen wie die AutomationIds der WinUI. Optik prüft der Nutzer (K8).</summary>
public class LaenderUndVerbaendeSeiteTests
{
    private static readonly byte[] _png = [0x89, 0x50, 0x4E, 0x47, 1, 2, 3];

    // ── Zustände ───────────────────────────────────────────

    [Fact]
    public async Task Laedt_ZeigtPlatzhalterzeilenStattListe()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var vm = kontext.Services.GetRequiredService<LaenderUndVerbaendeViewModel>();
        vm.IstLadend = true;

        var seite = kontext.Render<LaenderUndVerbaendeSeite>(p => p.Add(s => s.ViewModel, vm));

        seite.FindAll(".platzhalter-zeile").Should().NotBeEmpty();
        seite.FindAll("[data-testid='Laender.Liste']").Should().BeEmpty();
    }

    [Fact]
    public async Task Leer_ZeigtDenHinweisUndKeinFormular()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();

        var (seite, _) = await RendernAsync(kontext);

        seite.Find(".hinweis").TextContent.Should().Contain("Noch keine Länder");
        seite.Find("[data-testid='Laender.Formular'] .hinweis").TextContent.Should().Be("Land auswählen oder „Neu“ in der Befehlsleiste klicken.");
        seite.Find("[data-testid='Laender.Anzahl']").TextContent.Should().NotBeEmpty();
    }

    [Fact]
    public async Task FilterOhneTreffer_ZeigtDenLeertextDerListe_ZuruecksetzenStelltAlleWiederHer()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext, mitLand: true);

        await seite.AusloesenAsync("[data-testid='Laender.Suche']", e => e.Input("Zzz"));

        seite.WaitForAssertion(() => seite.Find("[data-testid='Laender.Liste'] .auswahlliste-leer").TextContent
            .Should().Be("Kein Land passt zu Suche und Filtern."));

        await seite.AusloesenAsync("[data-testid='Laender.FilterZuruecksetzen']", e => e.Click());

        seite.WaitForAssertion(() => seite.FindAll("[data-testid='Laender.ListeName']").Should().ContainSingle());
        vm.LandEditor.Suchbegriff.Should().BeEmpty();
    }

    [Fact]
    public async Task Liste_ZeigtNameKurznameFifaCodeVerbandUndFlaggeUeberDenBildWeg()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await RendernAsync(kontext, mitLand: true);

        seite.Find("[data-testid='Laender.ListeName']").TextContent.Should().Be("Deutschland");
        seite.Find("[data-testid='Laender.ListeFifaCode']").TextContent.Should().Be("GER");
        seite.Find("[data-testid='Laender.ListeVerband']").TextContent.Should().Be("UEFA");
        seite.Find("[data-testid='Laender.Liste'] img").GetAttribute("src").Should().StartWith("/bild/");
        seite.Markup.Should().NotContain("data:image", "Bilder laufen über /bild/{schlüssel} (K4)");
    }

    // ── Formular und Feldfehler ────────────────────────────

    [Fact]
    public async Task Auswahl_FuelltDasFormular_FifaCodeWirdGrossUndHoechstensDreiZeichen()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext, mitLand: true);

        await seite.AusloesenAsync("[data-testid='Laender.Liste'] [role='option']", e => e.Click());

        seite.WaitForAssertion(() => seite.Find("[data-testid='Laender.Name']").GetAttribute("value").Should().Be("Deutschland"));
        var code = seite.Find("[data-testid='Laender.FifaCode']");
        code.GetAttribute("maxlength").Should().Be("3");
        await seite.AusloesenAsync("[data-testid='Laender.FifaCode']", e => e.Input("fra"));
        vm.LandEditor.FifaCode.Should().Be("FRA");
    }

    [Fact]
    public async Task LeererName_MarkiertDasFeld_UndSperrtSpeichern()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext, mitLand: true);
        await seite.AusloesenAsync("[data-testid='Laender.Liste'] [role='option']", e => e.Click());

        await seite.AusloesenAsync("[data-testid='Laender.Name']", e => e.Input(""));

        seite.WaitForAssertion(() =>
        {
            var name = seite.Find("[data-testid='Laender.Name']");
            name.GetAttribute("aria-invalid").Should().Be("true");
            seite.Find("#" + name.GetAttribute("aria-describedby")).TextContent.Should().NotBeEmpty();
        });
        seite.Find("[data-testid='Laender.Kurzname']").HasAttribute("aria-invalid").Should().BeFalse();
        vm.LandEditor.SpeichernCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task FlaggeEntfernen_IstOhneBildGesperrt_MitBildFreigegeben()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext, mitLand: true, flagge: false);
        await seite.AusloesenAsync("[data-testid='Laender.Liste'] [role='option']", e => e.Click());

        seite.WaitForAssertion(() => seite.Find("[data-testid='Laender.FlaggeEntfernen']").HasAttribute("disabled").Should().BeTrue());

        await seite.InvokeAsync(() => vm.LandEditor.FlaggeDaten = _png);

        seite.WaitForAssertion(() =>
        {
            seite.Find("[data-testid='Laender.FlaggeEntfernen']").HasAttribute("disabled").Should().BeFalse();
            seite.Find("[data-testid='Laender.Formular'] img").GetAttribute("src").Should().StartWith("/bild/");
        });
    }

    // ── Reiter und Befehle ─────────────────────────────────

    [Fact]
    public async Task Reiterwechsel_SchaltetDieBefehleUm_UndVerwirftDieMeldungDesAnderen()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext, mitLand: true);
        vm.LandEditor.Fehlermeldung = "Ein Fehler im Länder-Reiter.";
        vm.NeuBefehl.Should().BeSameAs(vm.LandEditor.NeuCommand);

        await seite.AusloesenAsync("[data-testid='LaenderUndVerbaende.Reiter.Verbaende']", e => e.Click());

        seite.WaitForAssertion(() => seite.FindAll("[data-testid='Verbaende.Liste']").Should().ContainSingle());
        vm.AktiverTabIndex.Should().Be(1);
        vm.NeuBefehl.Should().BeSameAs(vm.VerbandEditor.NeuCommand);
        vm.LandEditor.Fehlermeldung.Should().BeNull("die Meldung gehört zum Reiter, in dem sie entstand (#559)");
        seite.Find("[role='tabpanel']").GetAttribute("aria-labelledby")
            .Should().Be(seite.Find("[data-testid='LaenderUndVerbaende.Reiter.Verbaende']").Id);
    }

    [Fact]
    public async Task Reiterwechsel_MitPfeiltaste_WechseltAuchDenInhalt()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await RendernAsync(kontext, mitLand: true);

        await seite.AusloesenAsync("[data-testid='LaenderUndVerbaende.Reiter.Laender']", e => e.KeyDown(new KeyboardEventArgs { Key = "ArrowRight" }));

        seite.WaitForAssertion(() => seite.FindAll("[data-testid='Verbaende.Liste']").Should().ContainSingle());
    }

    [Fact]
    public async Task Verband_MitLaendern_LoeschenMeldetDenGrundAmFormular()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext, mitLand: true);
        await seite.AusloesenAsync("[data-testid='LaenderUndVerbaende.Reiter.Verbaende']", e => e.Click());
        await seite.AusloesenAsync("[data-testid='Verbaende.Liste'] [role='option']", e => e.Click());
        seite.WaitForElement("[data-testid='Verbaende.Name']");

        await seite.InvokeAsync(() => vm.VerbandEditor.LoeschenCommand.ExecuteAsync(null));

        seite.WaitForAssertion(() =>
        {
            var meldung = seite.Find("[data-testid='Verbaende.Fehlermeldung']");
            meldung.GetAttribute("role").Should().Be("alert");
            meldung.TextContent.Should().Contain("kann nicht gelöscht werden").And.Contain("1 Land");
        });
        seite.Find("[data-testid='Verbaende.Name']").GetAttribute("value").Should().Be("UEFA", "das Formular bleibt offen");
    }

    // ── Beobachtung (Nachsehen aus dem Plan) ───────────────

    [Fact]
    public async Task AenderungImLandEditor_ZeichnetDieSeiteNeu()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext, mitLand: true);
        seite.FindAll("[data-testid='Laender.ListeName']").Should().ContainSingle();

        await seite.InvokeAsync(() => vm.LandEditor.Suchbegriff = "Zzz");

        seite.WaitForAssertion(() => seite.FindAll("[data-testid='Laender.ListeName']").Should().BeEmpty());
    }

    // ── Menü ───────────────────────────────────────────────

    [Fact]
    public async Task Menue_OeffnetDieSeiteImRahmen()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var main = kontext.Services.GetRequiredService<MainViewModel>();
        var rahmen = kontext.Render<Rahmen>(p => p.Add(r => r.ViewModel, main));

        await rahmen.AusloesenAsync("[data-testid='Navigation.LaenderUndVerbaende']", e => e.Click());

        rahmen.WaitForAssertion(() => rahmen.FindComponents<LaenderUndVerbaendeSeite>().Should().ContainSingle());
    }

    private static async Task<(IRenderedComponent<LaenderUndVerbaendeSeite> Seite, LaenderUndVerbaendeViewModel ViewModel)> RendernAsync(
        BunitContext kontext, bool mitLand = false, bool flagge = true)
    {
        var ctx = kontext.Services.GetRequiredService<TurnierverwaltungDbContext>();
        var verband = new Verband { Name = "UEFA", Kurzname = "UEFA" };
        ctx.Verbaende.Add(verband);
        if (mitLand)
            ctx.Laender.Add(new Land
            {
                Name = "Deutschland", Kurzname = "D", FifaCode = "GER", Kontinent = Kontinent.Europa, Verband = verband,
                Flagge = flagge ? _png : null
            });
        await ctx.SaveChangesAsync();
        var vm = kontext.Services.GetRequiredService<LaenderUndVerbaendeViewModel>();
        await vm.AktivierenAsync();
        return (kontext.Render<LaenderUndVerbaendeSeite>(p => p.Add(s => s.ViewModel, vm)), vm);
    }
}
