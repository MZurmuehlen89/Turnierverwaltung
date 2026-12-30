using Fussballturnierverwaltung.Application.Diagnose;
using Fussballturnierverwaltung.Application.Einstellungen;
using Fussballturnierverwaltung.Application.Zufall;
using Fussballturnierverwaltung.Infrastructure.Erweiterungen;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Praesentation.Helpers;
using Fussballturnierverwaltung.Web;
using Fussballturnierverwaltung.Web.Betrieb;

// Die WinUI-App liest die Fehlerausgabe mit (#52); ohne feste Kodierung gingen Umlaute und „…“ verloren.
if (Console.IsErrorRedirected) Console.OutputEncoding = System.Text.Encoding.UTF8;

// Inhaltsordner = Programmordner: appsettings.json und wwwroot werden auch gefunden, wenn der Server aus einem anderen
// Ordner gestartet wird, später aus der WinUI-App heraus (#795, #52).
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory
});
// Aus dem Build-Ordner liegt die Oberfläche noch im Quellbaum bzw. im Paketordner; ohne diesen Aufruf nur mit
// ASPNETCORE_ENVIRONMENT=Development. Veröffentlicht fehlt das Manifest, dann bewirkt er nichts (#845).
builder.WebHost.UseStaticWebAssets();
// Log wie in WinUI, aber in eigener Datei (turnierverwaltung-web-<Datum>.log) unter dem Datenordner (#795).
var ablaufprotokoll = new Ablaufprotokoll(new EinstellungenService());
builder.Services.AddSingleton(ablaufprotokoll);
ProtokollEinrichtung.Einrichten(builder.Services, builder.Configuration, ablaufprotokoll, "turnierverwaltung-web");
// Nur localhost (#795), mit Freigabe zusätzlich eine Adresse im Netz (#843): Host-Filter fest im Code; Adresse und
// Herkunft prüft WebStart bzw. die Middleware unten.
var netzfehler = Netzbetrieb.Einrichten(builder, TimeProvider.System);
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
// Die Verbindung steht in ConnectionStrings:Standard (appsettings oder Umgebung); WebStart prüft sie vor dem Start.
builder.Services.AddInfrastruktur(builder.Configuration);
builder.Services.AddWebOberflaeche(new Zufallsquelle(builder.Configuration.GetValue<int?>("Zufall:Seed")));

var app = builder.Build();
app.Services.GetRequiredService<DbZugriffsDiagnose>().KollisionenUeberwachen();

if (args.Contains(WebStart.ADMINISTRATOR_LINK))
{
    await using (app) return WebStart.AdressenPruefen(app, netzfehler) == WebStart.ERFOLG ? WebStart.AdministratorLinkAusgeben(app) : WebStart.FEHLER;
}

// Migration und Seed unter der gemeinsamen Sperre (WartungsSperre, #795); ohne Datenbank startet der Server nicht.
if (WebStart.AdressenPruefen(app, netzfehler) != WebStart.ERFOLG || await WebStart.DatenbankVorbereitenAsync(app) != WebStart.ERFOLG)
{
    await app.DisposeAsync();
    return WebStart.FEHLER;
}

app.EndpunkteEinrichten();

// Serilog schreibt nur in die Datei: Die Adresse zusätzlich auf die Konsole, sonst bleibt das Fenster leer.
app.Lifetime.ApplicationStarted.Register(() =>
    Console.WriteLine($"Turnierverwaltung (Web) läuft unter {string.Join(", ", app.Urls)} – Log: {Datenpfade.Logs}"));
return await WebStart.AusfuehrenAsync(app);
