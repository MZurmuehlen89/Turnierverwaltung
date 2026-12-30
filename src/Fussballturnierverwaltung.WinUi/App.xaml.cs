using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Application.Einstellungen;
using Fussballturnierverwaltung.Application.ImportExport;
using Fussballturnierverwaltung.Application.Ranglisten;
using Fussballturnierverwaltung.Application.Simulation;
using Fussballturnierverwaltung.Application.Spiele;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Application.Stammdaten;
using Fussballturnierverwaltung.Application.Statistiken;
using Fussballturnierverwaltung.Application.Tabelle;
using Fussballturnierverwaltung.Application.Turnierbaum;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Webzugang;
using Fussballturnierverwaltung.Application.Zufall;
using Fussballturnierverwaltung.Infrastructure.Erweiterungen;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Wartung;
using Fussballturnierverwaltung.Infrastructure.Webzugang;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.Helpers;
using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.WinUi.Dialoge;
using Fussballturnierverwaltung.WinUi.Helpers;
using Fussballturnierverwaltung.WinUi.ViewModels;
using Fussballturnierverwaltung.WinUi.Views;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.UI.Xaml;
using Npgsql;
using Serilog;
using System.Reflection;

namespace Fussballturnierverwaltung.WinUi;

/// <summary>Fundament (#280): DI-/Seed-Aufbau analog zu Fussballturnierverwaltung.Wpf\App.xaml.cs. Fach-
/// Services/Validatoren/ViewModels werden erst mit der jeweiligen View (#281–#290) ergänzt.</summary>
public partial class App : global::Microsoft.UI.Xaml.Application
{
    private Window? _window;

    /// <summary>Für Seiten, die beim Fensterfokus nachsehen (#843).</summary>
    internal Window? Hauptfenster => _window;
#pragma warning disable S4487 // Nie gelesen: Das Feld hält den Mutex für die Laufzeit der App
    private Mutex? _laeuft;
#pragma warning restore S4487
    private IHost _host = null!;

    public App()
    {
        InitializeComponent();

        // Diagnose für sporadische, nicht-reproduzierbare Abstürze beim App-Beenden (z.B. gemeldeter
        // JIT-Debugger-Dialog mit COMException 0x8000FFFF ohne Stacktrace) — schreibt UNABHÄNGIG von
        // Serilog (das bei einem harten nativen Absturz während des Shutdowns evtl. nicht mehr flusht)
        // synchron+direkt in eine eigene Datei, damit der nächste Vorfall einen echten Stacktrace
        // hinterlässt statt nur den generischen OS-Dialog.
        UnhandledException += (_, e) => CrashDiagnoseSchreiben("Application.UnhandledException", e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            CrashDiagnoseSchreiben("AppDomain.UnhandledException", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) =>
            CrashDiagnoseSchreiben("TaskScheduler.UnobservedTaskException", e.Exception);
    }

    private static void CrashDiagnoseSchreiben(string quelle, Exception? ex)
    {
        try
        {
            var pfad = Path.Combine(Datenpfade.Logs, "crash-diagnose.log");
            Directory.CreateDirectory(Path.GetDirectoryName(pfad)!);
            File.AppendAllText(pfad,
                $"{DateTimeOffset.Now:O} [{quelle}]{Environment.NewLine}{ex}{Environment.NewLine}{Environment.NewLine}");
        }
        catch { /* Diagnose darf den eigentlichen Absturz nicht verdecken oder selbst werfen */ }
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        // Solange sie besteht, weiß der Installer, dass die App läuft (AppMutex in build/Installer.iss, #52)
        _laeuft = new Mutex(initiallyOwned: false, "Turnierverwaltung.App");
        OberflaechenTaktHinterlegen();
        _host = HostErstellen();
        FestenSeedWarnen();
        _host.Services.GetRequiredService<DbZugriffsDiagnose>().KollisionenUeberwachen();

        if (!await DatenbankVorbereitenAsync()) return;

        HauptfensterZeigen();
    }

    /// <summary>Muss vor dem ersten ViewModel geschehen (#610): <see cref="OberflaechenTakt"/> reiht in die
    /// <c>DispatcherQueue</c> des aufrufenden UI-Threads ein, mit der bisherigen Priorität.</summary>
    private static void OberflaechenTaktHinterlegen() =>
        OberflaechenTakt.Hinterlegen((aktion, imLeerlauf) =>
        {
            // Ohne DispatcherQueue (fremder Thread) auf den Synchronisationskontext zurückfallen, statt die Aktion
            // stillschweigend zu verwerfen (Spike #789, c35b0f54; #794)
            if (Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread() is { } warteschlange)
                warteschlange.TryEnqueue(
                    imLeerlauf ? Microsoft.UI.Dispatching.DispatcherQueuePriority.Low
                               : Microsoft.UI.Dispatching.DispatcherQueuePriority.Normal,
                    () => aktion());
            else SynchronizationContext.Current?.Post(_ => aktion(), null);
        });

    private static IHost HostErstellen()
    {
        // Vor dem Host: Serilog braucht den Schalter schon beim Aufbau (#413).
        var ablaufprotokoll = new Ablaufprotokoll(new EinstellungenService());

        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddSingleton(ablaufprotokoll);
        ProtokollEinrichtung.Einrichten(builder.Services, builder.Configuration, ablaufprotokoll, "turnierverwaltung");
        builder.Services.AddInfrastruktur(builder.Configuration);
        EntwicklungsWebProgrammEinstellen(builder.Configuration);

        // Fester Seed nur für GUI-Tests (#519, #494), sonst bleibt Zufall wie bisher
        var zufallsquelle = new Zufallsquelle(builder.Configuration.GetValue<int?>("Zufall:Seed"));
        builder.Services.AddAnwendung(zufallsquelle);

        return builder.Build();
    }

    // Nur der Debug-Bau trägt den Ausgabeordner des Web-Projekts (csproj): Dann braucht F5 keinen Ordner web (#845)
    private static void EntwicklungsWebProgrammEinstellen(IConfiguration konfiguration)
    {
        var binOrdner = typeof(App).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "WebAusgabeordner")?.Value;
        if (binOrdner is not null && konfiguration[WebServerProzess.PROGRAMM_SCHLUESSEL] is null)
            konfiguration[WebServerProzess.PROGRAMM_SCHLUESSEL] = EntwicklungsWebProgramm.Neuestes(binOrdner);
    }

    private void FestenSeedWarnen()
    {
        if (_host.Services.GetRequiredService<Zufallsquelle>().FesterSeed is { } seed)
            Log.Warning("Fester Zufalls-Seed {Seed} aktiv (Zufall:Seed): Auslosungen und Simulationen wiederholen sich.", seed);
    }

    private void HauptfensterZeigen()
    {
        _window = new MainWindow(
            _host.Services.GetRequiredService<MainViewModel>(),
            _host.Services.GetRequiredService<ThemeService>(),
            _host.Services.GetRequiredService<DialogService>(),
            _host.Services.GetRequiredService<BeendenRueckfrage>());
        _window.Closed += (_, _) => EigeneDiensteStoppen();
        _window.Activate();
        // Ohne zu warten: Die App ist sofort bedienbar, den Stand zeigt die Seite „Web-Zugang“ (#52, K3)
        _ = _host.Services.GetRequiredService<WebZugang>().BeimStartAsync();
        // Das Startfenster (#49) lief ohne Hauptfenster – ab jetzt beendet das Schließen des letzten Fensters die App.
        DispatcherShutdownMode = DispatcherShutdownMode.OnLastWindowClose;
    }

    /// <summary>Issue #370: legt die Datenbank bei Bedarf an, spielt fehlende Migrationen ein und ergänzt fehlende
    /// Stammdaten. Kommt keine Verbindung zustande oder startet der eigene Server nicht (#52), öffnet sich das
    /// Startfenster (#49), bis die Datenbank erreichbar ist oder der Nutzer beendet. Andere Fehler (oder eine von außen
    /// vorgegebene Verbindung) enden wie bisher mit einer nativen Meldung, weil es noch kein Hauptfenster und damit
    /// keinen ContentDialog gibt.</summary>
    private async Task<bool> DatenbankVorbereitenAsync()
    {
        while (true)
        {
            var fehler = await DatenbankPruefenAsync();
            if (fehler is null) return true;

            var einstellung = _host.Services.GetRequiredService<Verbindungseinstellung>();
            var ursache = einstellung.IstVorgegeben ? null : UrsacheFuerStartfenster(fehler, einstellung);
            if (ursache is null)
            {
                FehlerMeldenUndBeenden(fehler);
                return false;
            }
            if (!await StartfensterZeigenAsync(ursache, einstellung))
            {
                Beenden();
                return false;
            }
            einstellung.GespeicherteUebernehmen();
        }
    }

    /// <returns><c>null</c>, wenn das Startfenster bei diesem Fehler nicht hilft (etwa eine fehlerhafte
    /// Migration).</returns>
    private static string? UrsacheFuerStartfenster(Exception fehler, Verbindungseinstellung einstellung)
    {
        if (fehler is DatenbankEinrichtungException) return fehler.Message;
        if (Verbindungspruefung.VerbindungsfehlerFinden(fehler) is not { } verbindungsfehler) return null;
        return Verbindungspruefung.Ursache(
            verbindungsfehler, new NpgsqlConnectionStringBuilder(einstellung.Verbindungszeichenfolge()));
    }

    private async Task<Exception?> DatenbankPruefenAsync()
    {
        using var scope = _host.Services.CreateScope();
        try
        {
            await EigenenServerStartenAsync();
            await scope.ServiceProvider.GetRequiredService<DatenbankWartungService>().PruefenUndErgaenzenAsync();
            return null;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Datenbank konnte beim Start nicht vorbereitet werden.");
            return ex;
        }
    }

    /// <summary>Mit dem eigenen Server (#52) läuft die Datenbank nur, solange die App geöffnet ist.</summary>
    private async Task EigenenServerStartenAsync()
    {
        var einstellung = _host.Services.GetRequiredService<Verbindungseinstellung>();
        if (!einstellung.IstVorgegeben && einstellung.Anzeigen().EigenerServer)
            await _host.Services.GetRequiredService<IDatenbankEinrichtung>().StartenAsync();
    }

    /// <summary>Web-Server und eigener Datenbankserver (#52), in dieser Reihenfolge; ohne sie tut das nichts. Auch vor
    /// einem Neustart: Er beendet den Prozess ohne <c>Window.Closed</c>. Blockierend: Nach dem letzten Fenster endet der Prozess, ein <c>await</c> liefe nicht mehr zu Ende;
    /// <c>Task.Run</c>, damit nichts auf den blockierten UI-Thread wartet.</summary>
    internal void EigeneDiensteStoppen()
    {
        var web = _host.Services.GetRequiredService<IWebServer>();
        var einrichtung = _host.Services.GetRequiredService<IDatenbankEinrichtung>();
#pragma warning disable S4462 // Bewusst blockierend, siehe Kommentar oben
        Task.Run(async () =>
        {
            await web.BeendenAsync();
            await einrichtung.BeendenAsync();
        }).GetAwaiter().GetResult();
#pragma warning restore S4462
    }

    /// <summary>Beenden ohne Hauptfenster: Ein beim Start hochgefahrener eigener Server wird mit gestoppt.</summary>
    private void Beenden()
    {
        EigeneDiensteStoppen();
        Exit();
    }

    private async Task<bool> StartfensterZeigenAsync(string ursache, Verbindungseinstellung einstellung)
    {
        // Ohne Hauptfenster ist das Startfenster das letzte – sein Schließen darf die App nicht schon beenden.
        DispatcherShutdownMode = DispatcherShutdownMode.OnExplicitShutdown;
        using var scope = _host.Services.CreateScope();
        var einrichtung = scope.ServiceProvider.GetRequiredService<EinrichtungViewModel>();
        einrichtung.Beginnen(einstellung.Anzeigen(), ursache);
        var fenster = new VerbindungsFenster(
            einrichtung, scope.ServiceProvider.GetRequiredService<VerbindungsFormularViewModel>(), ursache,
            _host.Services.GetRequiredService<ThemeService>().AktuellerModus);
        fenster.Activate();
        return await fenster.ErgebnisAsync;
    }

    private void FehlerMeldenUndBeenden(Exception fehler)
    {
        var (server, datenbank) = VerbindungszielOderUnbekannt();
        NativeMeldung.FehlerAnzeigen(
            "Turnierverwaltung – Datenbankfehler",
            $"Die Datenbank konnte nicht geöffnet oder eingerichtet werden.\n\n"
            + $"Server: {server}\nDatenbank: {datenbank}\n\n"
            + $"Ursache: {fehler.GetBaseException().Message}\n\n"
            + $"Details stehen im Log:\n{Datenpfade.Logs}\n\n"
            + "Die Anwendung wird beendet.");
        Beenden();
    }

    // Die Meldung darf nicht selbst scheitern, etwa wenn schon der Aufbau des DbContext der Fehler war.
    private (string Server, string Datenbank) VerbindungszielOderUnbekannt()
    {
        try
        {
            using var scope = _host.Services.CreateScope();
            return scope.ServiceProvider.GetRequiredService<DatenbankWartungService>().Verbindungsziel();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Verbindungsziel für die Fehlermeldung nicht ermittelbar.");
            return ("(unbekannt)", "(unbekannt)");
        }
    }
}
