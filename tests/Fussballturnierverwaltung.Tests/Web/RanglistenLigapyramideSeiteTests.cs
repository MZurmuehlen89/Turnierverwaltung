using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Ranglisten;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Web.Components.Seiten;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#798 K4: die Ligapyramide der Ranglisten-Seite – aufklappbarer Abschnitt mit Kopfzusammenfassung, Profigrenze,
/// Pokalsieger, Abschnittstabelle, Feldfehler (<c>aria-describedby</c>) und Meldungen. Die Regeln prüft
/// <c>RanglistenViewModelTests</c>; hier zählt die Verdrahtung.</summary>
public class RanglistenLigapyramideSeiteTests
{
    private const string KOPF = "[data-testid='Ranglisten.LigapyramideKopf']";
    private const string NAME = "[data-testid='Ranglisten.AbschnittName']";
    private const string BIS = "[data-testid='Ranglisten.AbschnittBisPlatz']";

    // ── Aufklappen ─────────────────────────────────────────

    [Fact]
    public async Task Zugeklappt_ZeigtNurDieZusammenfassung_Klick_KlapptAuf()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await RendernAsync(kontext);

        seite.Find(KOPF).GetAttribute("aria-expanded").Should().Be("false");
        seite.Find("[data-testid='Ranglisten.LigapyramideZusammenfassung']").TextContent
            .Should().Be("2 Abschnitte · Profigrenze Spielklasse 2 · Pokalsieger Alpha");
        seite.FindAll("[data-testid='Ranglisten.Profigrenze']").Should().BeEmpty();

        await seite.AusloesenAsync(KOPF, e => e.Click());

        seite.Find(KOPF).GetAttribute("aria-expanded").Should().Be("true");
        seite.Find("[data-testid='Ranglisten.Profigrenze']").GetAttribute("value").Should().Be("2");
        seite.FindAll(NAME).Select(e => e.GetAttribute("value")).Should().Equal("Obere Gruppe", "Untere Gruppe");
        seite.FindAll(BIS).Select(e => e.GetAttribute("value")).Should().Equal("3", "5");
        seite.FindAll("[data-testid='Ranglisten.AbschnittVonPlatz']").Select(e => e.TextContent).Should().Equal("1", "4");
        seite.Find("[data-testid='Ranglisten.Pokalsieger']").GetAttribute("value").Should().Be("Alpha");
    }

    [Fact]
    public async Task LaenderRangliste_HatKeineLigapyramide()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext);
        seite.FindAll("[data-testid='Ranglisten.Ligapyramide']").Should().HaveCount(1);

        await seite.InvokeAsync(() => vm.NeuCommand.Execute(null));
        await seite.AusloesenAsync("[data-testid='Ranglisten.Art']", e => e.Change("1"));

        seite.WaitForAssertion(() => seite.FindAll("[data-testid='Ranglisten.Ligapyramide']").Should().BeEmpty());
    }

    // ── Profigrenze ────────────────────────────────────────

    [Fact]
    public async Task Profigrenze_LeerHeisstKeine_ZahlWirdUebernommen()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext);
        await seite.AusloesenAsync(KOPF, e => e.Click());

        await seite.AusloesenAsync("[data-testid='Ranglisten.Profigrenze']", e => e.Input(""));
        vm.Ligapyramide.ProfigrenzeOderNull().Should().BeNull();
        await seite.AusloesenAsync("[data-testid='Ranglisten.Profigrenze']", e => e.Input("3"));

        vm.Ligapyramide.ProfigrenzeOderNull().Should().Be(3);
        vm.IsDirty.Should().BeTrue();
    }

    // ── Pokalsieger ────────────────────────────────────────

    [Fact]
    public async Task Pokalsieger_SetzenPerSuchbox_UndEntfernen()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext);
        await seite.AusloesenAsync(KOPF, e => e.Click());

        await seite.AusloesenAsync("[data-testid='Ranglisten.Pokalsieger']", e => e.Input("Beta"));
        await seite.AusloesenAsync("[data-testid='Ranglisten.Pokalsieger']", e => e.KeyDown(new KeyboardEventArgs { Key = "Enter" }));

        seite.WaitForAssertion(() => seite.Find("[data-testid='Ranglisten.LigapyramideZusammenfassung']").TextContent
            .Should().EndWith("Pokalsieger Beta"));

        await seite.AusloesenAsync("[data-testid='Ranglisten.PokalsiegerEntfernen']", e => e.Click());

        seite.WaitForAssertion(() => vm.Ligapyramide.PokalsiegerId.Should().BeNull());
        seite.Find("[data-testid='Ranglisten.LigapyramideZusammenfassung']").TextContent.Should().NotContain("Pokalsieger");
        seite.Find("[data-testid='Ranglisten.PokalsiegerEntfernen']").HasAttribute("disabled").Should().BeTrue();
    }

    // ── Abschnitte ─────────────────────────────────────────

    [Fact]
    public async Task AbschnittHinzufuegenUndEntfernen()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext);
        await seite.AusloesenAsync(KOPF, e => e.Click());

        await seite.AusloesenAsync("[data-testid='Ranglisten.AbschnittHinzufuegen']", e => e.Click());

        seite.WaitForAssertion(() => seite.FindAll("[data-testid='Ranglisten.AbschnittZeile']").Should().HaveCount(3));
        vm.IsDirty.Should().BeTrue();
        seite.FindAll("[data-testid='Ranglisten.AbschnittVonPlatz']")[^1].TextContent.Should().Be("6");

        await seite.AusloesenAsync(() => seite.FindAll("[data-testid='Ranglisten.AbschnittEntfernen']")[0], e => e.Click());

        seite.WaitForAssertion(() => seite.FindAll("[data-testid='Ranglisten.AbschnittZeile']").Should().HaveCount(2));
    }

    [Fact]
    public async Task Abschnittsfelder_HabenEindeutigeIds()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await RendernAsync(kontext);
        await seite.AusloesenAsync(KOPF, e => e.Click());

        var ids = seite.FindAll("[data-testid='Ranglisten.AbschnittZeile'] input").Select(e => e.Id).ToList();

        ids.Should().OnlyHaveUniqueItems().And.HaveCount(6);
        seite.FindAll("[data-testid='Ranglisten.AbschnittZeile'] label.nur-vorlesen").Should().HaveCount(6);
    }

    // ── Fehler und Hinweis ─────────────────────────────────

    [Fact]
    public async Task FehlenderName_MarkiertDasFeld_ZeigtDieMeldung_UndSperrtSpeichern()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext);
        await seite.AusloesenAsync(KOPF, e => e.Click());
        await seite.AusloesenAsync("[data-testid='Ranglisten.Name']", e => e.Input("Testliste neu"));

        await seite.AusloesenAsync(() => seite.FindAll(NAME)[0], e => e.Input(""));

        var feld = seite.FindAll(NAME)[0];
        feld.GetAttribute("aria-invalid").Should().Be("true");
        seite.Find("#" + feld.GetAttribute("aria-describedby")).TextContent.Should().Be("Abschnitt 1: Name fehlt.");
        seite.FindAll(NAME)[1].HasAttribute("aria-invalid").Should().BeFalse();
        seite.Find("[data-testid='Ranglisten.Meldungen']").TextContent.Should().Contain("Abschnitt 1: Name fehlt.");
        vm.SpeichernCommand.CanExecute(null).Should().BeFalse();

        await seite.AusloesenAsync(() => seite.FindAll(NAME)[0], e => e.Input("Obere Gruppe"));

        seite.WaitForAssertion(() => seite.FindAll("[data-testid='Ranglisten.Meldungen']").Should().BeEmpty());
        vm.SpeichernCommand.CanExecute(null).Should().BeTrue();
    }

    [Fact]
    public async Task BisPlatzNichtAufsteigend_MarkiertDasFeldDerZeile()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await RendernAsync(kontext);
        await seite.AusloesenAsync(KOPF, e => e.Click());

        await seite.AusloesenAsync(() => seite.FindAll(BIS)[1], e => e.Input("2"));

        var feld = seite.FindAll(BIS)[1];
        feld.GetAttribute("aria-invalid").Should().Be("true");
        seite.Find("#" + feld.GetAttribute("aria-describedby")).TextContent.Should().Contain("größer sein als beim Abschnitt davor");
        seite.FindAll(BIS)[0].HasAttribute("aria-invalid").Should().BeFalse();
    }

    [Fact]
    public async Task Ueberhang_ZeigtDenHinweis_OhneZuSperren()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext);
        await seite.AusloesenAsync(KOPF, e => e.Click());
        seite.FindAll("[data-testid='Ranglisten.Hinweis']").Should().BeEmpty();

        await seite.AusloesenAsync(() => seite.FindAll(BIS)[1], e => e.Input("7"));

        seite.Find("[data-testid='Ranglisten.Hinweis']").TextContent
            .Should().Be("Der letzte Abschnitt reicht bis Platz 7, die Rangliste hat 5 Einträge.");
        vm.Ligapyramide.Fehler.Should().BeEmpty();
    }

    // ── Hilfen ─────────────────────────────────────────────

    private static async Task<(IRenderedComponent<RanglistenSeite> Seite, RanglistenViewModel ViewModel)> RendernAsync(BunitContext kontext)
    {
        var ctx = kontext.Services.GetRequiredService<TurnierverwaltungDbContext>();
        var land = new Land { Name = "Testland", Kurzname = "TL", FifaCode = "TST", Kontinent = Kontinent.Europa, Verband = new Verband { Name = "UEFA", Kurzname = "UEFA" } };
        var vereine = new[] { "Alpha", "Beta", "Gamma", "Delta", "Epsilon" }.Select(n => new Mannschaft
        {
            Name = n, Kurzname = n[..3].ToUpperInvariant(), Land = land, Mannschaftsart = Mannschaftsart.Verein,
            OffensivRating = 70, MittelfeldRating = 70, DefensivRating = 70, Heimstaerke = 70, Auswaertsstaerke = 65
        }).ToList();
        ctx.Mannschaften.AddRange(vereine);
        var rangliste = new Rangliste
        {
            Name = "Testliste", Datum = new DateOnly(2026, 12, 1), Quelle = "test", Art = RanglistenArt.Mannschaften,
            ProfigrenzeSpielklasse = 2, Pokalsieger = vereine[0]
        };
        for (var i = 0; i < 5; i++) rangliste.Eintraege.Add(new RanglistenEintrag { Mannschaft = vereine[i], Rang = i + 1 });
        rangliste.Abschnitte.Add(new RanglistenAbschnitt { Name = "Obere Gruppe", Spielklasse = 1, BisPlatz = 3 });
        rangliste.Abschnitte.Add(new RanglistenAbschnitt { Name = "Untere Gruppe", Spielklasse = 2, BisPlatz = 5 });
        ctx.Ranglisten.Add(rangliste);
        await ctx.SaveChangesAsync();

        var vm = kontext.Services.GetRequiredService<RanglistenViewModel>();
        await vm.AktivierenAsync();
        var seite = kontext.Render<RanglistenSeite>(p => p.Add(s => s.ViewModel, vm));
        await seite.AusloesenAsync(() => seite.FindAll("[data-testid='Ranglisten.Liste'] [role='option']")[0], e => e.Click());
        seite.WaitForElement(KOPF);
        return (seite, vm);
    }
}
