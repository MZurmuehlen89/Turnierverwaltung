using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Web.Components.Shell;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#794 K3: Rückfrage beim Menüwechsel mit ungespeicherten Änderungen und der Schutz vor Neuladen und
/// Schließen des Tabs (<c>beforeunload</c>). Der echte Browser folgt in #796 (Playwright).</summary>
public class RahmenTests
{
    private const string VERLASSEN_SCHUETZEN = "turnierverwaltung.verlassenSchuetzen";

    [Fact]
    public async Task Menuewechsel_MitUngespeichertenAenderungen_FragtNach_AbbrechenBleibtAufDerSeite()
    {
        await using var kontext = KomponentenUmgebung.Erstellen(d => d.AddTestmenue());
        var (rahmen, main) = Rendern(kontext);
        var seite = await ErsteOeffnenAsync(rahmen, main);
        seite.Geaendert = true;

        await rahmen.AusloesenAsync("[data-testid='Navigation.Zweite']", e => e.Click());
        await rahmen.AusloesenAsync("[data-testid='Dialog.Schliessen']", e => e.Click());

        rahmen.WaitForAssertion(() => rahmen.FindAll("[data-testid='Dialog.Schliessen']").Should().BeEmpty());
        main.AktuellesViewModel.Should().BeSameAs(seite);
        rahmen.Find("[data-testid='Navigation.Erste']").GetAttribute("aria-current").Should().Be("page");
    }

    [Fact]
    public async Task Menuewechsel_MitUngespeichertenAenderungen_VerwerfenWechseltDieSeite()
    {
        await using var kontext = KomponentenUmgebung.Erstellen(d => d.AddTestmenue());
        var (rahmen, main) = Rendern(kontext);
        var seite = await ErsteOeffnenAsync(rahmen, main);
        seite.Geaendert = true;

        await rahmen.AusloesenAsync("[data-testid='Navigation.Zweite']", e => e.Click());
        await rahmen.AusloesenAsync("[data-testid='Dialog.Sekundaer']", e => e.Click());

        rahmen.WaitForAssertion(() => main.AktuellesViewModel.Should().BeOfType<LeereSeite>());
    }

    [Fact]
    public async Task Menuewechsel_OhneAenderungen_FragtNicht()
    {
        await using var kontext = KomponentenUmgebung.Erstellen(d => d.AddTestmenue());
        var (rahmen, main) = Rendern(kontext);
        await ErsteOeffnenAsync(rahmen, main);

        await rahmen.AusloesenAsync("[data-testid='Navigation.Zweite']", e => e.Click());

        rahmen.WaitForAssertion(() => main.AktuellesViewModel.Should().BeOfType<LeereSeite>());
        rahmen.FindAll("[data-testid='Dialog']").Should().BeEmpty();
    }

    [Fact]
    public async Task VerlassenSchutz_IstGenauBeiUngespeichertenAenderungenAktiv()
    {
        await using var kontext = KomponentenUmgebung.Erstellen(d => d.AddTestmenue());
        var (rahmen, main) = Rendern(kontext);
        var seite = await ErsteOeffnenAsync(rahmen, main);
        Schutzaufrufe(kontext).Should().BeEmpty("ohne Änderungen bleibt der Schutz aus");

        seite.Geaendert = true;
        await rahmen.AbwartenAsync(() => Schutzaufrufe(kontext).Should().Equal(true));
        rahmen.Find("[data-testid='Hauptfenster.Befehlsleiste'][data-status='Ungespeichert']");

        seite.Geaendert = false;
        await rahmen.AbwartenAsync(() => Schutzaufrufe(kontext).Should().Equal(true, false));
        rahmen.FindAll("[data-testid='Hauptfenster.Befehlsleiste'][data-status='Ungespeichert']").Should().BeEmpty();
    }

    [Fact]
    public async Task VerlassenSchutz_EndetMitDemWechselAufEineSeiteOhneAenderungen()
    {
        await using var kontext = KomponentenUmgebung.Erstellen(d => d.AddTestmenue());
        var (rahmen, main) = Rendern(kontext);
        var seite = await ErsteOeffnenAsync(rahmen, main);
        seite.Geaendert = true;
        await rahmen.AbwartenAsync(() => Schutzaufrufe(kontext).Should().Equal(true));

        await rahmen.AusloesenAsync("[data-testid='Navigation.Zweite']", e => e.Click());
        await rahmen.AusloesenAsync("[data-testid='Dialog.Sekundaer']", e => e.Click());

        await rahmen.AbwartenAsync(() => Schutzaufrufe(kontext).Should().Equal(true, false));
    }

    private static (IRenderedComponent<Rahmen> Rahmen, MainViewModel Main) Rendern(BunitContext kontext)
    {
        var main = kontext.Services.GetRequiredService<MainViewModel>();
        return (kontext.Render<Rahmen>(p => p.Add(r => r.ViewModel, main)), main);
    }

    private static async Task<BearbeitbareSeite> ErsteOeffnenAsync(IRenderedComponent<Rahmen> rahmen, MainViewModel main)
    {
        await rahmen.AusloesenAsync("[data-testid='Navigation.Erste']", e => e.Click());
        rahmen.WaitForAssertion(() => main.AktuellesViewModel.Should().BeOfType<BearbeitbareSeite>());
        return (BearbeitbareSeite)main.AktuellesViewModel!;
    }

    private static IEnumerable<bool> Schutzaufrufe(BunitContext kontext) =>
        kontext.JSInterop.Invocations[VERLASSEN_SCHUETZEN].Select(a => (bool)a.Arguments[0]!);
}
