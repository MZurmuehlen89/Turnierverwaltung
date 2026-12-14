// Spike #789, Frage d): TV-Ziehung in einer Sitzung, mit Bildschirmfoto mitten in der Ziehung und am Ende.
using Microsoft.Playwright;

static class TvLauf
{
    public static async Task AusfuehrenAsync(string ordner)
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { Channel = "msedge", Headless = true });
        var seite = await (await browser.NewContextAsync(new() { ViewportSize = new() { Width = 1400, Height = 950 } })).NewPageAsync();
        await seite.GotoAsync("http://localhost:5099/");
        await seite.GetByTestId("Navigation.Turnierdurchfuehrung").WaitForAsync();
        Console.WriteLine(await seite.EvaluateAsync<string>("async () => {" + File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "messung-tv.js")) + "}"));
        await seite.ScreenshotAsync(new() { Path = Path.Combine(ordner, "tv-ziehung.png") });
        Console.WriteLine(await seite.EvaluateAsync<string>("async () => {" + File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "messung-tvende.js")) + "}"));
    }
}
