using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Tests.Praesentation;
using Fussballturnierverwaltung.Web.Components.Seiten;
using Fussballturnierverwaltung.Web.Components.Shell;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#794: Die Regelwerke-Seite als Pilot der Web-Oberfläche – Liste mit Pfeiltasten und Feldfehler am Feld
/// (K10), angebunden an dasselbe ViewModel wie WinUI. Optik prüft der Nutzer (K6).</summary>
public class RegelwerkeSeiteTests
{
    private const string LISTE = "[data-testid='Regelwerke.Liste']";
    private const string NAME = "[data-testid='Regelwerke.Name']";
    private const string ERSTER_EINTRAG = "[data-testid='Regelwerke.Liste'] [role='option']";

    [Fact]
    public async Task Liste_PfeiltastenPos1UndEnde_WaehlenUmUndFuellenDasFormular()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext, "Alpha", "Beta", "Gamma");
        var liste = seite.Find(LISTE);

        liste.KeyDown("ArrowDown");
        Gewaehlt(seite, vm).Should().Be("Alpha");
        seite.WaitForAssertion(() => seite.Find(NAME).GetAttribute("value").Should().Be("Alpha"));

        seite.Find(LISTE).KeyDown("ArrowDown");
        Gewaehlt(seite, vm).Should().Be("Beta");

        seite.Find(LISTE).KeyDown("End");
        Gewaehlt(seite, vm).Should().Be("Gamma");
        seite.Find(LISTE).KeyDown("ArrowDown");
        Gewaehlt(seite, vm).Should().Be("Gamma", "am Ende bleibt die Auswahl stehen");

        seite.Find(LISTE).KeyDown("ArrowUp");
        Gewaehlt(seite, vm).Should().Be("Beta");
        seite.Find(LISTE).KeyDown("Home");
        Gewaehlt(seite, vm).Should().Be("Alpha");
    }

    [Fact]
    public async Task LeererName_MarkiertDasFeld_AnderesFeldBleibtGueltig()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await RendernAsync(kontext, "Alpha");
        seite.Find(ERSTER_EINTRAG).Click();

        seite.WaitForElement(NAME).Input("");

        seite.WaitForAssertion(() =>
        {
            var name = seite.Find(NAME);
            name.GetAttribute("aria-invalid").Should().Be("true");
            seite.Find("#" + name.GetAttribute("aria-describedby")).TextContent.Should().Be("Regelwerk-Name darf nicht leer sein.");
        });
        seite.Find("[data-testid='Regelwerke.GueltigVon']").HasAttribute("aria-invalid").Should().BeFalse();
    }

    [Fact]
    public async Task Verfahren_ZeigtDeutscheNamen_WiederholungsspielAmEndeMarkiertDieListe()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext, "Alpha");
        seite.Find(ERSTER_EINTRAG).Click();
        seite.WaitForAssertion(() =>
            seite.Find("[data-testid='Regelwerke.Verfahren']").TextContent.Should().Contain("Elfmeterschießen"));

        await seite.InvokeAsync(() =>
        {
            vm.NeuesVerfahren = VerfahrenArt.Wiederholungsspiel;
            vm.VerfahrenHinzufuegenCommand.Execute(null);
        });

        seite.WaitForAssertion(() =>
        {
            var verfahren = seite.Find("[data-testid='Regelwerke.Verfahren']");
            verfahren.GetAttribute("aria-invalid").Should().Be("true");
            seite.Find("#" + verfahren.GetAttribute("aria-describedby")).TextContent.Should().StartWith("Nach dem Wiederholungsspiel");
        });
    }

    [Fact]
    public async Task Menue_OeffnetDieRegelwerkeSeiteImRahmen()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var main = kontext.Services.GetRequiredService<MainViewModel>();
        var rahmen = kontext.Render<Rahmen>(p => p.Add(r => r.ViewModel, main));

        await rahmen.Find("[data-testid='Navigation.Regelwerke']").ClickAsync(new());

        rahmen.WaitForAssertion(() => rahmen.FindComponents<RegelwerkeSeite>().Should().ContainSingle());
    }

    private static async Task<(IRenderedComponent<RegelwerkeSeite> Seite, RegelwerkeViewModel ViewModel)> RendernAsync(
        BunitContext kontext, params string[] namen)
    {
        var ctx = kontext.Services.GetRequiredService<TurnierverwaltungDbContext>();
        foreach (var name in namen) ViewModelTestdaten.RegelwerkMitVerfahren(ctx, name);
        await ctx.SaveChangesAsync();
        var vm = kontext.Services.GetRequiredService<RegelwerkeViewModel>();
        await vm.AktivierenAsync();
        return (kontext.Render<RegelwerkeSeite>(p => p.Add(s => s.ViewModel, vm)), vm);
    }

    /// <summary>Die Auswahl im ViewModel und in der Liste (aria-selected, aria-activedescendant) stimmen überein.</summary>
    private static string? Gewaehlt(IRenderedComponent<RegelwerkeSeite> seite, RegelwerkeViewModel vm)
    {
        seite.WaitForAssertion(() =>
        {
            var liste = seite.Find(LISTE);
            var gewaehlt = liste.QuerySelector("[aria-selected='true']");
            gewaehlt.Should().NotBeNull();
            liste.GetAttribute("aria-activedescendant").Should().Be(gewaehlt.Id);
            gewaehlt.QuerySelector("[data-testid='Regelwerke.ListeName']")!.TextContent.Should().Be(vm.Ausgewaehltes?.Name);
        });
        return vm.Ausgewaehltes?.Name;
    }
}
