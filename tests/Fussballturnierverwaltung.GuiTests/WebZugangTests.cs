using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using GuiTest.Framework;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Web-Zugang und Rückfrage beim Beenden (#52, K3 und K7) mit dem echten Web-Server neben der App: Er läuft
/// genau so lange wie sie, auch bei einem Absturz. Das Web-Programm baut das Testprojekt mit.</summary>
public sealed class WebZugangTests(TestDatenbank datenbank) : IDisposable
{
    private const string RUECKFRAGE = "Programm beenden?";

    // Erster Start: Die App legt die Datenbank samt Seed an; der Web-Server braucht danach nur Sekunden
    private static readonly TimeSpan _startzeit = TimeSpan.FromMinutes(2);

    private readonly string _datenpfad = Path.Combine(Path.GetTempPath(), $"tv-webzugang-{Guid.NewGuid():N}");
    private readonly int _port = FreierPort();
    private AppSession? _sitzung;

    private string Adresse => $"http://localhost:{_port}";

    [Fact]
    public void Web_LaeuftGenauSolangeDieApp_UndBeimBeendenWirdGefragt()
    {
        var fenster = Starten();
        var hauptfenster = new Hauptfenster(fenster);

        // K7 ohne Web-Zugang: ungespeicherte Eingaben
        var mannschaften = hauptfenster.MannschaftenOeffnen();
        mannschaften.Neu();
        mannschaften.NameEingeben("Nicht gespeichert");
        Abbrechen(fenster, SchliessenUndFragen(fenster, BeendenRueckfrage.UNGESPEICHERT));
        mannschaften.Abbrechen();
        hauptfenster.WarteBisRuhig();

        // K3 (a): Einschalten
        hauptfenster.Oeffnen(Bereich.WebZugang);
        fenster.FindById("WebZugang.Schalter").Patterns.Toggle.Pattern.Toggle();
        Wait.Until(() => fenster.TryFindById("WebZugang.Adresse")?.NameOrEmpty() == Adresse, _startzeit,
            "Web-Zugang bereit");
        ServerAntwortet().Should().BeTrue();
        fenster.TryFindById("WebZugang.ImBrowserOeffnen").Should().NotBeNull();
        // #843 K11: Die Freigabe im Netz ist noch gesperrt
        fenster.FindById("WebZugang.Netz.Beschreibung").NameOrEmpty().Should().Be("Noch nicht verfügbar.");
        fenster.FindById("WebZugang.Netz.Schalter").IsEnabled.Should().BeFalse();

        // K7: „Abbrechen“ lässt App und Server weiterlaufen
        Abbrechen(fenster, SchliessenUndFragen(fenster, BeendenRueckfrage.WEB_ZUGANG));
        _sitzung!.HasExited.Should().BeFalse();
        ServerAntwortet().Should().BeTrue();

        // K3 (c): Beenden
        SchliessenUndFragen(fenster, BeendenRueckfrage.WEB_ZUGANG).Confirm();
        _sitzung.WaitForExit(TimeSpan.FromSeconds(15)).Should().BeTrue();
        ServerEndet();

        // K3 (b): Beim nächsten Start läuft der Server ohne Zutun mit
        _sitzung.Dispose();
        _sitzung = null;
        Starten();
        Wait.Until(ServerAntwortet, _startzeit, "Web-Server nach dem Neustart");

        // K3 (c): Absturz – nur die App wird beendet, nicht ihr Prozessbaum
        using (var app = Process.GetProcessById(_sitzung!.ProcessId))
        {
            app.Kill();
            app.WaitForExit();
        }
        ServerEndet();
    }

    private Window Starten()
    {
        _sitzung = AppSession.Launch(new AppLaunchOptions(GuiTestUmgebung.AppPfad)
        {
            StartupTimeout = _startzeit,
            StartupFailureScreenshotPath = Path.Combine(
                datenbank.LaufOrdner, "fehlschlaege", $"app-start-{DateTime.Now:HHmmss-fff}.png"),
            Environment = new Dictionary<string, string>
            {
                ["ConnectionStrings__Standard"] = datenbank.Verbindung,
                ["TURNIERVERWALTUNG_DATENPFAD"] = _datenpfad,
                ["Web__Programm"] = WebProgramm(),
                ["Web__Port"] = _port.ToString(CultureInfo.InvariantCulture),
                ["Zufall__Seed"] = GuiTestUmgebung.ZUFALLS_SEED,
            },
        });
        return _sitzung.MainWindow;
    }

    /// <summary>Schließt das Hauptfenster und prüft die eine Rückfrage, die darauf kommt.</summary>
    private static Dialog SchliessenUndFragen(Window fenster, string text)
    {
        fenster.Close();
        var dialog = Dialog.WaitFor(fenster, RUECKFRAGE);
        dialog.Element.FindAllDescendants(cf => cf.ByControlType(ControlType.Text))
            .Select(t => t.NameOrEmpty()).Should().Contain(text);
        dialog.Element.FindById("PrimaryButton").NameOrEmpty().Should().Be(BeendenRueckfrage.TROTZDEM_BEENDEN);
        Dialog.FindOpen(fenster).Should().ContainSingle();
        return dialog;
    }

    private static void Abbrechen(Window fenster, Dialog dialog)
    {
        dialog.Close();
        Wait.Until(() => Dialog.FindOpen(fenster).Count == 0, Wait.DefaultTimeout, "Rückfrage geschlossen");
    }

    private bool ServerAntwortet()
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        try
        {
            using var antwort = http.Send(new HttpRequestMessage(HttpMethod.Get, Adresse));
            return antwort.IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return false;
        }
    }

    private void ServerEndet() =>
        Wait.Until(() => !ServerAntwortet(), TimeSpan.FromSeconds(15), "Web-Server mit der App beendet");

    private static string WebProgramm() =>
        Path.Combine(GuiTestUmgebung.RepoWurzel, "src", "Fussballturnierverwaltung.Web", "bin", "Debug", "net10.0",
            "Fussballturnierverwaltung.Web.exe");

    private static int FreierPort()
    {
        using var lauscher = new TcpListener(IPAddress.Loopback, 0);
        lauscher.Start();
        return ((IPEndPoint)lauscher.LocalEndpoint).Port;
    }

    public void Dispose()
    {
        if (TestContext.Current.TestState?.Result == TestResult.Failed)
            BelegeSichern();
        _sitzung?.Dispose();
        try
        {
            if (Directory.Exists(_datenpfad)) Directory.Delete(_datenpfad, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Reste im Temp-Ordner sind harmlos und sollen das Testergebnis nicht verdecken
        }
    }

    /// <summary>Bildschirmfoto und die Logs von App und Web-Server; die Einstellungsdatei bleibt draußen.</summary>
    private void BelegeSichern()
    {
        var ordner = Path.Combine(datenbank.LaufOrdner, "fehlschlaege");
        Directory.CreateDirectory(ordner);
        if (_sitzung is { HasExited: false })
            _sitzung.CaptureScreenshot(Path.Combine(ordner, $"webzugang-{DateTime.Now:HHmmss-fff}.png"));
        var logs = Path.Combine(_datenpfad, "logs");
        if (!Directory.Exists(logs)) return;
        foreach (var log in Directory.EnumerateFiles(logs, "*.log"))
            File.Copy(log, Path.Combine(ordner, $"webzugang-{Path.GetFileName(log)}"), overwrite: true);
    }
}
