using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Griffe auf die Seite Länder &amp; Verbände (#797) für <see cref="LaenderUndVerbaendeTests"/>. Nur Suchen und
/// Bedienen, keine Prüfungen. Die Kennungen sind die AutomationIds der WinUI (<c>Laender.*</c>, <c>Verbaende.*</c>).</summary>
public sealed class LaenderUndVerbaendeSeite(IPage seite)
{
    public ILocator Neu => seite.GetByTestId("Befehlsleiste.Neu");

    public ILocator Speichern => seite.GetByTestId("Befehlsleiste.Speichern");
    /// <inheritdoc cref="Befehlsleiste.SpeichernAsync"/>
    public Task SpeichernAsync() => Befehlsleiste.SpeichernAsync(seite);

    public ILocator Abbrechen => seite.GetByTestId("Befehlsleiste.Abbrechen");

    public ILocator Loeschen => seite.GetByTestId("Befehlsleiste.Loeschen");

    public ILocator Menueeintrag => seite.GetByTestId("Navigation.LaenderUndVerbaende");

    public ILocator ReiterLaender => seite.GetByTestId("LaenderUndVerbaende.Reiter.Laender");

    public ILocator ReiterVerbaende => seite.GetByTestId("LaenderUndVerbaende.Reiter.Verbaende");

    public ILocator Feld(string kennung) => seite.GetByTestId(kennung);

    public ILocator Eintrag(string praefix, string name) =>
        seite.GetByTestId($"{praefix}.ListeName").Filter(new LocatorFilterOptions { HasTextString = name });

    /// <summary>Die Zeile der Liste mit diesem Namen (das Listenelement, nicht nur der Name darin).</summary>
    public ILocator Zeile(string praefix, string name) =>
        seite.GetByTestId($"{praefix}.Liste").GetByRole(AriaRole.Option).Filter(new LocatorFilterOptions { HasTextString = name });

    public async Task OeffnenAsync()
    {
        await Menueeintrag.ClickAsync();
        await Expect(seite.GetByTestId("Laender.Formular")).ToBeVisibleAsync();
        await Expect(seite.GetByTestId("Hauptfenster.Ladezustand")).ToHaveAttributeAsync("data-status", "Bereit");
    }

    public async Task VerbaendeReiterAsync()
    {
        await ReiterVerbaende.ClickAsync();
        await Expect(seite.GetByTestId("Verbaende.Formular")).ToBeVisibleAsync();
    }

    public async Task LaenderReiterAsync()
    {
        await ReiterLaender.ClickAsync();
        await Expect(seite.GetByTestId("Laender.Formular")).ToBeVisibleAsync();
    }

    /// <summary>„Neu“ im Verbände-Reiter, Name und Kürzel eingeben, speichern; wartet, bis der Verband in der Liste steht.</summary>
    public async Task VerbandAnlegenAsync(string name, string kuerzel)
    {
        await VerbaendeReiterAsync();
        await Neu.ClickAsync();
        await Feld("Verbaende.Name").FillAsync(name);
        await Feld("Verbaende.Kurzname").FillAsync(kuerzel);
        await Speichern.ClickAsync();
        await Expect(Eintrag("Verbaende", name)).ToBeVisibleAsync();
    }

    /// <summary>„Neu“ im Länder-Reiter mit Verband (nach Name gewählt); wartet, bis das Land in der Liste steht.</summary>
    public async Task LandAnlegenAsync(string name, string fifaCode, string verband)
    {
        await LaenderReiterAsync();
        await Neu.ClickAsync();
        await Feld("Laender.Name").FillAsync(name);
        await Feld("Laender.Kurzname").FillAsync(name[..Math.Min(4, name.Length)]);
        await Feld("Laender.FifaCode").FillAsync(fifaCode);
        await Feld("Laender.Verband").SelectOptionAsync(new SelectOptionValue { Label = verband });
        await Speichern.ClickAsync();
        await Expect(Eintrag("Laender", name)).ToBeVisibleAsync();
    }

    /// <summary>Löschen mit der Rückfrage: <paramref name="bestaetigen"/> wählt „Ja“, sonst „Abbrechen“.</summary>
    public async Task LoeschenMitRueckfrageAsync(bool bestaetigen)
    {
        await Loeschen.ClickAsync();
        await seite.GetByTestId(bestaetigen ? "Dialog.Primaer" : "Dialog.Schliessen").ClickAsync();
    }

    public static string EindeutigerName() => $"WebTest {Guid.NewGuid().ToString("N")[..8]}";

    public static string Kuerzel() => $"WT{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";

    private static int _folge;

    /// <summary>Drei Zeichen mit Ziffer vorn, damit kein echter FIFA-Code des Seeds getroffen wird; fortlaufend statt
    /// zufällig, zwei gleiche Codes ließen das zweite Land ungespeichert (#703).</summary>
    public static string FifaCode() => $"9{(char)('A' + Interlocked.Increment(ref _folge) / 26 % 26)}{(char)('A' + _folge % 26)}";
}
