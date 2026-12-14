// Spike #789, Frage c): misst die Web-Oberfläche headless mit dem installierten Edge (kein Browser-Download).
// Aufruf: dotnet run -- [Skript: liga|ligaphase|baum] [Durchläufe] [Sitzungen für die Speichermessung] [Bilderordner]
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Playwright;

const string URL = "http://localhost:5099/";
string name = args.Length > 0 ? args[0] : "liga";
if (name == "bilder") { await Bilder.AufnehmenAsync(args[1]); return; }
if (name == "pruefung") { await Pruefung.AusfuehrenAsync(); return; }
if (name == "tv") { await TvLauf.AusfuehrenAsync(args[1]); return; }
int durchlaeufe = args.Length > 1 ? int.Parse(args[1]) : 3;
int sitzungen = args.Length > 2 ? int.Parse(args[2]) : 5;
string? bilder = args.Length > 3 ? args[3] : null;
string skript = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, $"messung-{name}.js"));

using var playwright = await Playwright.CreateAsync();
await using var browser = await playwright.Chromium.LaunchAsync(new() { Channel = "msedge", Headless = true });
using var http = new HttpClient();

// ── Zeiten je Schritt ───────────────────────────────────────────────────────
for (int i = 1; i <= durchlaeufe; i++)
{
    var kontext = await browser.NewContextAsync(new() { ViewportSize = new() { Width = 1400, Height = 900 } });
    var seite = await kontext.NewPageAsync();
    await seite.GotoAsync(URL);
    await seite.GetByTestId("Navigation.Turnierdurchfuehrung").WaitForAsync();
    var ergebnis = await seite.EvaluateAsync<string>("async () => {" + skript + "}");
    Console.WriteLine($"Lauf {i}: {ergebnis}");
    if (bilder is not null && i == 1) await seite.ScreenshotAsync(new() { Path = Path.Combine(bilder, $"{name}.png"), FullPage = false });
    await kontext.CloseAsync();
}

// ── Speicher je Sitzung: n Sitzungen mit geöffneter Liga (alle 380 Spiele) ────
var vorher = await GcAsync();
var offene = new List<IBrowserContext>();
for (int i = 0; i < sitzungen; i++)
{
    var kontext = await browser.NewContextAsync();
    var seite = await kontext.NewPageAsync();
    await seite.GotoAsync(URL);
    await seite.GetByTestId("Navigation.Turnierdurchfuehrung").WaitForAsync();
    await seite.EvaluateAsync<string>("async () => {" + skript + "}");
    offene.Add(kontext);
}
var nachher = await GcAsync();
Console.WriteLine($"Speicher: vorher {vorher:F1} MB, mit {sitzungen} Sitzungen {nachher:F1} MB, je Sitzung {(nachher - vorher) / sitzungen:F1} MB");
Console.WriteLine(await http.GetStringAsync(URL + "diagnose"));
foreach (var k in offene) await k.CloseAsync();

async Task<double> GcAsync()
{
    var antwort = await http.PostAsync(URL + "diagnose/gc", null);
    var json = await antwort.Content.ReadFromJsonAsync<JsonElement>();
    return json.GetProperty("verwalteterSpeicherMb").GetDouble();
}
