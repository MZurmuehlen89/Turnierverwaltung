using Fussballturnierverwaltung.Application.Diagnose;
using Fussballturnierverwaltung.Application.Zufall;
using Fussballturnierverwaltung.Infrastructure.Erweiterungen;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Wartung;
using Fussballturnierverwaltung.Web;
using Fussballturnierverwaltung.Web.Components;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
// Verbindung wie in WinUI: ConnectionStrings:Standard aus Konfiguration oder Umgebung, sonst die gespeicherte aus den
// Einstellungen. Betrieb ohne Einstellungen (Dienst, pgpass) regelt #795.
builder.Services.AddInfrastruktur(builder.Configuration);
builder.Services.AddWebOberflaeche(new Zufallsquelle(builder.Configuration.GetValue<int?>("Zufall:Seed")));

var app = builder.Build();
app.Services.GetRequiredService<DbZugriffsDiagnose>().KollisionenUeberwachen();

// Prüft und ergänzt die Datenbank wie der WinUI-Start. Die gemeinsame Sperre für zwei gleichzeitig startende Prozesse
// fehlt noch (#795, K7 aus #611): Bis dahin die Web-Oberfläche nicht zeitgleich mit der App gegen eine leere
// Datenbank starten.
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
