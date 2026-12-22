using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Griffe auf den Turnierbaum im Reiter „Spielplan“ (#804). Nur Suchen und Bedienen; die Kennungen sind die
/// AutomationIds der WinUI (<c>TurnierBaum.*</c>).</summary>
public sealed class TurnierbaumSeite(IPage seite)
{
    public ILocator Element(string name) => seite.GetByTestId($"TurnierBaum.{name}");

    public ILocator Karten => Element("Karte");

    public ILocator LinkeKarten => seite.Locator(".baum-spalte.links .baum-karte");

    public ILocator RechteKarten => seite.Locator(".baum-spalte.rechts .baum-karte");

    public ILocator Koepfe => seite.Locator(".baum-namen h3");

    public ILocator Siegerfeld => Element("Siegerfeld");

    /// <summary>Der Name im Siegerfeld; die Kennung schreibt sich wie in WinUI.</summary>
    public ILocator Turniersieger => seite.GetByTestId("Turnierbaum.Turniersieger");

    public ILocator Menue => Element("Menue");

    public ILocator Menueeintrag(string text) => Menue.GetByRole(AriaRole.Menuitem, new LocatorGetByRoleOptions { Name = text, Exact = true });

    public ILocator Gesamtbereich => Element("Gesamtbereich");

    /// <summary>Der angezeigte Zoom in Prozent.</summary>
    public async Task<int> ZoomAsync() => int.Parse((await Element("Zoom").InnerTextAsync()).Replace("%", "").Trim());

    public async Task GesamtuebersichtAsync()
    {
        await Element("Gesamtuebersicht").ClickAsync();
        // Erst mit der gemeldeten Fenstergröße ist eingepasst und der Zoom bekannt
        await Expect(Element("Zoom")).ToContainTextAsync("%");
    }

    /// <summary>Senkrechte Mitten der Karten einer Spalte, von oben nach unten.</summary>
    public static async Task<IReadOnlyList<double>> MittenAsync(ILocator karten)
    {
        var mitten = new List<double>();
        foreach (var karte in await karten.AllAsync())
        {
            var box = (await karte.BoundingBoxAsync())!;
            mitten.Add(box.Y + box.Height / 2);
        }
        return mitten;
    }
}
