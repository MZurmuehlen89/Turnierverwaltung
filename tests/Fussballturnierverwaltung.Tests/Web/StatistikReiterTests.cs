using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Web.Components.Seiten.Turnierdurchfuehrung;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#806 K1, K2: Auswertungsliste, Zustände und Ranglisten im Web. Was in den Ranglisten steht, rechnet das
/// ViewModel wie für WinUI; geprüft wird, dass die Seite genau das zeigt.</summary>
public class StatistikReiterTests
{
    private const string AUSWERTUNGEN = "[data-testid='Statistik.Auswertungen'] [role='option']";
    private const string TABELLE = "[data-testid='Statistik.Tabelle']";
    private const string KOEPFE = "[data-testid='Statistik.Spaltenkopf']";
    private const string ZEILEN = "[data-testid='Statistik.Zeile']";
    private const string MANNSCHAFT = "[data-testid='Statistik.Mannschaft']";
    private const string HINWEIS = "[data-testid='Statistik.Hinweis']";
    private const string FEHLER = "[data-testid='Statistik.Fehler'][role='alert']";
    private const string MENUE = "[data-testid='Statistik.Menue'] [role='menuitem']";

    public static TheoryData<StatistikAuswertungsart> Ranglisten =>
    [
        StatistikAuswertungsart.Gesamt, StatistikAuswertungsart.Heim, StatistikAuswertungsart.Auswaerts,
        StatistikAuswertungsart.Form, StatistikAuswertungsart.Halbzeit, StatistikAuswertungsart.Serien,
        StatistikAuswertungsart.Tore, StatistikAuswertungsart.Fairplay, StatistikAuswertungsart.Grosschancen,
        StatistikAuswertungsart.Verbaende
    ];

    [Fact]
    public async Task Oeffnen_WaehltGesamt_UndListetAlleAuswertungen()
    {
        await using var kontext = StatistikWebAufbau.Umgebung();

        var (reiter, vm) = await StatistikWebAufbau.ReiterAsync(kontext);

        reiter.FindAll(AUSWERTUNGEN).Select(e => e.QuerySelector(".statistik-titel-eintrag")!.TextContent)
            .Should().Equal(vm.Auswertungen.Select(a => a.Titel)).And.HaveCount(13);
        reiter.FindAll(AUSWERTUNGEN).Single(e => e.GetAttribute("aria-selected") == "true")
            .TextContent.Should().Contain("Gesamt");
    }

    [Theory]
    [MemberData(nameof(Ranglisten))]
    public async Task Rangliste_ZeigtKoepfeErklaerungenUndWerteDesViewModels(StatistikAuswertungsart art)
    {
        await using var kontext = StatistikWebAufbau.Umgebung();
        var (reiter, vm) = await StatistikWebAufbau.ReiterAsync(kontext, anpassen: daten =>
        {
            foreach (var ergebnis in daten.SpielErgebnisse.Local) ergebnis.MitChancendaten = true;
        });

        await WaehlenAsync(reiter, art);

        var tabelle = vm.Tabelle!;
        reiter.FindAll(KOEPFE).Select(k => (k.TextContent, k.GetAttribute("title")))
            .Should().Equal(tabelle.Spalten.Select(s => (s.Titel, (string?)s.Erlaeuterung)));
        reiter.Find($"{TABELLE} thead .st-name").TextContent.Should().Be(tabelle.NamensTitel);
        var zeilen = reiter.FindAll(ZEILEN);
        zeilen.Select(z => z.QuerySelector(MANNSCHAFT)!.TextContent.Trim()).Should().Equal(tabelle.Zeilen.Select(z => z.Name));
        zeilen.Select(z => string.Join('|', z.QuerySelectorAll("[data-testid='Statistik.Zelle']").Select(c => c.TextContent)))
            .Should().Equal(tabelle.Zeilen.Select(z => string.Join('|', z.Zellen.Select(c => c.Text))));
        zeilen.Select(z => string.Concat(z.QuerySelectorAll(".formkaestchen").Select(c => c.TextContent.Trim())))
            .Should().Equal(tabelle.Zeilen.Select(z => string.Concat(z.Form.Select(f => f.Buchstabe))));
    }

    /// <summary>Farbe ist nie der einzige Hinweis: Buchstabe im Kästchen, ausgeschriebener Name zum Vorlesen.</summary>
    [Fact]
    public async Task Form_KaestchenTragenBuchstabeUndName()
    {
        await using var kontext = StatistikWebAufbau.Umgebung();
        var (reiter, _) = await StatistikWebAufbau.ReiterAsync(kontext);

        await WaehlenAsync(reiter, StatistikAuswertungsart.Form);

        reiter.FindAll(".formkaestchen")
            .Select(k => (k.TextContent.Trim(), k.GetAttribute("aria-label"))).Distinct()
            .Should().BeEquivalentTo([("S", "Sieg"), ("U", "Unentschieden"), ("N", "Niederlage")]);
        reiter.FindAll($"{TABELLE} thead th").Select(k => k.TextContent).Should().Contain("Letzte Spiele");
    }

    [Fact]
    public async Task Grosschancen_MitSpielenOhneChancendaten_ZeigtDieFussnote()
    {
        await using var kontext = StatistikWebAufbau.Umgebung();
        var (reiter, vm) = await StatistikWebAufbau.ReiterAsync(kontext,
            anpassen: daten => daten.SpielErgebnisse.Local.First().MitChancendaten = true);

        await WaehlenAsync(reiter, StatistikAuswertungsart.Grosschancen);

        reiter.Find("[data-testid='Statistik.Fussnote']").TextContent
            .Should().Be(vm.Tabelle!.Fussnote).And.StartWith("Aus 1 von ");
    }

    /// <summary>Den Reiter gibt es nur, wenn die Oberfläche ihn anbietet.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Seite_ZeigtDenReiterNurMitAngebot(bool angeboten)
    {
        const string REITER = "[data-testid='Turnierdurchfuehrung.Reiter.Statistik']";
        await using var kontext = KomponentenUmgebung.Erstellen(dienste =>
            dienste.AddSingleton(new TurnierReiterAngebot(Simulation: true, Statistik: angeboten)));
        var vm = kontext.Services.GetRequiredService<TurnierdurchfuehrungViewModel>();
        await vm.AktivierenAsync();
        var seite = kontext.Render<TurnierdurchfuehrungSeite>(p => p.Add(s => s.ViewModel, vm));

        if (!angeboten)
        {
            seite.WaitForAssertion(() => seite.FindAll("[role='tab']").Should().HaveCount(3));
            seite.FindAll(REITER).Should().BeEmpty();
            return;
        }
        await seite.AusloesenAsync(REITER, e => e.Click());

        seite.WaitForAssertion(() => seite.Find(HINWEIS).TextContent.Should().Be("Kein Turnier gewählt"),
            TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task OhneTurnier_NenntDas()
    {
        await using var kontext = StatistikWebAufbau.Umgebung();
        var vm = kontext.Services.GetRequiredService<StatistikViewModel>();

        var reiter = kontext.Render<StatistikReiter>(p => p.Add(r => r.ViewModel, vm).Add(r => r.HatTurnier, false));

        reiter.Find(HINWEIS).TextContent.Should().Be("Kein Turnier gewählt");
    }

    [Fact]
    public async Task WaehrendDesLadens_PlatzhalterStattHinweis()
    {
        await using var kontext = StatistikWebAufbau.Umgebung();
        var vm = kontext.Services.GetRequiredService<StatistikViewModel>();

        var reiter = kontext.Render<StatistikReiter>(p => p.Add(r => r.ViewModel, vm).Add(r => r.HatTurnier, true));

        reiter.FindAll("[data-testid='Statistik.Laedt']").Should().ContainSingle();
        reiter.FindAll(HINWEIS).Should().BeEmpty();
    }

    [Fact]
    public async Task NochKeineSpiele_NenntDas()
    {
        await using var kontext = StatistikWebAufbau.Umgebung();

        var (reiter, _) = await StatistikWebAufbau.ReiterAsync(kontext, mitErgebnissen: false);

        reiter.Find(HINWEIS).TextContent.Should().StartWith("Noch keine abgeschlossenen Spiele.");
        reiter.FindAll(TABELLE).Should().BeEmpty();
    }

    [Theory]
    [InlineData(StatistikAuswertungsart.Heim, "neutralem Platz")]
    [InlineData(StatistikAuswertungsart.Auswaerts, "neutralem Platz")]
    [InlineData(StatistikAuswertungsart.Grosschancen, "ausführlich simulierten")]
    [InlineData(StatistikAuswertungsart.Tabellenverlauf, "keine Runde mit Tabelle")]
    public async Task GesperrteAuswertung_NenntDenGrund(StatistikAuswertungsart art, string grund)
    {
        await using var kontext = StatistikWebAufbau.Umgebung();
        var (reiter, vm) = await StatistikWebAufbau.ReiterAsync(kontext, anpassen: daten =>
        {
            foreach (var runde in daten.TurnierRunden)
            {
                runde.NeutralerSpielort = true;
                runde.Rundenart = Rundenart.KoRunde;
            }
        });
        var titel = vm.Auswertungen.Single(a => a.Art == art).Titel;

        var eintrag = reiter.FindAll(AUSWERTUNGEN).Single(e => e.QuerySelector(".statistik-titel-eintrag")!.TextContent == titel);
        eintrag.TextContent.Should().Contain(grund);
        eintrag.QuerySelector(".statistik-gesperrt").Should().NotBeNull();

        await WaehlenAsync(reiter, art);

        reiter.Find(HINWEIS).TextContent.Should().Contain(grund);
    }

    [Fact]
    public async Task Fehlermeldung_IstSichtbar()
    {
        await using var kontext = StatistikWebAufbau.Umgebung();
        var (reiter, vm) = await StatistikWebAufbau.ReiterAsync(kontext);

        await reiter.InvokeAsync(() => vm.LadefehlerMelden("Ohne Verbindung"));

        reiter.WaitForAssertion(() => reiter.Find(FEHLER).TextContent.Should().Be("Ohne Verbindung"));
    }

    [Fact]
    public async Task KlickAufMannschaft_OeffnetIhreSeite()
    {
        await using var kontext = StatistikWebAufbau.Umgebung();
        var (reiter, vm) = await StatistikWebAufbau.ReiterAsync(kontext);

        await reiter.AusloesenAsync($"{ZEILEN} button{MANNSCHAFT}", e => e.Click());

        vm.IstMannschaftsbereich.Should().BeTrue();
        vm.Mannschaft.Seite!.Mannschaft.Name.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task Menue_BietetStatistikUndAlleSpiele()
    {
        await using var kontext = StatistikWebAufbau.Umgebung();
        var (reiter, vm) = await StatistikWebAufbau.ReiterAsync(kontext);
        int? angefordert = null;
        vm.MannschaftsSpieleAngefordert += (_, id) => angefordert = id;

        await reiter.AusloesenAsync($"{ZEILEN} button{MANNSCHAFT}", e => e.ContextMenu());

        reiter.WaitForAssertion(() => reiter.FindAll(MENUE).Select(e => e.TextContent.Trim())
            .Should().Equal("Alle Spiele des Teams anzeigen", "Statistik anzeigen"));
        await reiter.AusloesenAsync(() => reiter.FindAll(MENUE)[0], e => e.Click());

        angefordert.Should().Be(vm.Tabelle!.Zeilen[0].Mannschaft!.Id);
    }

    [Fact]
    public async Task Verbandszeilen_HabenKeineAktion()
    {
        await using var kontext = StatistikWebAufbau.Umgebung();
        var (reiter, _) = await StatistikWebAufbau.ReiterAsync(kontext);

        await WaehlenAsync(reiter, StatistikAuswertungsart.Verbaende);

        reiter.FindAll(MANNSCHAFT).Should().NotBeEmpty();
        reiter.FindAll($"{ZEILEN} button").Should().BeEmpty();
    }

    private static Task WaehlenAsync(IRenderedComponent<StatistikReiter> reiter, StatistikAuswertungsart art)
    {
        var index = reiter.Instance.ViewModel.Auswertungen.ToList().FindIndex(a => a.Art == art);
        return reiter.AusloesenAsync(() => reiter.FindAll(AUSWERTUNGEN)[index], e => e.Click());
    }
}
