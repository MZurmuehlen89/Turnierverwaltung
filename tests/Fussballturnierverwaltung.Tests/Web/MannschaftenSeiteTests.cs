using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Web.Components.Seiten;
using Fussballturnierverwaltung.Web.Components.Shell;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#797 K2: Mannschaften im Browser – Zustände (lädt, leer, Filter ohne Treffer, kein Formular), Filter, Spalten,
/// Regler, Spielweise. Die Logik prüft <c>MannschaftenViewModelTests</c>; Optik prüft der Nutzer (K8).</summary>
public class MannschaftenSeiteTests
{
    private static readonly byte[] _png = [0x89, 0x50, 0x4E, 0x47, 1, 2, 3];

    // ── Zustände ───────────────────────────────────────────

    [Fact]
    public async Task Laedt_ZeigtPlatzhalterzeilenStattListe()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var vm = kontext.Services.GetRequiredService<MannschaftenViewModel>();
        vm.IstLadend = true;

        var seite = kontext.Render<MannschaftenSeite>(p => p.Add(s => s.ViewModel, vm));

        seite.FindAll(".platzhalter-zeile").Should().NotBeEmpty();
        seite.FindAll("[data-testid='Mannschaften.Liste']").Should().BeEmpty();
    }

    [Fact]
    public async Task Leer_ZeigtHinweisUndKeinFormular()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();

        var (seite, _) = await RendernAsync(kontext, mannschaften: false);

        seite.Find(".hinweis").TextContent.Should().Contain("Noch keine Mannschaften");
        seite.Find("[data-testid='Mannschaften.Formular'] .hinweis").TextContent
            .Should().Be("Mannschaft auswählen oder „Neu“ in der Befehlsleiste klicken.");
    }

    [Fact]
    public async Task FilterOhneTreffer_ZeigtDenLeertextDerListe()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await RendernAsync(kontext);

        await seite.AusloesenAsync("[data-testid='Mannschaften.Suche']", e => e.Input("Zzz"));

        seite.WaitForAssertion(() => seite.Find("[data-testid='Mannschaften.Liste'] .auswahlliste-leer").TextContent
            .Should().Be("Keine Mannschaft passt zu Suche und Filtern."));
    }

    // ── Liste ──────────────────────────────────────────────

    [Fact]
    public async Task Liste_HatDieSpaltenUndDasWappenUeberDenBildWeg()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await RendernAsync(kontext);

        seite.Find(".auswahlliste-kopf").TextContent.Should().Contain("Name").And.Contain("Kurz").And.Contain("Land")
            .And.Contain("Art").And.Contain("OFF").And.Contain("MIF").And.Contain("DEF").And.Contain("Gesamt");
        var zeile = seite.FindAll(".mannschaft-zeile").First(z => z.TextContent.Contains("Bayern"));
        zeile.QuerySelector("[data-testid='Mannschaften.ListeOffensiv']")!.TextContent.Should().Be("72");
        zeile.QuerySelector("[data-testid='Mannschaften.ListeGesamt']")!.TextContent.Should().Be("70,7");
        zeile.QuerySelector("img")!.GetAttribute("src").Should().StartWith("/bild/");
        seite.Markup.Should().NotContain("data:image", "Bilder laufen über /bild/{schlüssel} (K4)");
    }

    [Fact]
    public async Task Verbandsfilter_FolgtDemLand()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext);
        seite.Find("[data-testid='Mannschaften.FilterVerband']").QuerySelectorAll("option").Should().HaveCount(3, "alle + UEFA + CONMEBOL");

        await seite.InvokeAsync(() => vm.FilterLandOption = vm.LandFilterOptionen.Single(o => o.Anzeige == "Deutschland"));

        seite.WaitForAssertion(() => seite.Find("[data-testid='Mannschaften.FilterVerband']").QuerySelectorAll("option")
            .Select(o => o.TextContent).Should().Equal("— Alle —", "UEFA"));
        seite.FindAll("[data-testid='Mannschaften.ListeName']").Select(e => e.TextContent).Should().Equal("Bayern");
    }

    [Fact]
    public async Task RatingFilter_ReglerBlendetSchwaechereMannschaftenAus()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext);

        await seite.AusloesenAsync("[data-testid='Mannschaften.FilterRating']", e => e.Input("70"));

        seite.WaitForAssertion(() => seite.FindAll("[data-testid='Mannschaften.ListeName']").Select(e => e.TextContent)
            .Should().Equal("Bayern"));
        vm.FilterMinRating.Should().Be(70);
        seite.Find("[data-testid='Mannschaften.FilterRating.Wert']").TextContent.Should().Be("70");
    }

    // ── Formular ───────────────────────────────────────────

    [Fact]
    public async Task Auswahl_FuelltDasFormular_ArtIstNurImNeuModusAenderbar()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext);

        await seite.AusloesenAsync(() => seite.FindAll("[data-testid='Mannschaften.Liste'] [role='option']").First(o => o.TextContent.Contains("Bayern")), e => e.Click());

        seite.WaitForAssertion(() => seite.Find("[data-testid='Mannschaften.Name']").GetAttribute("value").Should().Be("Bayern"));
        seite.Find("[data-testid='Mannschaften.Art']").HasAttribute("disabled").Should().BeTrue();
        seite.Find("[data-testid='Mannschaften.Gesamt']").TextContent.Should().Be("70,7");

        await seite.InvokeAsync(() => vm.NeuCommand.Execute(null));

        seite.WaitForAssertion(() => seite.Find("[data-testid='Mannschaften.Art']").HasAttribute("disabled").Should().BeFalse());
    }

    [Fact]
    public async Task Regler_AendernDasRatingUndDenGesamtwert()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext);
        await seite.AusloesenAsync(() => seite.FindAll("[data-testid='Mannschaften.Liste'] [role='option']").First(o => o.TextContent.Contains("Bayern")), e => e.Click());
        seite.WaitForElement("[data-testid='Mannschaften.Offensiv']");

        await seite.AusloesenAsync("[data-testid='Mannschaften.Offensiv']", e => e.Input("75"));

        vm.OffensivRating.Should().Be(75);
        seite.WaitForAssertion(() => seite.Find("[data-testid='Mannschaften.Gesamt']").TextContent.Should().Be("71,7"));
        seite.Find("[data-testid='Mannschaften.Offensiv.Wert']").TextContent.Should().Be("75");
        vm.SpeichernCommand.CanExecute(null).Should().BeTrue();
    }

    [Fact]
    public async Task LeererName_MarkiertDasFeld_UndSperrtSpeichern()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext);
        await seite.AusloesenAsync(() => seite.FindAll("[data-testid='Mannschaften.Liste'] [role='option']").First(o => o.TextContent.Contains("Bayern")), e => e.Click());

        await seite.AusloesenAsync("[data-testid='Mannschaften.Name']", e => e.Input(""));

        seite.WaitForAssertion(() =>
        {
            var name = seite.Find("[data-testid='Mannschaften.Name']");
            name.GetAttribute("aria-invalid").Should().Be("true");
            seite.Find("#" + name.GetAttribute("aria-describedby")).TextContent.Should().Be("Mannschaftsname darf nicht leer sein.");
        });
        vm.SpeichernCommand.CanExecute(null).Should().BeFalse();
    }

    // ── Spielweise ─────────────────────────────────────────

    [Fact]
    public async Task Spielweise_UebernehmenErscheintNurBeiAbweichung_UndWaehltDenVorschlag()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext);

        await seite.AusloesenAsync(() => seite.FindAll("[data-testid='Mannschaften.Liste'] [role='option']").First(o => o.TextContent.Contains("Bayern")), e => e.Click());
        seite.WaitForElement("[data-testid='Mannschaften.SpielweiseVorschlag']");
        seite.FindAll("[data-testid='Mannschaften.VorschlagUebernehmen']").Should().BeEmpty("72/70 entspricht ausgeglichen");

        await seite.AusloesenAsync(() => seite.FindAll("[data-testid='Mannschaften.Liste'] [role='option']").First(o => o.TextContent.Contains("Santos")), e => e.Click());

        seite.WaitForAssertion(() => seite.FindAll("[data-testid='Mannschaften.VorschlagUebernehmen']").Should().ContainSingle());
        seite.Find("[data-testid='Mannschaften.SpielweiseVorschlag']").TextContent.Should().Be("Vorschlag aus den Ratings: sehr offensiv");

        await seite.AusloesenAsync("[data-testid='Mannschaften.VorschlagUebernehmen']", e => e.Click());

        seite.WaitForAssertion(() => seite.FindAll("[data-testid='Mannschaften.VorschlagUebernehmen']").Should().BeEmpty());
        vm.Spielweise.Grundausrichtung.Should().Be(Grundausrichtung.SehrOffensiv);
        seite.Find("[data-testid='Mannschaften.Grundausrichtung.SehrOffensiv']").GetAttribute("aria-checked").Should().Be("true");
        seite.Find("[data-testid='Mannschaften.Grundausrichtung.SehrOffensiv'] svg").Should().NotBeNull("Spielfeld-Symbol");
    }

    [Fact]
    public async Task Spielweise_KnopfgruppenWaehlenUndZeigenErklaerung()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext);
        await seite.AusloesenAsync(() => seite.FindAll("[data-testid='Mannschaften.Liste'] [role='option']").First(o => o.TextContent.Contains("Bayern")), e => e.Click());
        seite.WaitForElement("[data-testid='Mannschaften.Kondition']");
        seite.Find("[role='radiogroup'][data-testid='Mannschaften.Kondition']").GetAttribute("aria-label").Should().Be("Kondition");

        await seite.AusloesenAsync("[data-testid='Mannschaften.Kondition.Stark']", e => e.Click());
        await seite.AusloesenAsync("[data-testid='Mannschaften.Flexibilitaet.Starr']", e => e.Click());
        await seite.AusloesenAsync("[data-testid='Mannschaften.Nervenstaerke.Schwach']", e => e.Click());
        await seite.AusloesenAsync("[data-testid='Mannschaften.Grundausrichtung.SehrDefensiv']", e => e.Click());

        vm.Spielweise.Kondition.Should().Be(Kondition.Stark);
        vm.Spielweise.Flexibilitaet.Should().Be(Flexibilitaet.Starr);
        vm.Spielweise.Nervenstaerke.Should().Be(Nervenstaerke.Schwach);
        vm.Spielweise.Grundausrichtung.Should().Be(Grundausrichtung.SehrDefensiv);
        seite.WaitForAssertion(() =>
        {
            seite.Find("[data-testid='Mannschaften.Kondition.Stark']").GetAttribute("aria-checked").Should().Be("true");
            seite.Find("[data-testid='Mannschaften.Kondition.Normal']").GetAttribute("aria-checked").Should().Be("false");
            seite.Find("[data-testid='Mannschaften.KonditionErklaerung']").TextContent.Should().Contain("Ermüdet später");
            seite.Find("[data-testid='Mannschaften.FlexibilitaetErklaerung']").TextContent.Should().Contain("Hält an der Grundausrichtung fest");
        });
        vm.IsDirty.Should().BeTrue("die Wahl ist eine Änderung");
    }

    // ── Menü ───────────────────────────────────────────────

    [Fact]
    public async Task Menue_OeffnetDieSeiteImRahmen()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var main = kontext.Services.GetRequiredService<MainViewModel>();
        var rahmen = kontext.Render<Rahmen>(p => p.Add(r => r.ViewModel, main));

        await rahmen.AusloesenAsync("[data-testid='Navigation.Mannschaften']", e => e.Click());

        rahmen.WaitForAssertion(() => rahmen.FindComponents<MannschaftenSeite>().Should().ContainSingle());
    }

    private static async Task<(IRenderedComponent<MannschaftenSeite> Seite, MannschaftenViewModel ViewModel)> RendernAsync(
        BunitContext kontext, bool mannschaften = true)
    {
        var ctx = kontext.Services.GetRequiredService<TurnierverwaltungDbContext>();
        var uefa = new Verband { Name = "UEFA", Kurzname = "UEFA" };
        var conmebol = new Verband { Name = "CONMEBOL", Kurzname = "CONMEBOL" };
        var deutschland = new Land { Name = "Deutschland", Kurzname = "D", FifaCode = "GER", Kontinent = Kontinent.Europa, Verband = uefa };
        var brasilien = new Land { Name = "Brasilien", Kurzname = "BRA", FifaCode = "BRA", Kontinent = Kontinent.Suedamerika, Verband = conmebol };
        ctx.Laender.AddRange(deutschland, brasilien);
        if (mannschaften)
            ctx.Mannschaften.AddRange(
                new Mannschaft
                {
                    Name = "Bayern", Kurzname = "FCB", Land = deutschland, Mannschaftsart = Mannschaftsart.Verein,
                    OffensivRating = 72, MittelfeldRating = 70, DefensivRating = 70, Heimstaerke = 70, Auswaertsstaerke = 65,
                    Wappen = _png
                },
                new Mannschaft
                {
                    Name = "Santos", Kurzname = "SAN", Land = brasilien, Mannschaftsart = Mannschaftsart.Verein,
                    OffensivRating = 90, MittelfeldRating = 55, DefensivRating = 60, Heimstaerke = 70, Auswaertsstaerke = 65
                });
        await ctx.SaveChangesAsync();
        var vm = kontext.Services.GetRequiredService<MannschaftenViewModel>();
        await vm.AktivierenAsync();
        return (kontext.Render<MannschaftenSeite>(p => p.Add(s => s.ViewModel, vm)), vm);
    }
}
