using Bunit;
using CommunityToolkit.Mvvm.Input;
using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turnierbaum;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Tests.Praesentation;
using Fussballturnierverwaltung.Web.Components.Seiten.Turnierdurchfuehrung;
using Fussballturnierverwaltung.Web.Components.Shell;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#804 K1, K2, K4 bis K7 und K9: Turnierbaum im Web. Die Positionen rechnet das ViewModel (ViewModel-Tests),
/// die gemessenen Kartenmitten prüft Playwright.</summary>
public class TurnierbaumAnsichtTests
{
    private const string KARTEN = "[data-testid='TurnierBaum.Karte']";
    private const string LINKE_SPALTE = "[data-testid='TurnierBaum.LinkeSpalteName']";
    private const string WEITER = "[data-testid='TurnierBaum.NaechsteRunde']";
    private const string ZURUECK = "[data-testid='TurnierBaum.VorherigeRunde']";
    private const string SIEGER = "[data-testid='Turnierbaum.Turniersieger']";

    [Fact]
    public async Task ZeigtZweiRundenMitKartenUndLinien_SiegerStehtFett()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var seite = await BaumAsync(kontext, halbfinaleGespielt: true);

        seite.FindAll(KARTEN).Should().HaveCount(3);
        seite.Find(LINKE_SPALTE).TextContent.Should().Be("Halbfinale");
        seite.FindAll("[data-testid='TurnierBaum.KarteHeim']").Select(e => e.TextContent)
            .Should().Equal("Team 1", "Team 3", "Sieger HF 1");
        seite.FindAll(".baum-name.sieger").Select(e => e.TextContent).Should().Equal("Team 1", "Team 3");
        seite.FindAll("[data-testid='TurnierBaum.KarteHeimTore']")[0].TextContent.Should().Be("2");
        seite.FindAll("svg.baum-linien line").Should().NotBeEmpty();
        seite.Find(KARTEN).GetAttribute("aria-label").Should().Be("Team 1 gegen Team 2, 2:0");
    }

    [Fact]
    public async Task Blaettern_AnDenEndenFehltDerKnopf()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var seite = await BaumAsync(kontext, dreiRunden: true);

        seite.FindAll(ZURUECK).Should().BeEmpty("vor der ersten Runde gibt es nichts");
        await seite.AusloesenAsync(WEITER, e => e.Click());

        seite.WaitForAssertion(() => seite.Find(LINKE_SPALTE).TextContent.Should().Be("Halbfinale"));
        seite.FindAll(WEITER).Should().BeEmpty();
        seite.FindAll(ZURUECK).Should().ContainSingle();
    }

    [Fact]
    public async Task Siegerfeld_OffenOhneName_NachDemFinaleMitName()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var seite = await BaumAsync(kontext, halbfinaleGespielt: true);

        seite.Find("[data-testid='TurnierBaum.Siegerfeld']").TextContent.Should().Contain("Turniersieger noch offen");
        seite.FindAll(SIEGER).Should().BeEmpty();

        ErgebnisEintragen(kontext, finale: true);
        await seite.InvokeAsync(() => seite.Instance.ViewModel.AktualisiereFokusRundeAsync(null));

        seite.WaitForAssertion(() => seite.Find(SIEGER).TextContent.Should().Be("Team 1"));
    }

    [Fact]
    public async Task OffenesHalbfinale_ZeigtPlatzhalterUndKeinErgebnis()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var seite = await BaumAsync(kontext, halbfinaleGespielt: false);

        seite.FindAll("[data-testid='TurnierBaum.KarteHeim']")[2].TextContent.Should().Be("Sieger HF 1");
        seite.Find(KARTEN).GetAttribute("aria-label").Should().EndWith("noch kein Ergebnis");
    }

    [Fact]
    public async Task OhneBaum_ZeigtNichtsVomBaum()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var vm = kontext.Services.GetRequiredService<TurnierBaumViewModel>();
        Anlegen(kontext, ctx => ViewModelTestdaten.Turnier(ctx));
        await vm.InstanzSetzenAsync(Instanz(kontext));

        var seite = kontext.Render<TurnierbaumAnsicht>(p => p.Add(s => s.ViewModel, vm));

        seite.FindAll(KARTEN).Should().BeEmpty();
        seite.FindAll(LINKE_SPALTE).Should().BeEmpty();
    }

    [Fact]
    public async Task Ladefehler_StehtAlsMeldungDa()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var seite = await BaumAsync(kontext);

        await seite.InvokeAsync(() => seite.Instance.ViewModel.Fehlermeldung = "Datenbank weg");

        seite.WaitForAssertion(() => seite.Find("[data-testid='TurnierBaum.Fehler']").TextContent.Should().Be("Datenbank weg"));
    }

    [Fact]
    public async Task Gesamtuebersicht_ZeigtDenGanzenBaum_RundenweiseFuehrtZurueck()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var seite = await BaumAsync(kontext, dreiRunden: true);

        await seite.AusloesenAsync("[data-testid='TurnierBaum.Gesamtuebersicht']", e => e.Click());

        seite.WaitForAssertion(() => seite.FindAll(KARTEN).Should().HaveCount(7));
        seite.FindAll(".baum-gesamt-beschriftung").Select(e => e.TextContent)
            .Should().BeEquivalentTo("Finale", "Viertelfinale", "Viertelfinale", "Halbfinale", "Halbfinale");
        seite.FindAll("svg.baum-gesamt-linien polyline").Should().NotBeEmpty();
        seite.Find(".baum-gesamt-sieger").Should().NotBeNull();

        await seite.AusloesenAsync("[data-testid='TurnierBaum.Rundenweise']", e => e.Click());

        seite.WaitForAssertion(() => seite.FindAll(LINKE_SPALTE).Should().ContainSingle());
    }

    [Fact]
    public async Task Gesamtuebersicht_PasstNachDerGemeldetenFenstergroesseEin()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var seite = await BaumAsync(kontext);
        await seite.AusloesenAsync("[data-testid='TurnierBaum.Gesamtuebersicht']", e => e.Click());
        var gesamt = seite.FindComponent<GesamtbaumAnsicht>();

        await gesamt.InvokeAsync(() => gesamt.Instance.FensterGroesse(345, 600));

        // Breite 690 → Zoom 0,5; die Zeilen wachsen auf das Dreifache.
        kontext.JSInterop.VerifyInvoke("turnierverwaltung.baumEinpassen").Arguments[1].Should().Be(0.5);
    }

    /// <summary>K5: Ein anderes Turnier passt sich neu ein, auch wenn sein Baum gleich groß ist.</summary>
    [Fact]
    public async Task Gesamtuebersicht_PasstNachEinemTurnierwechselNeuEin()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var seite = await BaumAsync(kontext);
        await seite.AusloesenAsync("[data-testid='TurnierBaum.Gesamtuebersicht']", e => e.Click());
        var gesamt = seite.FindComponent<GesamtbaumAnsicht>();
        await gesamt.InvokeAsync(() => gesamt.Instance.FensterGroesse(345, 600));

        Anlegen(kontext, ctx => TurnierMitBaum(ctx, dreiRunden: false));
        using var scope = kontext.Services.CreateScope();
        var zweites = scope.ServiceProvider.GetRequiredService<TurnierverwaltungDbContext>()
            .TurnierInstanzen.Include(i => i.Runden).OrderBy(i => i.Id).Last();
        await seite.InvokeAsync(() => seite.Instance.ViewModel.InstanzSetzenAsync(zweites));

        seite.WaitForAssertion(() =>
            kontext.JSInterop.Invocations["turnierverwaltung.baumEinpassen"].Should().HaveCount(2));
    }

    [Fact]
    public async Task KlickAufEineKarte_VerlaesstDieGesamtuebersicht()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var seite = await BaumAsync(kontext);
        await seite.AusloesenAsync("[data-testid='TurnierBaum.Gesamtuebersicht']", e => e.Click());

        await seite.AusloesenAsync(() => seite.FindAll(KARTEN)[0], e => e.Click());

        seite.WaitForAssertion(() => seite.Instance.ViewModel.IstGesamtansicht.Should().BeFalse());
    }

    [Fact]
    public async Task Rechtsklick_ZeigtDasKartenmenueMitImSpielplanZeigen()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var seite = await BaumAsync(kontext);

        await seite.AusloesenAsync(() => seite.FindAll(KARTEN)[0], e => e.ContextMenu());

        seite.WaitForAssertion(() => seite.FindAll("[data-testid='TurnierBaum.Menue'] [role='menuitem']")
            .Select(e => e.TextContent.Trim())
            .Should().Equal("Im Spielplan zeigen", "Ausführlich simulieren …", "Spielverlauf ansehen (noch kein Ergebnis)",
                "Alle Spiele von Team 1", "Statistik von Team 1", "Alle Spiele von Team 2", "Statistik von Team 2"));
    }

    /// <summary>#806 K6: Die Karte meldet der Seite genau diese Mannschaft.</summary>
    [Fact]
    public async Task Kartenmenue_StatistikVon_MeldetGenauDieseMannschaft()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var seite = await BaumAsync(kontext);
        int? angefordert = null;
        seite.Instance.Seite!.MannschaftsStatistikAngefordert += (_, id) => angefordert = id;
        await seite.AusloesenAsync(() => seite.FindAll(KARTEN)[0], e => e.ContextMenu());

        await seite.AusloesenAsync(() => seite.FindAll("[data-testid='TurnierBaum.Menue'] [role='menuitem']")
            .Single(e => e.TextContent.Trim() == "Statistik von Team 2"), e => e.Click());

        using var scope = kontext.Services.CreateScope();
        var team2 = scope.ServiceProvider.GetRequiredService<TurnierverwaltungDbContext>()
            .Mannschaften.Single(m => m.Name == "Team 2").Id;
        seite.WaitForAssertion(() => angefordert.Should().Be(team2));
    }

    [Theory]
    [InlineData("ContextMenu", false)]
    [InlineData("F10", true)]
    public async Task MenuetasteUndUmschaltF10_OeffnenDasMenue(string taste, bool umschalt)
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var seite = await BaumAsync(kontext);

        await seite.AusloesenAsync(() => seite.FindAll(KARTEN)[0],
            e => e.KeyDown(new KeyboardEventArgs { Key = taste, ShiftKey = umschalt }));

        seite.WaitForAssertion(() => seite.FindAll("[data-testid='TurnierBaum.Menue']").Should().ContainSingle());
    }

    /// <summary>K6: Bei Hin- und Rückspiel sind beide Spiele getrennt wählbar, als zwei beschriftete Abschnitte.</summary>
    [Fact]
    public async Task Menue_MitUnterpunkten_ZeigtBeschrifteteAbschnitte()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        static MenueEintrag Zeigen() => new("Im Spielplan zeigen", Befehl: new RelayCommand(() => { }));
        var ort = new KontextMenueOrt(
            [new("Hinspiel") { Unterpunkte = [Zeigen()] }, new("Rückspiel") { Unterpunkte = [Zeigen()] }], 1, 1);

        var menue = kontext.Render<KontextMenue>(p => p.Add(m => m.Ort, ort));

        menue.FindAll(".kontext-abschnitt").Select(e => e.TextContent).Should().Equal("Hinspiel", "Rückspiel");
        menue.FindAll("[role='menuitem']").Select(e => e.GetAttribute("aria-label"))
            .Should().Equal("Hinspiel: Im Spielplan zeigen", "Rückspiel: Im Spielplan zeigen");
    }

    /// <summary>Ein Tipp auf eine Karte ohne Spiel darf schmale Fenster nicht zur Spielliste schalten.</summary>
    [Fact]
    public async Task KarteOhneRunde_MeldetNichtImSpielplanGewaehlt()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var gemeldet = 0;
        var seite = await BaumAsync(kontext, dreiRunden: true, imSpielplan: () => gemeldet++);

        // Links das Viertelfinale ohne Spiele, rechts das ausgeloste Halbfinale
        await seite.AusloesenAsync(() => seite.FindAll(KARTEN)[0], e => e.Click());
        gemeldet.Should().Be(0);
        await seite.AusloesenAsync(() => seite.FindAll(KARTEN)[^1], e => e.Click());
        seite.WaitForAssertion(() => gemeldet.Should().Be(1));
    }

    /// <summary>K1: Beschriftung, Datum und bei Hin- und Rückspiel die Einzelergebnisse stehen auf der Karte.</summary>
    [Fact]
    public async Task Karte_HinUndRueckspiel_ZeigtBeschriftungDatumUndEinzelergebnisse()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var paarung = new BracketKnotenAnzeige
        {
            HeimName = "Team 1", AuswaertsName = "Team 2", HatErgebnis = true, HeimScore = "4", AuswaertsScore = "2",
            ErgebnisDetail = "n.V.", Label = "HF 1", Datum = "Sa, 10.04.27", PaarungsText = "Hin 1:0 · Rück 3:2"
        };

        var karte = kontext.Render<BaumKarte>(p => p.Add(k => k.Karte, paarung));

        karte.Find(".baum-label").TextContent.Should().Be("HF 1");
        karte.Find(".baum-datum").TextContent.Should().Be("Sa, 10.04.27");
        karte.Find("[data-testid='TurnierBaum.KarteDetail']").TextContent.Should().Be("n.V.");
        karte.Find(".baum-paarungstext").TextContent.Should().Be("Hin 1:0 · Rück 3:2");
    }

    /// <summary>K2: Ein Freilos zeigt „–“ und hat kein Menü.</summary>
    [Fact]
    public async Task Karte_Freilos_ZeigtStrichOhneMenue()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var gemeldet = 0;

        var karte = kontext.Render<BaumKarte>(p => p.Add(k => k.Karte, new BracketKnotenAnzeige { IstFreilos = true })
            .Add(k => k.MenueAngefordert, _ => gemeldet++));
        await karte.AusloesenAsync("button", e => e.ContextMenu());

        karte.Find(".baum-freilos").TextContent.Should().Be("–");
        karte.Find("button").GetAttribute("aria-label").Should().Be("Freilos");
        karte.Find("button").HasAttribute("data-menue").Should().BeFalse();
        gemeldet.Should().Be(0);
    }

    /// <summary>K2: Ein Turnier mit nur dem Finale zeigt eine Spalte ohne Linien und ohne Blättern.</summary>
    [Fact]
    public async Task NurEineRunde_ZeigtEineSpalteOhneBlaettern()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var seite = await BaumAsync(kontext, nurFinale: true);

        seite.FindAll(KARTEN).Should().ContainSingle();
        seite.Find(LINKE_SPALTE).TextContent.Should().Be("Finale");
        seite.FindAll("[data-testid='TurnierBaum.RechteSpalteName'], svg.baum-linien").Should().BeEmpty();
        seite.FindAll($"{ZURUECK}, {WEITER}").Should().BeEmpty();
    }

    [Fact]
    public async Task KeinTurnier_ZeigtNichtsVomBaum()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var vm = kontext.Services.GetRequiredService<SpielplanUndBaumViewModel>();

        var seite = kontext.Render<TurnierbaumAnsicht>(p => p.Add(s => s.ViewModel, vm.TurnierBaumVm).Add(s => s.Seite, vm));

        seite.Markup.Trim().Should().BeEmpty();
    }

    // ── Aufbau ──────────────────────────────────────────────────────────────

    private static async Task<IRenderedComponent<TurnierbaumAnsicht>> BaumAsync(
        BunitContext kontext, bool halbfinaleGespielt = false, bool dreiRunden = false, Action? imSpielplan = null,
        bool nurFinale = false)
    {
        Anlegen(kontext, ctx =>
        {
            if (nurFinale) TurnierNurMitFinale(ctx);
            else TurnierMitBaum(ctx, dreiRunden);
        });
        if (halbfinaleGespielt) ErgebnisEintragen(kontext, finale: false);
        var vm = kontext.Services.GetRequiredService<SpielplanUndBaumViewModel>();
        await vm.TurnierBaumVm.InstanzSetzenAsync(Instanz(kontext));
        return kontext.Render<TurnierbaumAnsicht>(p => p.Add(s => s.ViewModel, vm.TurnierBaumVm).Add(s => s.Seite, vm)
            .Add(s => s.ImSpielplanGewaehlt, () => imSpielplan?.Invoke()));
    }

    private static TurnierInstanz Instanz(BunitContext kontext)
    {
        var scope = kontext.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<TurnierverwaltungDbContext>()
            .TurnierInstanzen.Include(i => i.Runden).Single();
    }

    private static void Anlegen(BunitContext kontext, Action<TurnierverwaltungDbContext> anlegen)
    {
        using var scope = kontext.Services.CreateScope();
        var daten = scope.ServiceProvider.GetRequiredService<TurnierverwaltungDbContext>();
        anlegen(daten);
        daten.SaveChanges();
    }

    /// <summary>Team 1–2 und 3–4 im Halbfinale, das Finale mit Platzhaltern; mit <paramref name="dreiRunden"/> davor ein
    /// Viertelfinale ohne Spiele.</summary>
    private static void TurnierMitBaum(TurnierverwaltungDbContext ctx, bool dreiRunden)
    {
        var verband = new Verband { Name = "Verband", Kurzname = "V" };
        var land = new Land { Name = "Land", Kurzname = "L", FifaCode = "LAN", Verband = verband };
        var teams = Enumerable.Range(1, 4).Select(i => new Mannschaft { Name = $"Team {i}", Land = land }).ToList();
        ctx.Mannschaften.AddRange(teams);

        var turnier = ViewModelTestdaten.Turnier(ctx);
        int ersteEbene = dreiRunden ? 2 : 1;
        if (dreiRunden)
            turnier.Runden.Add(new TurnierRunde { Name = "Viertelfinale", Reihenfolge = 1, Rundenart = Rundenart.KoRunde });
        var halbfinale = new TurnierRunde { Name = "Halbfinale", Reihenfolge = ersteEbene, Rundenart = Rundenart.KoRunde };
        var finale = new TurnierRunde { Name = "Finale", Reihenfolge = ersteEbene + 1, Rundenart = Rundenart.KoRunde };
        turnier.Runden.Add(halbfinale);
        turnier.Runden.Add(finale);

        var baum = new TurnierBaum { TurnierInstanz = turnier };
        var links = Knoten(baum, halbfinale, ersteEbene, teams[0], teams[1], 1);
        var rechts = Knoten(baum, halbfinale, ersteEbene, teams[2], teams[3], 2);
        var spitze = Knoten(baum, finale, ersteEbene + 1, null, null, 3);
        spitze.LinkerKindKnoten = links;
        spitze.RechterKindKnoten = rechts;
        if (dreiRunden)
            for (int i = 0; i < 4; i++)
                baum.Knoten.Add(new TurnierBaumKnoten { Runde = 1 });
        ctx.TurnierBaeume.Add(baum);
    }

    private static void TurnierNurMitFinale(TurnierverwaltungDbContext ctx)
    {
        var turnier = ViewModelTestdaten.Turnier(ctx);
        var finale = new TurnierRunde { Name = "Finale", Reihenfolge = 1, Rundenart = Rundenart.KoRunde };
        turnier.Runden.Add(finale);
        var baum = new TurnierBaum { TurnierInstanz = turnier };
        Knoten(baum, finale, 1, null, null, 1);
        ctx.TurnierBaeume.Add(baum);
    }

#pragma warning disable S107 // Testbaustein: die Felder eines Knotens samt Spiel
    private static TurnierBaumKnoten Knoten(TurnierBaum baum, TurnierRunde runde, int ebene, Mannschaft? heim,
        Mannschaft? auswaerts, int nummer)
#pragma warning restore S107
    {
        var spiel = new Spiel
        {
            TurnierRunde = runde, Spielnummer = nummer, HeimMannschaft = heim, AuswaertsMannschaft = auswaerts,
            HeimPlatzhalterName = heim is null ? "Sieger HF 1" : null,
            AuswaertsPlatzhalterName = auswaerts is null ? "Sieger HF 2" : null
        };
        var knoten = new TurnierBaumKnoten { Runde = ebene, Spiel = spiel };
        baum.Knoten.Add(knoten);
        return knoten;
    }

    private static void ErgebnisEintragen(BunitContext kontext, bool finale) => Anlegen(kontext, ctx =>
    {
        var spiele = ctx.Spiele.Include(s => s.TurnierRunde)
            .Where(s => s.TurnierRunde.Name == (finale ? "Finale" : "Halbfinale")).ToList();
        foreach (var spiel in spiele)
        {
            if (finale)
            {
                spiel.HeimMannschaft = ctx.Mannschaften.Single(m => m.Name == "Team 1");
                spiel.AuswaertsMannschaft = ctx.Mannschaften.Single(m => m.Name == "Team 3");
            }
            spiel.Status = SpielStatus.Abgeschlossen;
            ctx.SpielErgebnisse.Add(new SpielErgebnis
            {
                Spiel = spiel, HeimToreRegulaer = 2, AuswaertsToreRegulaer = 0,
                EntscheidungArt = EntscheidungArt.RegulaereSpielzeit,
                SiegerMannschaftId = spiel.HeimMannschaftId ?? spiel.HeimMannschaft!.Id
            });
        }
    });
}
