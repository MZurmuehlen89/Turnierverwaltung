using System.Diagnostics;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Einstellungen;
using Fussballturnierverwaltung.GuiTests.Seiten;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Wartung;
using GuiTest.Framework;
using Npgsql;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Startfenster auf einem PC ohne Datenbank (#52): „Auf diesem PC“ richtet den eigenen Server ein, der nur
/// läuft, solange die App geöffnet ist. Braucht die PostgreSQL-Programme des Rechners; der Server entsteht in einem
/// eigenen Datenpfad. <b>Dieser Pfad liegt bewusst außerhalb des Lauf-Ordners</b>: Er enthält Kennwörter
/// (<c>zugang.json</c>, <c>einstellungen.json</c>) und das Serverprotokoll, und der Lauf-Ordner wird bei Fehlschlägen
/// nach GitHub hochgeladen.</summary>
public sealed class EinrichtungTests(TestDatenbank datenbank) : IDisposable
{
    private const string STARTFENSTER = "Turnierverwaltung – Datenbankverbindung";
    private const string HAUPTFENSTER = "Turnierverwaltung";
    private const string VORGABE_VARIABLE = "ConnectionStrings__Standard";

    private readonly string _datenpfad = Path.Combine(Path.GetTempPath(), $"tv-einrichtung-{Guid.NewGuid():N}");
    private AppSession? _sitzung;
    private string? _programme;

    private string Serverdaten => Path.Combine(_datenpfad, "datenbankserver", "daten");

    // PostgreSQL legt die Datei beim Start an und entfernt sie beim geordneten Stoppen.
    private bool ServerLaeuft => File.Exists(Path.Combine(Serverdaten, "postmaster.pid"));

    [Fact]
    public async Task AufDiesemPc_RichtetEin_DerServerLaeuftNurMitDerApp()
    {
        _programme = Path.GetDirectoryName(PostgresWerkzeuge.Standard().Finden("pg_ctl"));
        Assert.SkipWhen(_programme is null, "PostgreSQL-Programme nicht gefunden.");
        await OhneKennwortNichtErreichbar();

        var fenster = Starten();
        fenster.Title.Should().Be(STARTFENSTER);
        fenster.ActivateById("Startfenster.AufDiesemPc");

        // Ohne weitere Schritte öffnet sich das Hauptfenster
        var hauptfenster = _sitzung!.WaitForWindow(HAUPTFENSTER, SitzungOhneVorgabe.StartZeit);
        new Hauptfenster(hauptfenster).Oeffnen(Bereich.Mannschaften);
        ServerLaeuft.Should().BeTrue();

        hauptfenster.Close();
        _sitzung.WaitForExit(TimeSpan.FromSeconds(15)).Should().BeTrue();
        ServerLaeuft.Should().BeFalse("beim Beenden stoppt die App den eigenen Server");

        // K2: Beim nächsten Start erscheint das Startfenster nicht mehr, der Server startet mit
        _sitzung.Dispose();
        _sitzung = null;
        Starten().Title.Should().Be(HAUPTFENSTER);
        ServerLaeuft.Should().BeTrue();
    }

    /// <summary>Die App startet mit der Voreinstellung (localhost:5432) und darf damit keine Datenbank des Rechners
    /// erreichen: Ohne Kennwortdatei muss die Anmeldung scheitern.</summary>
    private async Task OhneKennwortNichtErreichbar()
    {
        // Leer statt fehlend: Zu einem Pfad ohne Ordner wirft Npgsql
        Directory.CreateDirectory(_datenpfad);
        await File.WriteAllTextAsync(OhneKennwortdatei, "", TestContext.Current.CancellationToken);
        var zeichenfolge = new NpgsqlConnectionStringBuilder(Verbindungseinstellung.Zusammensetzen(new DatenbankVerbindung()))
        {
            Passfile = OhneKennwortdatei,
            Pooling = false
        }.ConnectionString;
        var ursache = await Verbindungspruefung.PruefenAsync(zeichenfolge, TestContext.Current.CancellationToken);
        if (ursache is null)
            throw new InvalidOperationException(
                "PostgreSQL auf localhost:5432 lässt die Anmeldung ohne Kennwort zu, die App wird nicht gestartet.");
    }

    private string OhneKennwortdatei => Path.Combine(_datenpfad, "keine-pgpass.conf");

    private FlaUI.Core.AutomationElements.Window Starten()
    {
        if (Environment.GetEnvironmentVariable(VORGABE_VARIABLE) is { Length: > 0 })
            throw new InvalidOperationException($"{VORGABE_VARIABLE} ist gesetzt, die App hätte eine Vorgabe von außen.");
        _sitzung = AppSession.Launch(new AppLaunchOptions(GuiTestUmgebung.AppPfad)
        {
            StartupTimeout = SitzungOhneVorgabe.StartZeit,
            StartupFailureScreenshotPath = Path.Combine(
                datenbank.LaufOrdner, "fehlschlaege", $"app-start-{DateTime.Now:HHmmss-fff}.png"),
            Environment = new Dictionary<string, string>
            {
                ["TURNIERVERWALTUNG_DATENPFAD"] = _datenpfad,
                ["Datenbankserver__Programmordner"] = _programme!,
                ["PGPASSFILE"] = OhneKennwortdatei,
                ["PGPASSWORD"] = "",
                ["Zufall__Seed"] = GuiTestUmgebung.ZUFALLS_SEED,
            },
        });
        return _sitzung.MainWindow;
    }

    public void Dispose()
    {
        if (TestContext.Current.TestState?.Result == TestResult.Failed)
            BelegeSichern();
        _sitzung?.Dispose();
        ServerStoppen();
        try
        {
            if (Directory.Exists(_datenpfad)) Directory.Delete(_datenpfad, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Reste im Temp-Ordner sind harmlos und sollen das Testergebnis nicht verdecken
        }
    }

    /// <summary>Nur Bildschirmfoto und App-Log: nichts, was ein Kennwort enthält.</summary>
    private void BelegeSichern()
    {
        var ordner = Path.Combine(datenbank.LaufOrdner, "fehlschlaege");
        Directory.CreateDirectory(ordner);
        if (_sitzung is { HasExited: false })
            _sitzung.CaptureScreenshot(Path.Combine(ordner, $"einrichtung-{DateTime.Now:HHmmss-fff}.png"));
        var logs = Path.Combine(_datenpfad, "logs");
        if (!Directory.Exists(logs)) return;
        foreach (var log in Directory.EnumerateFiles(logs, "*.log"))
            File.Copy(log, Path.Combine(ordner, $"einrichtung-{Path.GetFileName(log)}"), overwrite: true);
    }

    /// <summary>Nach einem Fehlschlag läuft der Server noch: Die App wurde dann nicht regulär beendet.</summary>
    private void ServerStoppen()
    {
        if (_programme is null || !ServerLaeuft) return;
        var start = new ProcessStartInfo(Path.Combine(_programme, "pg_ctl.exe"))
        {
            UseShellExecute = false,
            ArgumentList = { "stop", "-D", Serverdaten, "-m", "immediate", "-w" }
        };
        using var prozess = Process.Start(start);
        prozess?.WaitForExit(TimeSpan.FromSeconds(30));
    }
}
