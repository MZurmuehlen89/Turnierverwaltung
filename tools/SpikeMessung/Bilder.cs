// Spike #789, Frage d): Bildschirmfotos der Regelwerke-Seite je Bibliothek – hell, dunkel, schmal – mit Feldfehlern.
using Microsoft.Playwright;

static class Bilder
{
    const string URL = "http://localhost:5099/";

    // Fluent UI v5: die Beschriftung zeigt auf das Web-Component <fluent-text-input>, das echte <input> liegt im Shadow DOM
    static async Task<ILocator> EingabeAsync(ILocator feld) =>
        (await feld.EvaluateAsync<string>("e => e.tagName")).StartsWith("FLUENT") ? feld.Locator("input") : feld;

    public static async Task AufnehmenAsync(string ordner)
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { Channel = "msedge", Headless = true });
        var erster = await browser.NewPageAsync();
        await erster.GotoAsync(URL + "?ui=eigen");
        await erster.GetByTestId("Navigation.Regelwerke").ClickAsync();
        var regelwerk = (await erster.GetByTestId("Regelwerke.Eintrag").Nth(2).InnerTextAsync()).Trim();
        await erster.CloseAsync();
        Console.WriteLine($"Regelwerk: {regelwerk}");
        foreach (var variante in new[] { "eigen", "mud", "fluent" })
        {
            foreach (var (art, breite, hoehe) in new[] { ("hell", 1400, 950), ("dunkel", 1400, 950), ("schmal", 390, 1400) })
            {
                var kontext = await browser.NewContextAsync(new() { ViewportSize = new() { Width = breite, Height = hoehe } });
                var seite = await kontext.NewPageAsync();
                var fehler = new List<string>();
                seite.Console += (_, m) => { if (m.Type == "error") fehler.Add(m.Text); };
                await seite.GotoAsync(URL + "?ui=" + variante);
                await seite.GetByTestId("Navigation.Regelwerke").ClickAsync();
                await seite.GetByText(regelwerk, new() { Exact = true }).First.ClickAsync();
                await seite.WaitForTimeoutAsync(500);
                await (await EingabeAsync(seite.GetByLabel("Name", new() { Exact = true }).First)).FillAsync("");
                await (await EingabeAsync(seite.GetByLabel("Gültig von (Jahr)").First)).FillAsync("20x6");
                await seite.WaitForTimeoutAsync(600);
                if (art == "dunkel") { await seite.GetByTestId("Hauptfenster.Modus").ClickAsync(); await seite.WaitForTimeoutAsync(600); }
                await seite.ScreenshotAsync(new() { Path = Path.Combine(ordner, $"regelwerke-{variante}-{art}.png"), FullPage = art == "schmal" });
                if (art == "dunkel") await seite.GetByTestId("Hauptfenster.Modus").ClickAsync();
                await seite.WaitForTimeoutAsync(300);
                Console.WriteLine($"{variante}/{art}: Konsolenfehler {fehler.Count(f => !f.Contains("404"))} {string.Join(" | ", fehler.Where(f => !f.Contains("404")).Take(2))}");
                await kontext.CloseAsync();
            }
        }
    }
}
