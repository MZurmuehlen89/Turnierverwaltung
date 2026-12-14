using MudBlazor.Services;
using Microsoft.FluentUI.AspNetCore.Components;
using Fussballturnierverwaltung.Application;
using Fussballturnierverwaltung.Application.Diagnose;
using Fussballturnierverwaltung.Application.Zufall;
using Fussballturnierverwaltung.Infrastructure.Erweiterungen;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Wartung;
using Fussballturnierverwaltung.Praesentation;
using Fussballturnierverwaltung.Praesentation.Helpers;
using Fussballturnierverwaltung.Web.Components;
using Fussballturnierverwaltung.Web.Sitzung;

namespace Fussballturnierverwaltung.Web;

/// <summary>Spike #789 (Wegwerf-Code). Frage e): der Aufbau des Servers als Methode, damit ihn derselbe Code
/// eigenständig (Variante 2, <c>Program</c>) und im WinUI-Prozess (Variante 1, <c>App.WebImProzessStarten</c>) startet.</summary>
public static class WebServer
{
    public static async Task<WebApplication> ErstellenAsync(WebApplicationOptions optionen, Action<WebApplicationBuilder>? anpassen = null)
    {
        var builder = WebApplication.CreateBuilder(optionen);
        anpassen?.Invoke(builder);

        builder.Services.AddRazorComponents().AddInteractiveServerComponents(o =>
        {
            o.DetailedErrors = builder.Environment.IsDevelopment();
            // Für die Nachweise zu K2: getrennte Sitzungen sollen nicht 3 Minuten warten, bis sie freigegeben werden
            o.DisconnectedCircuitRetentionPeriod = TimeSpan.FromSeconds(builder.Configuration.GetValue("Spike:HaltezeitSekunden", 180));
        });

        builder.Services.AddSingleton(new Ablaufprotokoll(new Fussballturnierverwaltung.Application.Einstellungen.EinstellungenService()));
        builder.Services.AddInfrastruktur(builder.Configuration);
        builder.Services.AddSingleton(new Zufallsquelle(builder.Configuration.GetValue<int?>("Zufall:Seed")));
        builder.Services.AddFachdienste();
        builder.Services.AddPraesentation();
        builder.Services.AddSingleton(new WappenAblage { AlsDataUri = builder.Configuration.GetValue("Spike:WappenDataUri", false) });
        builder.Services.AddScoped<OberflaechenVariante>();
        builder.Services.AddMudServices();
        builder.Services.AddFluentUIComponents();
        builder.Services.AddSitzungsdienste(builder.Configuration.GetValue("Spike:Singletons", false));
        var verzoegerung = builder.Configuration.GetValue("Spike:VerzoegerungMs", 0);
        builder.Services.ConfigureDbContext<Fussballturnierverwaltung.Infrastructure.Persistenz.TurnierverwaltungDbContext>(
            (_, o) => { if (verzoegerung > 0) o.AddInterceptors(new SpikeVerzoegerung(verzoegerung)); });

        var app = builder.Build();
        app.Logger.LogWarning("Spike: Singletons={Singletons}, Verzögerung je Abfrage={Ms} ms",
            builder.Configuration.GetValue("Spike:Singletons", false), verzoegerung);

        app.Services.GetRequiredService<DbZugriffsDiagnose>().KollisionenUeberwachen();
        using (var scope = app.Services.CreateScope())
        {
            app.Logger.LogInformation("Datenbank: {Ziel}", scope.ServiceProvider.GetRequiredService<DatenbankWartungService>().Verbindungsziel());
            using var vorgang = app.Logger.Vorgang("Datenbank prüfen und ergänzen");
            await scope.ServiceProvider.GetRequiredService<DatenbankWartungService>().PruefenUndErgaenzenAsync();
        }
        SpikeVerzoegerung.Aktiv = true;

        if (!app.Environment.IsDevelopment())
            app.UseExceptionHandler("/Error", createScopeForErrors: true);
        app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
        app.UseAntiforgery();

        app.MapStaticAssets();
        app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

        // Nachweise zu K2/K3: offene Sitzungen, Seiten-Scopes, Aktivierungen je Sitzung und Seite, Renders, Speicher
        app.MapGet("/wappen/{schluessel}", (string schluessel, HttpContext http, WappenAblage ablage) => ablage.Ausliefern(schluessel, http));
        app.MapGet("/diagnose", () => Results.Json(new
        {
            SpikeZaehler.OffeneSitzungen,
            SpikeZaehler.OffeneSeitenScopes,
            SpikeZaehler.Aktivierungen,
            SpikeZaehler.Renders,
            OffeneVorgaenge = AblaufVorgang.OffeneBeschreiben(),
            TaktEingereiht = SpikeZaehler.TaktEingereiht,
            TaktAusgefuehrt = SpikeZaehler.TaktAusgefuehrt,
            Prozess = Environment.ProcessPath,
            VerwalteterSpeicherMb = GC.GetTotalMemory(forceFullCollection: false) / 1024 / 1024,
            ArbeitssatzMb = Environment.WorkingSet / 1024 / 1024,
        }));
        app.MapPost("/spike/testdaten", async () =>
        {
            var verzoegert = SpikeVerzoegerung.Aktiv;
            SpikeVerzoegerung.Aktiv = false;
            try { return Results.Json(await SpikeTestdaten.AnlegenAsync(app.Services, app.Logger)); }
            finally { SpikeVerzoegerung.Aktiv = verzoegert; }
        });
        app.MapPost("/diagnose/gc", () =>
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            return Results.Json(new { VerwalteterSpeicherMb = GC.GetTotalMemory(true) / 1024.0 / 1024.0 });
        });



        return app;
    }
}
