using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Web.Components.Seiten.Turnierdurchfuehrung;
using Fussballturnierverwaltung.Web.Components.Shell;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#801 K1–K3: Zustände der Web-Seite „Turnierdurchführung“, Liste, Neu-Formular und Kopfdaten. Die Logik
/// prüfen die ViewModel-Tests, die Wege im Browser Playwright.</summary>
public class TurnierdurchfuehrungSeiteTests
{
    private const string PLATZHALTER = AuslosungWebAufbau.PLATZHALTER;
    private const string HINWEIS = "[data-testid='Auslosung.Hinweis']";
    private const string FEHLER = "[data-testid='Auslosung.Fehler'][role='alert']";
    private const string EINTRAEGE = AuslosungWebAufbau.EINTRAEGE;
    private const string KOPFZEILE = AuslosungWebAufbau.KOPFZEILE;

    [Fact]
    public void SeiteUndMenue_KennenDieTurnierdurchfuehrung() =>
        SeitenZuordnung.Komponente(typeof(TurnierdurchfuehrungViewModel)).Should().Be<TurnierdurchfuehrungSeite>();

    [Fact]
    public async Task WaehrendDesLadens_PlatzhalterStattHinweis()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var vm = kontext.Services.GetRequiredService<TurnierdurchfuehrungViewModel>();

        var seite = Rendern(kontext, vm);

        seite.FindAll(PLATZHALTER).Should().NotBeEmpty();
        seite.Markup.Should().NotContain("Kein Turnier gewählt").And.NotContain("Turnier und Runde wählen");
    }

    [Fact]
    public async Task OhneTurnier_NenntDasUndOeffnetDieAuswahl()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var anbieter = kontext.Render<MudDialogProvider>();
        var vm = kontext.Services.GetRequiredService<TurnierdurchfuehrungViewModel>();
        await vm.AktivierenAsync();
        var seite = Rendern(kontext, vm);

        seite.Find(HINWEIS).TextContent.Should().Be("Kein Turnier gewählt");
        await seite.InvokeAsync(() => seite.Find("[data-testid='Turnierdurchfuehrung.Turnier']").Click());

        anbieter.WaitForAssertion(
            () => anbieter.FindAll("[data-testid='TurnierAuswahl.Liste']").Should().ContainSingle(), TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task OhneAuslosung_NenntDenNaechstenSchritt_NeuZeigtDasFormular()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await AuslosungWebAufbau.SeiteAsync(kontext, art: null);

        seite.Find(HINWEIS).TextContent.Should().Contain("Noch keine Auslosung");

        await seite.InvokeAsync(() => vm.AuslosungTab.NeuCommand.ExecuteAsync(null));

        seite.WaitForAssertion(() => seite.FindAll("[data-testid='Auslosung.Runde']").Should().ContainSingle());
        seite.Find("[data-testid='Auslosung.AnzahlLostoepfe']").HasAttribute("disabled").Should().BeTrue();
        seite.Markup.Should().Contain("Bei „Zufällig“ gibt es nur einen Lostopf.");

        await seite.InvokeAsync(() => vm.AuslosungTab.SpeichernCommand.ExecuteAsync(null));

        seite.WaitForAssertion(() => seite.FindAll(EINTRAEGE).Should().ContainSingle(), TimeSpan.FromSeconds(10));
        seite.WaitForAssertion(() => seite.Find(KOPFZEILE).TextContent.Should().Contain("Gruppenphase  ·  Zufällig"));
    }

    [Fact]
    public async Task Anklicken_ZeigtKopfdaten_AenderungMachtSpeicherbar()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await AuslosungWebAufbau.SeiteAsync(kontext, Auslosungsart.NachToepfen);

        await AuslosungWebAufbau.OeffnenAsync(seite);

        seite.Find("[data-testid='Auslosung.DetailName']").GetAttribute("value").Should().Be("Auslosung Gruppenphase");
        seite.Find("[data-testid='Auslosung.DetailLostoepfe']").GetAttribute("value").Should().Be("2");
        seite.FindAll("[data-testid='Auslosung.Rangliste']").Should().ContainSingle();
        await seite.InvokeAsync(() => seite.Find("[data-testid='Auslosung.DetailName']").Input("Neuer Name"));

        vm.AuslosungTab.SpeichernCommand.CanExecute(null).Should().BeTrue();
    }

    /// <summary>#802 K8: im Web dieselben Wege wie in WinUI, nichts ist gesperrt.</summary>
    [Theory]
    [InlineData(Auslosungsart.NachToepfen, true)]
    [InlineData(Auslosungsart.Manuell, false)]
    public async Task Durchfuehren_IstFrei_MitTvModusAusserBeiManuell(Auslosungsart art, bool mitTvModus)
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await AuslosungWebAufbau.SeiteAsync(kontext, art);

        await AuslosungWebAufbau.OeffnenAsync(seite);

        vm.AuslosungTab.AuslosungAusfuehrenCommand.CanExecute(null).Should().BeTrue();
        vm.AuslosungTab.AuslosungMitTvModusAusfuehrenCommand.CanExecute(null).Should().Be(mitTvModus);
        vm.RibbonZusatzGruppen.SelectMany(g => g.Aktionen).Any(a => a.AutomationId == "Befehlsleiste.TvModus")
            .Should().Be(mitTvModus);
    }

    [Fact]
    public async Task Fehlermeldung_IstInJedemZustandSichtbar()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await AuslosungWebAufbau.SeiteAsync(kontext, Auslosungsart.NachToepfen);

        await seite.InvokeAsync(() => vm.AuslosungTab.Fehlermeldung = "Ohne Auswahl");
        seite.WaitForAssertion(() => seite.Find(FEHLER).TextContent.Should().Be("Ohne Auswahl"));

        await AuslosungWebAufbau.OeffnenAsync(seite);
        await seite.InvokeAsync(() => vm.AuslosungTab.Fehlermeldung = "Mit Detail");
        seite.WaitForAssertion(() => seite.Find(FEHLER).TextContent.Should().Be("Mit Detail"));
    }

    private static IRenderedComponent<TurnierdurchfuehrungSeite> Rendern(
        BunitContext kontext, TurnierdurchfuehrungViewModel vm) =>
        kontext.Render<TurnierdurchfuehrungSeite>(p => p.Add(s => s.ViewModel, vm));
}
