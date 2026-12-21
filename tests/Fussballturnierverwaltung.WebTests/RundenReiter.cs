using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Griffe auf den Reiter „Runden“ der Seite Turniere (#816) für die Szenarien und die Messung. Nur Suchen und
/// Bedienen, keine Prüfungen. Die Kennungen sind die AutomationIds der WinUI (<c>Runden.*</c>).</summary>
public sealed class RundenReiter(IPage seite)
{
    /// <summary>Regelwerk mit Entscheidungsverfahren aus dem Seed: K.-o.-Runden brauchen eines (#624).</summary>
    public const string REGELWERK = "FIFA Standard Modern (3-Punkte)";

    private readonly TurniereSeite _turniere = new(seite);

    public ILocator Liste => seite.GetByTestId("Runden.Liste");

    public ILocator Namen => Liste.GetByTestId("Runden.ListeName");

    public ILocator Eintrag(string name) => Liste.GetByRole(AriaRole.Option).Filter(
        new LocatorFilterOptions { Has = seite.GetByTestId("Runden.ListeName").GetByText(name, new LocatorGetByTextOptions { Exact = true }) });

    public ILocator Marke(string name) => Eintrag(name).GetByTestId("Runden.ListeMarke");

    public ILocator FehlerAnzahl(string name) => Eintrag(name).GetByTestId("Runden.ListeFehler");

    public ILocator Feld(string name) => seite.GetByTestId($"Runden.{name}");

    public ILocator Meldungen => Feld("Meldungen");

    public ILocator Meldung(string text) => Feld("Fehler").Filter(new LocatorFilterOptions { HasText = text });

    public ILocator Speichern => seite.GetByTestId("Befehlsleiste.Speichern");

    public ILocator VorschlaegeUebernehmen => seite.GetByTestId("Befehlsleiste.VorschlaegeUebernehmen");

    /// <summary>Legt ein Turnier von Hand mit Standard-Regelwerk an und öffnet seinen Reiter „Runden“.</summary>
    public async Task TurnierAnlegenAsync(string name, int mannschaften)
    {
        await _turniere.Neu.ClickAsync();
        await _turniere.Feld("Name").FillAsync(name);
        await _turniere.Feld("Saison").FillAsync("2027");
        await _turniere.Feld("Mannschaftsanzahl").FillAsync(mannschaften.ToString());
        await TurniereSeite.WaehlenAsync(_turniere.Feld("StandardRegelwerk"), REGELWERK);
        await _turniere.SpeichernAsync();
        await OeffnenAsync();
    }

    /// <summary>Wechselt auf den Reiter „Runden“ des gewählten Turniers.</summary>
    public async Task OeffnenAsync()
    {
        await seite.GetByTestId("Turniere.Reiter.Runden").ClickAsync();
        await Expect(Liste).ToBeVisibleAsync();
        await Expect(seite.Locator(".platzhalter-zeile")).ToHaveCountAsync(0);
    }

    /// <summary>Verlässt die Seite, öffnet sie neu und wählt das Turnier: danach steht der gespeicherte Stand da.</summary>
    public async Task ErneutOeffnenAsync(string turnier)
    {
        await _turniere.ErneutOeffnenAsync();
        await seite.GetByTestId("Turniere.Reiter.Turnierkopf").ClickAsync();
        await _turniere.AuswaehlenAsync(turnier);
        await OeffnenAsync();
    }

    public async Task AuswaehlenAsync(string name)
    {
        await Eintrag(name).ClickAsync();
        await Expect(Feld("Name")).ToHaveValueAsync(name);
    }

    public async Task AnlegenAsync(string name, string rundenart, int eingang, int ausgang, int? gruppen = null)
    {
        var vorher = await Namen.CountAsync();
        await seite.GetByTestId("Befehlsleiste.Neu").ClickAsync();
        // Erst wenn die neue Runde in der Liste steht, ist auch ihr Formular gezeichnet
        await Expect(Namen).ToHaveCountAsync(vorher + 1);
        await AusfuellenAsync(name, rundenart, eingang, ausgang, gruppen);
    }

    public async Task AusfuellenAsync(string name, string rundenart, int eingang, int ausgang, int? gruppen = null)
    {
        await Feld("Name").FillAsync(name);
        await TurniereSeite.WaehlenAsync(Feld("Rundenart"), rundenart);
        await Expect(TurniereSeite.Gewaehlt(Feld("Rundenart"))).ToHaveTextAsync(rundenart);
        await Feld("Eingang").FillAsync(eingang.ToString());
        // Bei K.-o.-Runden belegt die App den Ausgang vor; kommt das während der Eingabe an, stünde dort etwa „22“
        await Expect(Eintrag(name)).ToContainTextAsync($"{eingang}→");
        await Feld("Ausgang").FillAsync(ausgang.ToString());
        if (gruppen is { } anzahl) await Feld("Gruppen").FillAsync(anzahl.ToString());
        await Expect(Eintrag(name)).ToContainTextAsync($"{eingang}→{ausgang}");
    }

    public async Task KlappbereichOeffnenAsync(string bereich)
    {
        var kopf = Feld($"{bereich}Kopf");
        if (await kopf.GetAttributeAsync("aria-expanded") != "true") await kopf.ClickAsync();
        await Expect(kopf).ToHaveAttributeAsync("aria-expanded", "true");
    }

    /// <summary>Legt bei der gewählten Runde eine ausgehende Regel nach <paramref name="ziel"/> an; das Formular bleibt offen.</summary>
    public async Task AusgehendeRegelAnlegenAsync(string ziel)
    {
        await KlappbereichOeffnenAsync("UebergaengeBereich");
        await Feld("NeueAusgehendeRegel").ClickAsync();
        await TurniereSeite.WaehlenAsync(Feld("RegelZiel"), ziel);
        await Expect(TurniereSeite.Gewaehlt(Feld("RegelZiel"))).ToHaveTextAsync(ziel);
    }

    public Task SpeichernAsync() => Befehlsleiste.SpeichernAsync(seite);

    public static string EindeutigerName() => TurniereSeite.EindeutigerName();
}
