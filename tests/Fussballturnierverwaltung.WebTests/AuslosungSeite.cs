using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Griffe auf die Auslosung der Seite Turnierdurchführung (#801) für die Szenarien und die Messung. Nur Suchen
/// und Bedienen; gewartet wird, bis der Zustand steht. Die Kennungen sind die AutomationIds der WinUI.</summary>
public sealed class AuslosungSeite(IPage seite)
{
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

    public async Task ReiterAsync(string reiter) => await seite.GetByTestId($"Auslosung.{reiter}").ClickAsync();
}
