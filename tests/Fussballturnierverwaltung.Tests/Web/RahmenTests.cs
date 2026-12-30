using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Zugaenge;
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

    // ── Benutzer (#658) ────────────────────────────

    [Fact]
    public async Task Helfer_SiehtSeinenNamenUndDassErNurAnsehenDarf_UndKeineKnoepfeZumAendern()
    {
        await using var kontext = AlsHelfer();
        var (rahmen, main) = Rendern(kontext);

        await ErsteOeffnenAsync(rahmen, main);

        rahmen.Find("[data-testid='Hauptfenster.Benutzer']").TextContent.Should().Be("Feld 1 – Anna");
        rahmen.FindAll("[data-testid='Hauptfenster.NurLesen']").Should().ContainSingle();
        rahmen.FindAll("[data-testid^='Befehlsleiste.']").Select(k => k.GetAttribute("data-testid")).Should().Equal("Befehlsleiste.Ansehen");
    }

    [Fact]
    public async Task Administrator_SiehtAlleKnoepfe()
    {
        await using var kontext = KomponentenUmgebung.Erstellen(d => d.AddTestmenue());
        var (rahmen, main) = Rendern(kontext);

        await ErsteOeffnenAsync(rahmen, main);

        rahmen.FindAll("[data-testid='Hauptfenster.NurLesen']").Should().BeEmpty();
        rahmen.FindAll("[data-testid^='Befehlsleiste.']").Select(k => k.GetAttribute("data-testid")).Should()
            .Contain(["Befehlsleiste.Neu", "Befehlsleiste.Speichern", "Befehlsleiste.Loeschen", "Befehlsleiste.Ansehen", "Befehlsleiste.Aendern"]);
    }

    [Fact]
    public async Task Abmelden_FragtDenHelferNach_WeilErSeinenCodeWiederBraucht()
    {
        await using var kontext = AlsHelfer();
        var (rahmen, _) = Rendern(kontext);

        await rahmen.AusloesenAsync("[data-testid='Hauptfenster.Abmelden']", e => e.Click());
        await rahmen.AusloesenAsync("[data-testid='Dialog.Schliessen']", e => e.Click());
        rahmen.WaitForAssertion(() => rahmen.FindAll("[data-testid='Dialog']").Should().BeEmpty());
        Abmeldungen(kontext).Should().BeEmpty();

        await rahmen.AusloesenAsync("[data-testid='Hauptfenster.Abmelden']", e => e.Click());
        await rahmen.AusloesenAsync("[data-testid='Dialog.Primaer']", e => e.Click());
        await rahmen.AbwartenAsync(() => Abmeldungen(kontext).Should().ContainSingle());
    }

    [Fact]
    public async Task Abmelden_FragtDenAdministratorNicht()
    {
        await using var kontext = KomponentenUmgebung.Erstellen(d => d.AddTestmenue());
        var (rahmen, _) = Rendern(kontext);

        await rahmen.AusloesenAsync("[data-testid='Hauptfenster.Abmelden']", e => e.Click());

        await rahmen.AbwartenAsync(() => Abmeldungen(kontext).Should().ContainSingle());
    }

    /// <summary>Abgeschickt wird das Formular aus <c>App.razor</c> (#843 K4).</summary>
    private static IEnumerable<object> Abmeldungen(BunitContext kontext) =>
        kontext.JSInterop.Invocations.Where(a => a.Identifier == "turnierverwaltung.abmelden").Cast<object>();

    private static BunitContext AlsHelfer() =>
        KomponentenUmgebung.Erstellen(d => d.AddTestmenue().AddBenutzer(Benutzer.Helfer(1, "Feld 1 – Anna")));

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
