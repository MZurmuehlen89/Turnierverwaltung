using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Tests.Praesentation;
using Fussballturnierverwaltung.Web.Components.Seiten.Turnierdurchfuehrung;
using Fussballturnierverwaltung.Web.Components.Shell;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#801 K1–K3: Zustände der Web-Seite „Turnierdurchführung“, Liste, Neu-Formular und Kopfdaten. Die Logik
/// prüfen die ViewModel-Tests, die Wege im Browser Playwright.</summary>
public class TurnierdurchfuehrungSeiteTests
{
    private const string PLATZHALTER = ".platzhalter-zeile";
    private const string HINWEIS = "[data-testid='Auslosung.Hinweis']";
    private const string FEHLER = "[data-testid='Auslosung.Fehler'][role='alert']";
    private const string EINTRAEGE = "[data-testid='Auslosung.Liste'] [role='option']";
    private const string KOPFZEILE = "[data-testid='Auslosung.Kopfzeile']";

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
        var (seite, vm) = await SeiteMitTurnierAsync(kontext, art: null);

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
        var (seite, vm) = await SeiteMitTurnierAsync(kontext, Auslosungsart.NachToepfen);

        await OeffnenAsync(seite);

        seite.Find("[data-testid='Auslosung.DetailName']").GetAttribute("value").Should().Be("Auslosung Gruppenphase");
        seite.Find("[data-testid='Auslosung.DetailLostoepfe']").GetAttribute("value").Should().Be("2");
        seite.FindAll("[data-testid='Auslosung.Rangliste']").Should().ContainSingle();
        await seite.InvokeAsync(() => seite.Find("[data-testid='Auslosung.DetailName']").Input("Neuer Name"));

        vm.AuslosungTab.SpeichernCommand.CanExecute(null).Should().BeTrue();
    }

    [Fact]
    public async Task Manuell_NenntDenSperrgrund()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await SeiteMitTurnierAsync(kontext, Auslosungsart.Manuell);

        await OeffnenAsync(seite);

        seite.Find("[data-testid='Auslosung.Sperrgrund']").TextContent.Should().Contain("Desktop-App");
    }

    [Fact]
    public async Task Fehlermeldung_IstInJedemZustandSichtbar()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await SeiteMitTurnierAsync(kontext, Auslosungsart.NachToepfen);

        await seite.InvokeAsync(() => vm.AuslosungTab.Fehlermeldung = "Ohne Auswahl");
        seite.WaitForAssertion(() => seite.Find(FEHLER).TextContent.Should().Be("Ohne Auswahl"));

        await OeffnenAsync(seite);
        await seite.InvokeAsync(() => vm.AuslosungTab.Fehlermeldung = "Mit Detail");
        seite.WaitForAssertion(() => seite.Find(FEHLER).TextContent.Should().Be("Mit Detail"));
    }

    private static IRenderedComponent<TurnierdurchfuehrungSeite> Rendern(
        BunitContext kontext, TurnierdurchfuehrungViewModel vm) =>
        kontext.Render<TurnierdurchfuehrungSeite>(p => p.Add(s => s.ViewModel, vm));

    private static async Task OeffnenAsync(IRenderedComponent<TurnierdurchfuehrungSeite> seite)
    {
        await seite.InvokeAsync(() => seite.Find(EINTRAEGE).Click());
        seite.WaitForAssertion(() => seite.FindAll(KOPFZEILE).Should().ContainSingle(), TimeSpan.FromSeconds(10));
    }

    // Die Daten entstehen in einem eigenen Scope, damit das ViewModel sie laden muss
    private static async Task<(IRenderedComponent<TurnierdurchfuehrungSeite>, TurnierdurchfuehrungViewModel)> SeiteMitTurnierAsync(
        BunitContext kontext, Auslosungsart? art)
    {
        using (var scope = kontext.Services.CreateScope())
        {
            var daten = scope.ServiceProvider.GetRequiredService<TurnierverwaltungDbContext>();
            AuslosungTestaufbau.Befuellen(daten, quote: false);
            await daten.SaveChangesAsync(Xunit.TestContext.Current.CancellationToken);
            if (art is { } auslosungsart)
                await AuslosungTestaufbau.AuslosungAnlegenAsync(
                    daten, scope.ServiceProvider.GetRequiredService<AuslosungService>(), auslosungsart);
        }

        var vm = kontext.Services.GetRequiredService<TurnierdurchfuehrungViewModel>();
        await vm.AktivierenAsync();
        if (vm.TabKoordinator.AusgewaehlteInstanz is null)
            vm.TabKoordinator.AusgewaehlteInstanz = vm.TabKoordinator.InstanzenGefiltert.First();
        var seite = Rendern(kontext, vm);
        seite.WaitForAssertion(() => vm.AuslosungTab.KeinTurnierGewaehlt.Should().BeFalse(), TimeSpan.FromSeconds(10));
        seite.WaitForAssertion(() => seite.FindAll(PLATZHALTER).Should().BeEmpty(), TimeSpan.FromSeconds(10));
        return (seite, vm);
    }
}
