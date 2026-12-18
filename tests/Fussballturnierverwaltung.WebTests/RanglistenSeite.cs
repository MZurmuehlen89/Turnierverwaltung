using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Griffe auf die Seite Ranglisten (#798) für <see cref="RanglistenTests"/> und die Messung. Nur Suchen und
/// Bedienen, keine Prüfungen. Die Kennungen sind die AutomationIds der WinUI (<c>Ranglisten.*</c>).</summary>
public sealed class RanglistenSeite(IPage seite)
{
    private const string EINTRAG_NAME = "Ranglisten.EintragName";

    public ILocator Neu => seite.GetByTestId("Befehlsleiste.Neu");

    public ILocator Speichern => seite.GetByTestId("Befehlsleiste.Speichern");

    public ILocator Abbrechen => seite.GetByTestId("Befehlsleiste.Abbrechen");

    public ILocator Loeschen => seite.GetByTestId("Befehlsleiste.Loeschen");

    public ILocator Menueeintrag => seite.GetByTestId("Navigation.Ranglisten");

    public ILocator Formular => seite.GetByTestId("Ranglisten.Formular");

    public ILocator Liste => seite.GetByTestId("Ranglisten.Liste");

    public ILocator Feld(string name) => seite.GetByTestId($"Ranglisten.{name}");

    /// <summary>Der Listeneintrag links mit genau diesem Namen (das Listenelement, damit ein Klick auswählt).</summary>
    public ILocator Zeile(string name) =>
        Liste.GetByRole(AriaRole.Option).Filter(new LocatorFilterOptions { Has = seite.GetByTestId("Ranglisten.ListeName").GetByText(name, new LocatorGetByTextOptions { Exact = true }) });

    public async Task OeffnenAsync()
    {
        await Menueeintrag.ClickAsync();
        await Expect(Formular).ToBeVisibleAsync();
        await Expect(seite.GetByTestId("Hauptfenster.Ladezustand")).ToHaveAttributeAsync("data-status", "Bereit");
    }

    /// <summary>Verlässt die Seite und öffnet sie neu: danach steht der gespeicherte Stand aus der Datenbank da.</summary>
    public async Task ErneutOeffnenAsync()
    {
        await seite.GetByTestId("Navigation.Mannschaften").ClickAsync();
        await Expect(seite.GetByTestId("Mannschaften.Formular")).ToBeVisibleAsync();
        await OeffnenAsync();
    }

    /// <summary>Klickt „Speichern“ und wartet, bis „Ungespeicherte Änderungen“ verschwunden ist. „Speichern gesperrt“
    /// reicht nicht: Der Knopf ist auch während des Speicherns gesperrt.</summary>
    public async Task SpeichernAsync()
    {
        await Speichern.ClickAsync();
        await Expect(seite.GetByTestId("Hauptfenster.Ungespeichert")).ToHaveCountAsync(0);
    }

    // ── Eintragstabelle ───────────────────────────────────────────────────────

    public ILocator Tabelle => seite.GetByTestId("Ranglisten.Eintraege");

    /// <summary>Die Namen aller Zeilen in Tabellenreihenfolge.</summary>
    public ILocator Namen => Tabelle.GetByTestId(EINTRAG_NAME);

    public ILocator MarkierteNamen => Tabelle.Locator("[role='row'][aria-selected='true']").GetByTestId(EINTRAG_NAME);

    /// <summary>Die Tabellenzeile mit genau diesem Namen.</summary>
    public ILocator Eintrag(string name) =>
        Tabelle.GetByRole(AriaRole.Row).Filter(new LocatorFilterOptions { Has = seite.GetByTestId(EINTRAG_NAME).GetByText(name, new LocatorGetByTextOptions { Exact = true }) });

    /// <summary>Die Namenszelle: dort klicken und ziehen, nicht ins Punktefeld.</summary>
    public ILocator Name(string name) => Eintrag(name).GetByTestId(EINTRAG_NAME);

    public ILocator Punkte(string name) => Eintrag(name).GetByTestId("Ranglisten.EintragPunkte");

    /// <summary>Markiert genau diese Einträge: Klick auf den ersten, Strg + Klick auf die übrigen.</summary>
    public async Task MarkierenAsync(params string[] namen)
    {
        for (var i = 0; i < namen.Length; i++)
            await Name(namen[i]).ClickAsync(i == 0 ? null : new LocatorClickOptions { Modifiers = [KeyboardModifier.Control] });
        await Expect(MarkierteNamen).ToHaveTextAsync(namen);
    }

    // ── Hinzufügen ────────────────────────────────────────────────────────────

    public ILocator HinzufuegenFeld => seite.GetByTestId("Ranglisten.Hinzufuegen");

    /// <summary>Tippt den Namen in die Suchbox „hinzufügen“ und wählt den Vorschlag mit genau diesem Namen; wartet, bis der
    /// Eintrag in der Tabelle steht.</summary>
    public async Task HinzufuegenAsync(string name)
    {
        await VorschlagWaehlenAsync(HinzufuegenFeld, name);
        await Expect(Eintrag(name)).ToBeVisibleAsync();
    }

    /// <summary>Tippt in eine Suchbox (<c>SuchAuswahl</c>) und klickt den Vorschlag mit genau diesem Namen.</summary>
    public async Task VorschlagWaehlenAsync(ILocator suchbox, string name)
    {
        await suchbox.FillAsync(name);
        var kennung = await suchbox.GetAttributeAsync("data-testid");
        await seite.GetByTestId($"{kennung}.Vorschlaege").GetByRole(AriaRole.Option, new LocatorGetByRoleOptions { Name = name, Exact = true }).ClickAsync();
    }

    /// <summary>„Neu“, Name, Einträge hinzufügen, speichern; wartet, bis die Rangliste links steht.</summary>
    public async Task AnlegenAsync(string name, params string[] eintraege)
    {
        await Neu.ClickAsync();
        await Feld("Name").FillAsync(name);
        foreach (var eintrag in eintraege) await HinzufuegenAsync(eintrag);
        await Speichern.ClickAsync();
        await Expect(Zeile(name)).ToBeVisibleAsync();
    }

    // ── Ligapyramide ──────────────────────────────────────────────────────────

    public ILocator LigapyramideKopf => Feld("LigapyramideKopf");

    /// <summary>Klappt die Ligapyramide auf, wenn sie zu ist (nach jedem Laden einer Rangliste ist sie zu).</summary>
    public async Task LigapyramideOeffnenAsync()
    {
        if (await LigapyramideKopf.GetAttributeAsync("aria-expanded") != "true") await LigapyramideKopf.ClickAsync();
        await Expect(LigapyramideKopf).ToHaveAttributeAsync("aria-expanded", "true");
    }

    public ILocator Abschnitte => seite.GetByTestId("Ranglisten.AbschnittZeile");

    /// <summary>Ein Feld der Abschnittszeile <paramref name="index"/> (0-basiert): <c>AbschnittName</c>,
    /// <c>AbschnittSpielklasse</c>, <c>AbschnittBisPlatz</c>, <c>AbschnittVonPlatz</c>.</summary>
    public ILocator AbschnittsFeld(string feld, int index) => Abschnitte.Nth(index).GetByTestId($"Ranglisten.{feld}");

    public ILocator Meldungen => Feld("Meldungen");

    public ILocator Hinweis => Feld("Hinweis");

    public static string EindeutigerName() => $"WebTest {Guid.NewGuid().ToString("N")[..8]}";

    /// <summary>Der Text des Listeneintrags: Datum und Anzahl.</summary>
    public ILocator Anzahl(string name) => Zeile(name).GetByTestId("Ranglisten.ListeAnzahl");

    public static Regex Muster(string text) => new($"^{Regex.Escape(text)}$");
}
