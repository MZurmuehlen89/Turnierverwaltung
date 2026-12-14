// Spike #789, Frage d): Barrierefreiheit und Tastatur je Bibliothek, aus dem Accessibility-Baum des Browsers (CDP).
using System.Text.Json;
using Microsoft.Playwright;

static class Pruefung
{
    const string URL = "http://localhost:5099/";

    public static async Task AusfuehrenAsync()
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { Channel = "msedge", Headless = true });
        foreach (var variante in new[] { "eigen", "mud", "fluent" })
        {
            var kontext = await browser.NewContextAsync(new() { ViewportSize = new() { Width = 1400, Height = 950 } });
            var seite = await kontext.NewPageAsync();
            await seite.GotoAsync(URL + "?ui=" + variante);
            await seite.GetByTestId("Navigation.Regelwerke").ClickAsync();
            await seite.GetByText("FIFA Standard Modern (3-Punkte)", new() { Exact = true }).First.ClickAsync();
            await seite.WaitForTimeoutAsync(500);
            var name = seite.GetByLabel("Name", new() { Exact = true }).First;
            if ((await name.EvaluateAsync<string>("e => e.tagName")).StartsWith("FLUENT")) name = name.Locator("input");
            await name.FillAsync("");
            await seite.WaitForTimeoutAsync(500);

            var cdp = await kontext.NewCDPSessionAsync(seite);
            var baum = await cdp.SendAsync("Accessibility.getFullAXTree");
            var knoten = baum!.Value.GetProperty("nodes").EnumerateArray().ToList();
            string Wert(JsonElement n, string feld) => n.TryGetProperty(feld, out var f) && f.TryGetProperty("value", out var v) ? v.ToString() : "";
            bool Eigenschaft(JsonElement n, string p) => n.TryGetProperty("properties", out var ps)
                && ps.EnumerateArray().Any(x => x.GetProperty("name").GetString() == p && x.GetProperty("value").GetProperty("value").ToString() is "true" or "True");
            var feld = knoten.FirstOrDefault(n => Wert(n, "role") == "textbox" && Wert(n, "name") == "Name");
            var textfelder = knoten.Count(n => Wert(n, "role") is "textbox" or "spinbutton" && Wert(n, "name") != "");
            var ohneName = knoten.Count(n => Wert(n, "role") is "textbox" or "spinbutton" or "combobox" or "button" or "listbox" && Wert(n, "name") == ""
                                            && !Eigenschaft(n, "hidden"));
            Console.WriteLine($"{variante}: Feld Name gefunden={feld.ValueKind != JsonValueKind.Undefined}, invalid={(feld.ValueKind == JsonValueKind.Undefined ? "-" : Eigenschaft(feld, "invalid").ToString())}, " +
                              $"Beschreibung=\"{(feld.ValueKind == JsonValueKind.Undefined ? "" : Wert(feld, "description"))}\", Eingaben mit Namen={textfelder}, Bedienelemente ohne Namen={ohneName}");

            // Tastatur: in die Liste tabben, mit Pfeil/Enter ein anderes Regelwerk wählen
            await seite.GetByTestId("Navigation.Regelwerke").FocusAsync();
            var schritte = 0; string fokus = "";
            for (; schritte < 12; schritte++)
            {
                await seite.Keyboard.PressAsync("Tab");
                fokus = await seite.EvaluateAsync<string>("() => { let e = document.activeElement; while (e?.shadowRoot?.activeElement) e = e.shadowRoot.activeElement; return (e?.getAttribute('role') ?? e?.tagName) + ':' + (e?.innerText ?? '').slice(0, 30); }");
                if (fokus.Contains("CONMEBOL") || fokus.StartsWith("listbox") || fokus.StartsWith("option")) break;
            }
            await seite.Keyboard.PressAsync("ArrowDown");
            await seite.Keyboard.PressAsync("Enter");
            await seite.WaitForTimeoutAsync(500);
            var nameNachher = await (await NameFeldAsync(seite)).InputValueAsync();
            Console.WriteLine($"{variante}: Tab bis Liste: {schritte + 1} ({fokus.Replace('\n', ' ')}), nach Pfeil runter + Enter: Name=\"{nameNachher}\"");
            await kontext.CloseAsync();
        }
    }

    static async Task<ILocator> NameFeldAsync(IPage seite)
    {
        var name = seite.GetByLabel("Name", new() { Exact = true }).First;
        return (await name.EvaluateAsync<string>("e => e.tagName")).StartsWith("FLUENT") ? name.Locator("input") : name;
    }
}
