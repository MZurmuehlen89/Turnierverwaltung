using Bunit;
using CommunityToolkit.Mvvm.Input;
using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Web.Components.Seiten;
using Fussballturnierverwaltung.Web.Components.Shell;
using Fussballturnierverwaltung.Web.Sitzung;
using Microsoft.Extensions.DependencyInjection;
using System.Windows.Input;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#805 K6–K8: die Seite „Einzelspiel-Simulation“. Was eine geänderte Eingabe verwirft, prüfen die
/// ViewModel-Tests; hier steht, was die Seite zeigt und was ihre Felder ans ViewModel geben.</summary>
public class EinzelspielSeiteTests
{
    private const string HEIM = "[data-testid='Einzelspiel.Heim']";
    private const string AUSWAERTS = "[data-testid='Einzelspiel.Auswaerts']";
    private const string HEIM_VERBAND = "[data-testid='Einzelspiel.HeimVerband']";
    private const string REGELWERK = "[data-testid='Einzelspiel.Regelwerk']";
    private const string MIT_RUECKSPIEL = "[data-testid='Einzelspiel.MitRueckspiel']";
    private const string AUSWAERTSTOR = "[data-testid='Einzelspiel.Auswaertstorregel']";
    private const string HINSPIEL_HEIM = "[data-testid='Einzelspiel.HinspielHeimTore']";
    private const string UEBERNEHMEN = "[data-testid='Einzelspiel.HinspielUebernehmen']";
    private const string GESAMT = "[data-testid='Einzelspiel.Gesamt']";
    private const string SIEGER = "[data-testid='Einzelspiel.Sieger']";
    private const string HINSPIEL = "[data-testid='Einzelspiel.Hinspiel']";
    private const string RUECKSPIEL = "[data-testid='Einzelspiel.Rueckspiel']";
    private const string RUECKSPIEL_AUSSTEHEND = "[data-testid='Einzelspiel.RueckspielAusstehend']";
    private const string WIEDERHOLUNG_AUSSTEHEND = "[data-testid='Einzelspiel.WiederholungsspielAusstehend']";
    private const string SPIEL = "[data-testid='Spielbericht.Spiel']";
    private const string SPIEL_WIEDERHOLUNG = "[data-testid='Spielbericht.Wiederholungsspiel']";
    private const string SPIEL_AUSSTEHEND = "[data-testid='Spielbericht.WiederholungsspielAusstehend']";
    private const string LEERTEXT = ".spielbericht-leer";
    private const string MIT_WIEDERHOLUNG = "Wiederholungsspiel + Los";
    private const string OHNE_WIEDERHOLUNG = "Elfmeterschießen";
    private const string WIEDERHOLUNG_KNOPF = "Befehlsleiste.WiederholungsspielSimulieren";
    private const int VERSUCHE = 100;

    private static readonly TimeSpan _warten = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task NeueSeite_Leertext_NichtsZuSimulieren_OhneRueckspielFelder()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await SeiteAsync(kontext);

        seite.Find(LEERTEXT).TextContent.Should().Be("Zwei Mannschaften auswählen und auf „Einzelspiel simulieren“ klicken.");
        vm.EinzelspielFreiBefehl.CanExecute(null).Should().BeFalse();
        seite.FindAll($"{HEIM_VERBAND} option").Select(o => o.TextContent).Should().Equal("— Alle —", "AFC", "UEFA");
        seite.Find($"{REGELWERK} option").TextContent.Should().Be("Ohne Regelwerk (kein Tiebreaker)");
        seite.FindAll(AUSWAERTSTOR).Should().BeEmpty();
        seite.FindAll(UEBERNEHMEN).Should().BeEmpty();
        seite.FindAll(GESAMT).Should().BeEmpty();
    }

    [Fact]
    public async Task Einzelspiel_WahlUeberDieSuche_ZeigtDenBericht_UndSpeichertNichts()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await SeiteAsync(kontext);

        await WaehlenAsync(seite, HEIM, "Heim");
        await WaehlenAsync(seite, AUSWAERTS, "Heim");
        vm.EinzelspielFreiBefehl.CanExecute(null).Should().BeFalse("eine Mannschaft spielt nicht gegen sich");
        await WaehlenAsync(seite, AUSWAERTS, "Gast");
        vm.EinzelspielFreiBefehl.CanExecute(null).Should().BeTrue();

        await AusfuehrenAsync(seite, vm.EinzelspielFreiBefehl);

        seite.WaitForAssertion(() => seite.Find($"{SPIEL} [data-testid='SpielKopf.HeimName']").TextContent.Should().Be("Heim"), _warten);
        seite.Find("[data-testid='Einzelspiel.Protokoll']").TextContent.Trim().Should().Be("Spielprotokoll · Heim vs. Gast");
        seite.Find("[role='status'].nur-vorlesen").TextContent.Should().StartWith("Heim gegen Gast ");
        seite.FindAll(LEERTEXT).Should().BeEmpty();
        using var scope = kontext.Services.CreateScope();
        var daten = scope.ServiceProvider.GetRequiredService<TurnierverwaltungDbContext>();
        daten.SpielErgebnisse.Should().BeEmpty();
        daten.Spiele.Should().BeEmpty();
    }

    [Fact]
    public async Task Verbandsfilter_GrenztNurSeineSeiteEin_UndLaesstDieWahlStehen()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await SeiteAsync(kontext);
        await WaehlenAsync(seite, HEIM, "Heim");

        await seite.AusloesenAsync(HEIM_VERBAND, e => e.Change("1"));
        await seite.AusloesenAsync(HEIM, e => e.Focus());

        seite.FindAll("[data-testid='Einzelspiel.Heim.Vorschlaege'] [role='option']").Select(o => o.TextContent.Trim())
            .Should().Equal("Fern");
        vm.EinzelspielHeim!.Name.Should().Be("Heim");
        vm.AuswaertsAuswahl.Vorschlaege.Should().HaveCount(3);
    }

    [Fact]
    public async Task HinUndRueckspiel_VomEingetipptenHinspielBisZumSieger_NeuesHinspielVerwirft()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await PaarungAsync(kontext, OHNE_WIEDERHOLUNG, mitRueckspiel: true);
        seite.Find(LEERTEXT).TextContent.Should().Be("Hinspiel oben simulieren oder Ergebnis eintippen und übernehmen.");
        seite.FindAll(AUSWAERTSTOR).Should().ContainSingle();
        Knoepfe(vm).Should().NotContain(WIEDERHOLUNG_KNOPF, "dieses Regelwerk kennt kein Wiederholungsspiel");

        await HinspielAsync(seite, 3, 1);

        seite.WaitForAssertion(() => seite.Find($"{GESAMT} [data-testid='SpielKopf.Score']").TextContent.Should().Be("3:1"), _warten);
        seite.Find($"{GESAMT} [data-testid='SpielKopf.Entscheidung']").TextContent.Should().Be("Ergebnis nach Hinspiel");
        seite.Find($"{HINSPIEL} [data-testid='SpielKopf.Kontext']").TextContent.Should().Be("Hinspiel");
        seite.Find(RUECKSPIEL_AUSSTEHEND).TextContent.Should().Contain("Rückspiel simulieren");
        seite.FindAll(SIEGER).Should().BeEmpty();

        await AusfuehrenAsync(seite, vm.RueckspielSimulierenBefehl);

        seite.WaitForAssertion(() => seite.Find(SIEGER).TextContent.Should().Be(vm.SiegerText), _warten);
        seite.Find(RUECKSPIEL).Should().NotBeNull();
        seite.FindAll(RUECKSPIEL_AUSSTEHEND).Should().BeEmpty();
        seite.Find(SIEGER).ParentElement!.GetAttribute("role").Should().Be("status", "der Sieger wird angesagt");

        await HinspielAsync(seite, 0, 0);

        seite.WaitForAssertion(() => seite.FindAll(RUECKSPIEL_AUSSTEHEND).Should().ContainSingle(), _warten);
        seite.FindAll(RUECKSPIEL).Should().BeEmpty();
        seite.FindAll(SIEGER).Should().BeEmpty();

        await seite.AusloesenAsync(MIT_RUECKSPIEL, e => e.Change(false));

        seite.WaitForAssertion(() => seite.Find(LEERTEXT).TextContent.Should().StartWith("Zwei Mannschaften"), _warten);
        seite.FindAll(GESAMT).Should().BeEmpty();
        seite.FindAll(HINSPIEL).Should().BeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Wiederholungsspiel_PlatzhalterNachDemRemis_DerBefehlErsetztIhn(bool mitRueckspiel)
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await PaarungAsync(kontext, MIT_WIEDERHOLUNG, mitRueckspiel);
        var platzhalter = mitRueckspiel ? WIEDERHOLUNG_AUSSTEHEND : SPIEL_AUSSTEHEND;
        Knoepfe(vm).Should().Contain(WIEDERHOLUNG_KNOPF);

        await BisRemisAsync(seite, vm, mitRueckspiel);

        seite.WaitForAssertion(() => seite.Find(platzhalter).TextContent.Should().Contain("Wiederholungsspiel simulieren"), _warten);
        seite.FindAll(SIEGER).Should().BeEmpty();
        vm.WiederholungsspielSimulierenBefehl.CanExecute(null).Should().BeTrue();

        await AusfuehrenAsync(seite, vm.WiederholungsspielSimulierenBefehl);

        var karte = mitRueckspiel ? "[data-testid='Einzelspiel.Wiederholungsspiel']" : SPIEL_WIEDERHOLUNG;
        seite.WaitForAssertion(() => seite.FindAll(karte).Should().ContainSingle(), _warten);
        seite.FindAll(platzhalter).Should().BeEmpty();
    }

    [Fact]
    public async Task OhneRegelwerk_Gewaehlt_NimmtPlatzhalterUndKnopfWeg()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await PaarungAsync(kontext, MIT_WIEDERHOLUNG, mitRueckspiel: true);
        await BisRemisAsync(seite, vm, mitRueckspiel: true);

        await seite.AusloesenAsync(REGELWERK, e => e.Change("-1"));

        seite.WaitForAssertion(() => seite.FindAll(WIEDERHOLUNG_AUSSTEHEND).Should().BeEmpty(), _warten);
        vm.EinzelspielRegelwerk.Should().BeNull();
        Knoepfe(vm).Should().NotContain(WIEDERHOLUNG_KNOPF);
    }

    [Fact]
    public async Task Fehlermeldung_WirdAlsAlarmGemeldet()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await SeiteAsync(kontext);

        await seite.InvokeAsync(() => vm.Fehlermeldung = "Kaputt");

        seite.WaitForAssertion(() =>
            seite.Find("[data-testid='Einzelspiel.Fehlermeldung'][role='alert']").TextContent.Should().Be("Kaputt"), _warten);
    }

    [Fact]
    public async Task Menue_FuehrtZurSeite()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();

        var gruppe = new WebNavigationsMenue().Erstellen(kontext.Services.GetRequiredService<INavigationService>())
            .Single(g => g.Titel == "Einzelspiel");

        gruppe.Eintraege.Select(e => e.AutomationId).Should().Equal("Navigation.EinzelspielSimulation");
        SeitenZuordnung.Komponente(typeof(EinzelspielSimulationsViewModel)).Should().Be(typeof(EinzelspielSeite));
    }

    // ── Aufbau und Bedienung ──────────────────────────────────────────────

    private static async Task<(IRenderedComponent<EinzelspielSeite> Seite, EinzelspielSimulationsViewModel Vm)> SeiteAsync(
        BunitContext kontext)
    {
        await AnlegenAsync(kontext);
        var vm = kontext.Services.GetRequiredService<EinzelspielSimulationsViewModel>();
        await vm.AktivierenAsync();
        return (kontext.Render<EinzelspielSeite>(p => p.Add(s => s.ViewModel, vm)), vm);
    }

    private static async Task<(IRenderedComponent<EinzelspielSeite> Seite, EinzelspielSimulationsViewModel Vm)> PaarungAsync(
        BunitContext kontext, string regelwerk, bool mitRueckspiel)
    {
        var (seite, vm) = await SeiteAsync(kontext);
        await WaehlenAsync(seite, HEIM, "Heim");
        await WaehlenAsync(seite, AUSWAERTS, "Gast");
        var index = vm.AlleRegelwerke.Select(r => r.Name).ToList().IndexOf(regelwerk);
        await seite.AusloesenAsync(REGELWERK, e => e.Change(index.ToString()));
        if (mitRueckspiel) await seite.AusloesenAsync(MIT_RUECKSPIEL, e => e.Change(true));
        return (seite, vm);
    }

    private static async Task AnlegenAsync(BunitContext kontext)
    {
        using var scope = kontext.Services.CreateScope();
        var daten = scope.ServiceProvider.GetRequiredService<TurnierverwaltungDbContext>();
        var deutschland = new Land { Name = "Deutschland", Verband = new Verband { Name = "UEFA", Kurzname = "UEFA" } };
        var japan = new Land { Name = "Japan", Verband = new Verband { Name = "AFC", Kurzname = "AFC" } };
        daten.Mannschaften.AddRange(Team("Heim", deutschland), Team("Gast", deutschland), Team("Fern", japan));
        daten.Regelwerke.Add(RegelwerkMit(MIT_WIEDERHOLUNG, VerfahrenArt.Wiederholungsspiel, VerfahrenArt.Losentscheid));
        daten.Regelwerke.Add(RegelwerkMit(OHNE_WIEDERHOLUNG, VerfahrenArt.Elfmeterschiessen));
        await daten.SaveChangesAsync(Xunit.TestContext.Current.CancellationToken);
    }

    private static Mannschaft Team(string name, Land land) => new()
    {
        Name = name, Kurzname = name, Land = land,
        OffensivRating = 70, MittelfeldRating = 70, DefensivRating = 70
    };

    private static Regelwerk RegelwerkMit(string name, params VerfahrenArt[] kette) => new()
    {
        Name = name,
        Entscheidungsverfahren = [.. kette.Select((art, i) => new EntscheidungsVerfahren { Reihenfolge = i + 1, VerfahrenArt = art })]
    };

    private static async Task WaehlenAsync(IRenderedComponent<EinzelspielSeite> seite, string feld, string name)
    {
        await seite.AusloesenAsync(feld, e => e.Input(name));
        await seite.AusloesenAsync(feld, e => e.KeyDown("Enter"));
    }

    private static async Task HinspielAsync(IRenderedComponent<EinzelspielSeite> seite, int heim, int auswaerts)
    {
        await seite.AusloesenAsync(HINSPIEL_HEIM, e => e.Input(heim.ToString()));
        await seite.AusloesenAsync("[data-testid='Einzelspiel.HinspielAuswaertsTore']", e => e.Input(auswaerts.ToString()));
        await seite.AusloesenAsync(UEBERNEHMEN, e => e.Click());
    }

    private static Task AusfuehrenAsync(IRenderedComponent<EinzelspielSeite> seite, ICommand befehl) =>
        seite.InvokeAsync(() => ((IAsyncRelayCommand)befehl).ExecuteAsync(null));

    private static async Task BisRemisAsync(
        IRenderedComponent<EinzelspielSeite> seite, EinzelspielSimulationsViewModel vm, bool mitRueckspiel)
    {
        if (mitRueckspiel) await HinspielAsync(seite, 0, 0);
        var befehl = mitRueckspiel ? vm.RueckspielSimulierenBefehl : vm.EinzelspielFreiBefehl;
        for (var i = 0; i < VERSUCHE && !vm.ZeigeWiederholungAusstehend; i++)
            await AusfuehrenAsync(seite, befehl);
        vm.ZeigeWiederholungAusstehend.Should().BeTrue("unter so vielen Spielen ist ein Remis");
    }

    private static IEnumerable<string?> Knoepfe(EinzelspielSimulationsViewModel vm) =>
        vm.RibbonZusatzGruppen.SelectMany(g => g.Aktionen).Select(a => a.AutomationId);
}
