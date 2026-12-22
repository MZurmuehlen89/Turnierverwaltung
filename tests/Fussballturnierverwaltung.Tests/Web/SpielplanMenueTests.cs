using AngleSharp.Dom;
using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Tests.Praesentation;
using Fussballturnierverwaltung.Web.Components.Seiten.Turnierdurchfuehrung;
using Microsoft.AspNetCore.Components.Web;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>Die Kontextmenüs an Spielzeilen und Tabellen im Web (#803, K8): Auslöser, Einträge und Ausführung. Welche
/// Einträge gesperrt sind, entscheidet <see cref="SpielMenue"/> und prüfen dessen Tests.</summary>
public class SpielplanMenueTests
{
    private const string EINTRAEGE = "[data-testid='Spielplan.Menue'] [role='menuitem']";
    private const string KNOEPFE = "[data-testid='Spielplan.ZeilenMenue']";

    [Fact]
    public async Task Rechtsklick_WaehltDieZeile_UndZeigtDasMenueOhneStatistikEintraege()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await GruppenphaseAsync(kontext);

        await seite.AusloesenAsync(() => Zeile(seite, 1), e => e.ContextMenu());

        Eintraege(seite).Should().Equal(
            "Ergebnis eingeben", "Simulieren", "Ausführlich simulieren …", "Spielverlauf ansehen (noch kein Ergebnis)",
            "Ergebnis löschen (noch kein Ergebnis)",
            $"Alle Spiele von {vm.Formular.HeimName}", $"Alle Spiele von {vm.Formular.AuswaertsName}");
        Zeile(seite, 1).GetAttribute("aria-selected").Should().Be("true");
        Eintrag(seite, "Ergebnis löschen").GetAttribute("aria-disabled").Should().Be("true");
    }

    [Fact]
    public async Task KnopfJeZeile_OeffnetDasselbeMenue_EscapeSchliesst()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await GruppenphaseAsync(kontext);
        seite.FindAll(KNOEPFE).Should().HaveCount(seite.FindAll(SpielplanWebAufbau.ZEILEN).Count);

        await seite.AusloesenAsync(() => seite.FindAll(KNOEPFE)[0], e => e.Click());
        Eintraege(seite).Should().Contain("Simulieren");

        await seite.AusloesenAsync("[data-testid='Spielplan.Menue']", e => e.KeyDown("Escape"));

        seite.FindAll(EINTRAEGE).Should().BeEmpty();
    }

    [Theory]
    [InlineData("ContextMenu", false)]
    [InlineData("F10", true)]
    public async Task Menuetaste_OeffnetDasMenueDerGewaehltenZeile(string taste, bool umschalt)
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await GruppenphaseAsync(kontext);
        await seite.AusloesenAsync(() => Zeile(seite, 0), e => e.Click());

        await seite.AusloesenAsync("[data-testid='Spielplan.Spiele']",
            e => e.KeyDown(new KeyboardEventArgs { Key = taste, ShiftKey = umschalt }));

        Eintraege(seite).Should().Contain("Simulieren");
    }

    [Fact]
    public async Task Simulieren_SimuliertDasSpielDerZeile()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await GruppenphaseAsync(kontext);
        await seite.AusloesenAsync(() => Zeile(seite, 1), e => e.ContextMenu());
        seite.WaitForAssertion(() => Eintrag(seite, "Simulieren").GetAttribute("aria-disabled").Should().BeNull(),
            TimeSpan.FromSeconds(10));

        await seite.AusloesenAsync(() => Eintrag(seite, "Simulieren"), e => e.Click());

        seite.WaitForAssertion(() =>
        {
            Ergebnisse(seite)[1].Should().NotBe("-:-");
            Ergebnisse(seite).Count(e => e == "-:-").Should().Be(seite.FindAll(SpielplanWebAufbau.ZEILEN).Count - 1);
        }, TimeSpan.FromSeconds(10));
        seite.FindAll(EINTRAEGE).Should().BeEmpty();
    }

    [Fact]
    public async Task AlleSpieleVon_WechseltInDieMannschaftsansicht()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await GruppenphaseAsync(kontext);
        await seite.AusloesenAsync(() => Zeile(seite, 0), e => e.ContextMenu());
        var name = vm.Formular.HeimName;

        await seite.AusloesenAsync(() => Eintrag(seite, $"Alle Spiele von {name}"), e => e.Click());

        seite.WaitForAssertion(() => seite.Find("[data-testid='Spielplan.Kopfzeile']").TextContent
            .Should().Contain($"{name} · 3 Spiel(e)"), TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task MehrereZeilen_BekommenDasMenueDerAuswahl()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await GruppenphaseAsync(kontext);
        await seite.AusloesenAsync(() => Zeile(seite, 0), e => e.Click());
        await seite.AusloesenAsync(() => Zeile(seite, 1), e => e.Click(new MouseEventArgs { CtrlKey = true }));

        await seite.AusloesenAsync(() => Zeile(seite, 1), e => e.ContextMenu());

        Eintraege(seite).Should().HaveCount(2);
        Eintraege(seite)[0].Should().Contain("(2)");
        Eintraege(seite)[1].Should().Be("Ergebnisse löschen (0) (keine Ergebnisse)");
    }

    [Fact]
    public async Task UngespeicherteEingabe_AnderesSpiel_ZeigtKeinMenueNebenDerRueckfrage()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await GruppenphaseAsync(kontext);
        await seite.AusloesenAsync(() => Zeile(seite, 0), e => e.Click());
        seite.WaitForAssertion(() => seite.Find("[data-testid='Ergebnis.HeimTore']"), TimeSpan.FromSeconds(10));
        await seite.AusloesenAsync("[data-testid='Ergebnis.HeimTore']", e => e.Input("2"));

        await seite.AusloesenAsync(() => Zeile(seite, 1), e => e.ContextMenu());

        seite.FindAll(EINTRAEGE).Should().BeEmpty();
    }

    [Fact]
    public async Task UngespeicherteEingabe_MarkiertesZweitesSpiel_ZeigtDasMenueDerAuswahl()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await GruppenphaseAsync(kontext);
        await seite.AusloesenAsync(() => Zeile(seite, 0), e => e.Click());
        seite.WaitForAssertion(() => seite.Find("[data-testid='Ergebnis.HeimTore']"), TimeSpan.FromSeconds(10));
        await seite.AusloesenAsync("[data-testid='Ergebnis.HeimTore']", e => e.Input("2"));
        await seite.AusloesenAsync(() => Zeile(seite, 1), e => e.Click(new MouseEventArgs { CtrlKey = true }));

        await seite.AusloesenAsync(() => Zeile(seite, 1), e => e.ContextMenu());

        Eintraege(seite).Should().HaveCount(2);
    }

    [Fact]
    public async Task Tabellenmenue_Geschlossen_GibtDenFokusAnDieMannschaftZurueck()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await GruppenphaseAsync(kontext);
        seite.WaitForAssertion(() => seite.Find("[data-testid='Tabelle.Mannschaft']"), TimeSpan.FromSeconds(10));
        await seite.AusloesenAsync(() => seite.FindAll("[data-testid='Tabelle.Mannschaft']")[0], e => e.ContextMenu());

        await seite.AusloesenAsync("[data-testid='Tabelle.Menue']", e => e.KeyDown("Escape"));

        var knopf = seite.FindAll("[data-testid='Tabelle.Mannschaft']")[0].Id;
        knopf.Should().NotBeNullOrEmpty();
        kontext.JSInterop.Invocations["turnierverwaltung.fokussieren"].Last().Arguments[0].Should().Be(knopf);
    }

    [Fact]
    public async Task Tabelle_RechtsklickAufMannschaft_BietetAlleSpieleOhneStatistik()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await GruppenphaseAsync(kontext);
        seite.WaitForAssertion(() => seite.Find("[data-testid='Tabelle.Mannschaft']"), TimeSpan.FromSeconds(10));
        var name = seite.FindAll("[data-testid='Tabelle.Mannschaft']")[0].TextContent.Trim();

        await seite.AusloesenAsync(() => seite.FindAll("[data-testid='Tabelle.Mannschaft']")[0], e => e.ContextMenu());

        seite.FindAll("[data-testid='Tabelle.Menue'] [role='menuitem']").Select(e => e.TextContent.Trim())
            .Should().Equal(SpielMenue.ALLE_SPIELE_TEXT);

        await seite.AusloesenAsync("[data-testid='Tabelle.Menue'] [role='menuitem']", e => e.Click());

        seite.WaitForAssertion(() => seite.Find("[data-testid='Spielplan.Kopfzeile']").TextContent
            .Should().Contain($"{name} · 3 Spiel(e)"), TimeSpan.FromSeconds(10));
    }

    // ── Aufbau ────────────────────────────────────────────────────────────────

    private static async Task<(IRenderedComponent<TurnierdurchfuehrungSeite> Seite, SpielplanViewModel Vm)> GruppenphaseAsync(
        BunitContext kontext)
    {
        var (seite, vm) = await SpielplanWebAufbau.SeiteAsync(kontext);
        await SpielplanWebAufbau.RundeWaehlenAsync(seite, ViewModelTestdaten.GRUPPENPHASE);
        seite.WaitForAssertion(() => seite.FindAll(SpielplanWebAufbau.ZEILEN).Should().NotBeEmpty(), TimeSpan.FromSeconds(10));
        return (seite, vm);
    }

    private static IElement Zeile(IRenderedComponent<TurnierdurchfuehrungSeite> seite, int index) =>
        seite.FindAll(SpielplanWebAufbau.ZEILEN)[index];

    private static IReadOnlyList<string> Eintraege(IRenderedComponent<TurnierdurchfuehrungSeite> seite) =>
        [.. seite.FindAll(EINTRAEGE).Select(e => e.TextContent.Trim())];

    private static IElement Eintrag(IRenderedComponent<TurnierdurchfuehrungSeite> seite, string text) =>
        seite.FindAll(EINTRAEGE).First(e => e.TextContent.Trim().StartsWith(text, StringComparison.Ordinal));

    private static IReadOnlyList<string> Ergebnisse(IRenderedComponent<TurnierdurchfuehrungSeite> seite) =>
        [.. seite.FindAll("[data-testid='Spiel.Ergebnis']").Select(e => e.TextContent.Trim())];
}
