using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Griffe auf die Seite Turniere (#799) für die Szenarien und die Messung. Nur Suchen und Bedienen, keine
/// Prüfungen. Die Kennungen sind die AutomationIds der WinUI (<c>Turniere.*</c>, <c>Turnierkopf.*</c>).</summary>
public sealed class TurniereSeite(IPage seite)
{
    public const string VORLAGE = "UEFA Conference League";
    public const string VARIANTE = "36 Teams · ab 2024/25";
    public const string GRUPPENPHASE = "Gruppenphase";

    public ILocator Neu => seite.GetByTestId("Befehlsleiste.Neu");

    public ILocator Speichern => seite.GetByTestId("Befehlsleiste.Speichern");

    public ILocator Abbrechen => seite.GetByTestId("Befehlsleiste.Abbrechen");

    public ILocator Loeschen => seite.GetByTestId("Befehlsleiste.Loeschen");

    public ILocator AusVorlage => seite.GetByTestId("Befehlsleiste.AusVorlageErstellen");

    public ILocator Menueeintrag => seite.GetByTestId("Navigation.Turniere");

    public ILocator Formular => seite.GetByTestId("Turnierkopf.Formular");

    public ILocator Liste => seite.GetByTestId("Turniere.Liste");

    public ILocator ListeNamen => Liste.GetByTestId("Turniere.ListeName");

    /// <summary>Alle Zeilen des Baums (#551), Gruppenköpfe und Turniere.</summary>
    public ILocator Zeilen => Liste.GetByRole(AriaRole.Treeitem);

    /// <summary>Öffnet die Vorlagen mit allen Gruppen (eine Suche klappt alles auf) und wählt die erste.</summary>
    public async Task<int> ErsteVorlageWaehlenAsync()
    {
        var ansicht = seite.GetByTestId("Turniere.AnsichtVorlagen");
        await ansicht.ClickAsync();
        // Erst dann steht die Vorlagenliste da: vorher läse man noch die Turniere anderer Tests
        await Expect(ansicht).ToHaveAttributeAsync("aria-checked", "true");
        await seite.GetByTestId("Turniere.Suche").FillAsync("Teams");
        await Expect(Liste.Locator("[aria-expanded='false']")).ToHaveCountAsync(0);
        var erste = await ErstesTurnierAbAsync(0);
        await Zeilen.Nth(erste).ClickAsync();
        await ErwarteGezeigtAsync(Zeilen.Nth(erste));
        return erste;
    }

    /// <summary>Stelle der ersten Turnierzeile (kein Gruppenkopf) ab <paramref name="ab"/>.</summary>
    public async Task<int> ErstesTurnierAbAsync(int ab)
    {
        var anzahl = await Zeilen.CountAsync();
        for (var i = ab; i < anzahl; i++)
            if (await Zeilen.Nth(i).GetAttributeAsync("aria-expanded") is null) return i;
        throw new InvalidOperationException($"Keine Turnierzeile ab Stelle {ab} von {anzahl}.");
    }

    /// <summary>Unter seinem Wettbewerb (Ebene 3) heißt eine Vorlage wie ihre Variante, sonst wie ihr Name.</summary>
    public async Task ErwarteGezeigtAsync(ILocator zeile)
    {
        var titel = await zeile.GetByTestId("Turniere.ListeName").InnerTextAsync();
        var ebene = await zeile.GetAttributeAsync("aria-level");
        await Expect(Feld(ebene == "3" ? "Variante" : "Name")).ToHaveValueAsync(titel);
    }

    public ILocator Feld(string name) => seite.GetByTestId($"Turnierkopf.{name}");

    /// <summary>Der gewählte Text eines Auswahlfelds.</summary>
    public static ILocator Gewaehlt(ILocator auswahl) => auswahl.Locator("option:checked");

    public static Task WaehlenAsync(ILocator auswahl, string text) =>
        auswahl.SelectOptionAsync(new SelectOptionValue { Label = text });

    public ILocator Meldungen => Feld("Meldungen");

    public ILocator Meldung(string text) => Feld("Fehler").Filter(new LocatorFilterOptions { HasText = text });

    public ILocator Zeile(string name) => Liste.GetByRole(AriaRole.Treeitem).Filter(
        new LocatorFilterOptions { Has = seite.GetByTestId("Turniere.ListeName").GetByText(name, new LocatorGetByTextOptions { Exact = true }) });

    public async Task OeffnenAsync()
    {
        await Menueeintrag.ClickAsync();
        await Expect(Formular).ToBeVisibleAsync();
        await Expect(seite.GetByTestId("Hauptfenster.Ladezustand")).ToHaveAttributeAsync("data-status", "Bereit");
        await Expect(seite.Locator(".platzhalter-zeile")).ToHaveCountAsync(0);
    }

    /// <summary>Verlässt die Seite und öffnet sie neu: danach steht der gespeicherte Stand aus der Datenbank da.</summary>
    public async Task ErneutOeffnenAsync()
    {
        await seite.GetByTestId("Navigation.Mannschaften").ClickAsync();
        await Expect(seite.GetByTestId("Mannschaften.Formular")).ToBeVisibleAsync();
        await OeffnenAsync();
    }

    /// <summary>Wählt das Turnier über die Suche (lange Listen bauen nur sichtbare Zeilen) und wartet auf den Kopf.</summary>
    public async Task AuswaehlenAsync(string name)
    {
        await seite.GetByTestId("Turniere.Suche").FillAsync(name);
        await Zeile(name).ClickAsync();
        await Expect(Feld("Name")).ToHaveValueAsync(name);
    }

    /// <inheritdoc cref="Befehlsleiste.SpeichernAsync"/>
    public Task SpeichernAsync() => Befehlsleiste.SpeichernAsync(seite);

    /// <summary>Turnier von Hand mit einer Gruppenphase: 8 Teams in 2 Gruppen zu 4. Liefert den Namen.</summary>
    public Task<string> GruppenturnierAnlegenAsync() => TurnierMitEinerRundeAnlegenAsync(GRUPPENPHASE, 8, 4, gruppen: 2);

    /// <summary>Turnier von Hand mit einer Runde, die wie ihre Rundenart heißt. Liefert den Namen des Turniers.</summary>
    public async Task<string> TurnierMitEinerRundeAnlegenAsync(string rundenart, int teams, int ausgang, int? gruppen = null)
    {
        await OeffnenAsync();
        var runden = new RundenReiter(seite);
        var name = EindeutigerName();
        await runden.TurnierAnlegenAsync(name, teams);
        await runden.AnlegenAsync(rundenart, rundenart, teams, ausgang, gruppen);
        await SpeichernAsync();
        return name;
    }

    public async Task AnlegenAsync(string name, int mannschaften = 8)
    {
        await Neu.ClickAsync();
        await Feld("Name").FillAsync(name);
        await Feld("Saison").FillAsync("2027");
        await Feld("Mannschaftsanzahl").FillAsync(mannschaften.ToString());
        await SpeichernAsync();
        await Expect(Zeile(name)).ToBeVisibleAsync();
    }

    /// <summary>Legt über „Aus Vorlage erstellen“ ein echtes Turnier an und wartet, bis es gewählt ist. Der Name kommt
    /// nach der Saison, weil die Saison den vorgeschlagenen Namen überschreibt.</summary>
    public async Task AusVorlageAnlegenAsync(string name, string vorlage = VORLAGE, string variante = VARIANTE)
    {
        await AusVorlage.ClickAsync();
        await WaehlenAsync(seite.GetByTestId("AusVorlage.Vorlage"), $"{vorlage} – {variante}");
        await seite.GetByTestId("AusVorlage.Saison").FillAsync("2027");
        await seite.GetByTestId("AusVorlage.Name").FillAsync(name);
        await seite.GetByTestId("AusVorlage.Erstellen").ClickAsync();
        await Expect(seite.GetByTestId("AusVorlage.Erstellen")).ToHaveCountAsync(0);
        await Expect(Feld("Name")).ToHaveValueAsync(name);
    }

    public static string EindeutigerName() => $"WebTest {Guid.NewGuid().ToString("N")[..8]}";
}
