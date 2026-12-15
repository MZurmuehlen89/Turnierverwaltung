using Fussballturnierverwaltung.Application.Diagnose;
using Fussballturnierverwaltung.Application.Einstellungen;
using Fussballturnierverwaltung.Application.Zufall;
using Fussballturnierverwaltung.Infrastructure.Erweiterungen;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Wartung;
using Fussballturnierverwaltung.Praesentation.Helpers;
using Fussballturnierverwaltung.Web;
using Fussballturnierverwaltung.Web.Components;

var builder = WebApplication.CreateBuilder(args);
// Log wie in WinUI, aber in eigener Datei (turnierverwaltung-web-<Datum>.log) unter dem Datenordner (#795).
var ablaufprotokoll = new Ablaufprotokoll(new EinstellungenService());
builder.Services.AddSingleton(ablaufprotokoll);
ProtokollEinrichtung.Einrichten(builder.Services, builder.Configuration, ablaufprotokoll, "turnierverwaltung-web");
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
// Verbindung wie in WinUI: ConnectionStrings:Standard aus Konfiguration oder Umgebung, sonst die gespeicherte aus den
// Einstellungen. Betrieb ohne Einstellungen (Dienst, pgpass) regelt #795.
builder.Services.AddInfrastruktur(builder.Configuration);
builder.Services.AddWebOberflaeche(new Zufallsquelle(builder.Configuration.GetValue<int?>("Zufall:Seed")));

var app = builder.Build();
app.Services.GetRequiredService<DbZugriffsDiagnose>().KollisionenUeberwachen();

// Prüft und ergänzt die Datenbank wie der WinUI-Start, unter der gemeinsamen Sperre (WartungsSperre, #795).
using (var scope = app.Services.CreateScope())
{
    using var vorgang = app.Logger.Vorgang("Datenbank prüfen und ergänzen");
    await scope.ServiceProvider.GetRequiredService<DatenbankWartungService>().PruefenUndErgaenzenAsync();
}

if (!app.Environment.IsDevelopment())
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

await app.RunAsync();
