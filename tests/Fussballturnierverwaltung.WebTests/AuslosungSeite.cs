using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Griffe auf die Auslosung der Seite Turnierdurchführung (#801) für die Szenarien und die Messung. Nur Suchen
/// und Bedienen; gewartet wird, bis der Zustand steht. Die Kennungen sind die AutomationIds der WinUI.</summary>
public sealed class AuslosungSeite(IPage seite)
{
    /// <summary>Rangliste des Seeds, nach der die Szenarien ihre Töpfe füllen.</summary>
    public const string KLUB_RANGLISTE = "UEFA-Klub-Koeffizient (Kassies)";

    public ILocator Menueeintrag => seite.GetByTestId("Navigation.Turnierdurchfuehrung");

    public ILocator Turniername => seite.GetByTestId("Turnierdurchfuehrung.Turniername");

    public ILocator Kopfzeile => seite.GetByTestId("Auslosung.Kopfzeile");

    public ILocator Zuweisung => seite.GetByTestId("Auslosung.Zuweisung");

    public ILocator Verfuegbar => Zeilen("Auslosung.Verfuegbar");

    public ILocator Topf(int nummer) => Zeilen($"Auslosung.Topf{nummer}");

    public ILocator Pool => Zeilen("Teilnehmerpool.Pool");

    public ILocator Weitere => Zeilen("Teilnehmerpool.Weitere");

    public ILocator Gruppen => seite.GetByTestId("Ziehung.ErgebnisGruppe");

    public ILocator ErgebnisTeams => seite.GetByTestId("Ziehung.ErgebnisTeam");

    public ILocator Dialog => seite.GetByTestId("Dialog");

    public ILocator Quote(string name) => seite.GetByTestId("Auslosung.Quote").Filter(new LocatorFilterOptions { HasText = name });

    public ILocator Befehl(string name) => seite.GetByTestId($"Befehlsleiste.{name}");

    // ── TV-Ziehung (#802) ─────────────────────────────────────────────────────

    public ILocator TvAnzeige => seite.GetByTestId("Ziehung.Anzeige");

    public ILocator TvFortschritt => seite.GetByTestId("Ziehung.Fortschritt");

    public ILocator Weiter => Befehl("ZiehungWeiter");

    /// <summary>Vollbild der Ziehung, im TV-Banner wie bei der Ziehung von Hand.</summary>
    public ILocator Vollbild => seite.GetByTestId("Ziehung.Vollbild");

    public ILocator Menue => seite.GetByTestId("Hauptfenster.Menue");

    /// <summary>„TV-Modus“ → „Mit TV-Modus“ bzw. „Mit TV-Modus manuell“; wartet, bis das Banner steht.</summary>
    public async Task TvModusStartenAsync(bool manuell)
    {
        await Befehl("TvModus").ClickAsync();
        await (manuell
            ? Befehl("TvModusManuell")
            : seite.GetByRole(AriaRole.Menuitem, new PageGetByRoleOptions { Name = "Mit TV-Modus", Exact = true })).ClickAsync();
        await Expect(TvAnzeige).ToBeVisibleAsync();
    }

    // ── Ziehung von Hand (#802) ───────────────────────────────────────────────

    public const string WAEHLBAR = "wählbar";

    public ILocator HandBanner => seite.Locator("#handziehung .ziehungsbanner");

    public ILocator HandAnsage => seite.GetByTestId("HandZiehung.Ansage");

    public ILocator HandFortschritt => seite.GetByTestId("HandZiehung.Fortschritt");

    public ILocator HandHinweis => seite.GetByTestId("HandZiehung.Hinweis");

    public ILocator HandWaehlbar(string art) => seite.Locator($"#handziehung [data-testid='HandZiehung.{art}'][data-status='{WAEHLBAR}']");

    public ILocator HandGesperrt(string art) => seite.Locator($"#handziehung [data-testid='HandZiehung.{art}'][aria-disabled='true']");

    /// <summary>Die Fläche mit dem Fokus, wenn sie im aktuellen Schritt wählbar ist.</summary>
    public ILocator HandWaehlbarImFokus => seite.Locator($"#handziehung [data-status='{WAEHLBAR}']:focus");

    private ILocator Zeilen(string liste) => seite.GetByTestId(liste).GetByRole(AriaRole.Row);

    public static ILocator Name(ILocator zeile) =>
        zeile.Locator("[data-testid='Auslosung.TeilnehmerName'], [data-testid='Teilnehmerpool.TeilnehmerName']");

    public async Task OeffnenAsync()
    {
        await Menueeintrag.ClickAsync();
        await BereitAsync();
    }

    /// <summary>Kein Platzhalter mehr und der Ladezustand „Bereit“.</summary>
    public async Task BereitAsync()
    {
        await Expect(seite.GetByTestId("Turnierdurchfuehrung.Turnier")).ToBeVisibleAsync();
        // Anlegen mit 36 Teams befüllt die Töpfe: länger als die üblichen 5 s
        await Expect(seite.GetByTestId("Hauptfenster.Ladezustand")).ToHaveAttributeAsync("data-status", "Bereit",
            new LocatorAssertionsToHaveAttributeOptions { Timeout = 20_000 });
        await Expect(seite.Locator(".platzhalter-zeile")).ToHaveCountAsync(0);
    }

    /// <summary>„Turnier wählen …“ mit Suche.</summary>
    public async Task TurnierWaehlenAsync(string name)
    {
        await seite.GetByTestId("Turnierdurchfuehrung.Turnier").ClickAsync();
        await seite.GetByTestId("TurnierAuswahl.Suche").FillAsync(name);
        await seite.GetByTestId("TurnierAuswahl.Name").GetByText(name, new LocatorGetByTextOptions { Exact = true }).DblClickAsync();
        await Expect(Turniername).ToHaveTextAsync(name);
        await BereitAsync();
    }

    /// <summary>Legt über „Neu“ eine Auslosung an und wartet, bis ihr Detail steht.</summary>
    public async Task AnlegenAsync(string runde, string name, string? art = null)
    {
        await Befehl("Neu").ClickAsync();
        await seite.GetByTestId("Auslosung.Runde").SelectOptionAsync(new SelectOptionValue { Label = runde });
        await seite.GetByTestId("Auslosung.Name").FillAsync(name);
        if (art is not null)
            await seite.GetByTestId("Auslosung.Art").SelectOptionAsync(new SelectOptionValue { Label = art });
        await Befehl("Speichern").ClickAsync();
        await Expect(Kopfzeile).ToContainTextAsync(name);
        await BereitAsync();
    }

    /// <summary>Der ganze Weg im Reiter „Auslosung“: neue Auslosung der Runde anlegen, die Töpfe nach dem Klub-Koeffizienten
    /// füllen und losen.</summary>
    public async Task RundeAuslosenAsync(string runde, int? teams = null, string? art = null)
    {
        await seite.GetByTestId("Turnierdurchfuehrung.Reiter.Auslosung").ClickAsync();
        // Erst wenn die Befehlsleiste zum Reiter passt, gehört „Neu“ zur Auslosung
        await Expect(Befehl("Toepfe")).ToBeVisibleAsync();
        await BereitAsync();
        await AnlegenAsync(runde, "Los 1", art);
        await RanglisteWaehlenAsync(KLUB_RANGLISTE);
        await AutomatischBefuellenAsync();
        if (teams is { } anzahl) await Expect(Zuweisung).ToContainTextAsync($"Alle {anzahl} Teams zugewiesen");
        await DurchfuehrenAsync();
    }

    public async Task RanglisteWaehlenAsync(string rangliste) =>
        await seite.GetByTestId("Auslosung.Rangliste").SelectOptionAsync(new SelectOptionValue { Label = rangliste });

    public async Task AutomatischBefuellenAsync()
    {
        await Befehl("Toepfe").ClickAsync();
        await Befehl("ToepfeAutomatischBefuellen").ClickAsync();
    }

    public async Task DurchfuehrenAsync()
    {
        await Befehl("AuslosungDurchfuehren").ClickAsync();
        // Die Ligaphase mit 36 Teams lost und baut 144 Spiele: länger als die üblichen 5 s
        await Expect(Kopfzeile).ToContainTextAsync("Abgeschlossen",
            new LocatorAssertionsToContainTextOptions { Timeout = 20_000 });
    }

    /// <summary>Ob Neuladen oder Schließen nachfragen würde (<c>beforeunload</c>). Ohne Nutzeraktion zeigt Chromium den
    /// Dialog nicht, darum wird das Ereignis selbst ausgelöst; gewartet wird, bis der Zustand stimmt.</summary>
    public async Task VerlassenGeschuetztAsync(bool geschuetzt) => await seite.WaitForFunctionAsync(
        "erwartet => { const e = new Event('beforeunload', { cancelable: true }); window.dispatchEvent(e); return e.defaultPrevented === erwartet; }",
        geschuetzt);

    public async Task ReiterAsync(string reiter) => await seite.GetByTestId($"Auslosung.{reiter}").ClickAsync();
}
