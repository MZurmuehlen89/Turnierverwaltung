using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Fussballturnierverwaltung.Testdaten;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Der echte Web-Server als eigener Prozess, einmal je Testlauf (Assembly-Fixture, #796). Das ist der Weg aus
/// dem Betrieb (#795): mit Startprüfungen, Migration und Seed (rund 9 s) in einer eigenen Datenbank je Lauf. Adresse ist
/// ein freier Port auf 127.0.0.1 (der Server erlaubt nur localhost). Konsolenausgabe und Datenordner (Log) liegen im
/// Artefaktordner, damit sie bei einem Fehler mit hochgeladen werden.</summary>
public sealed class WebServer : IAsyncLifetime
{
    private static readonly TimeSpan _bereitFrist = TimeSpan.FromSeconds(90);

    private readonly StringBuilder _konsole = new();
    private readonly Lock _konsoleSperre = new();
    private Process? _prozess;
    private StreamWriter? _konsolendatei;

    public TestDatenbank Datenbank { get; } = new("turnierverwaltung_webtest_", WebTestUmgebung.Grundverbindung);

    public Uri Adresse { get; private set; } = null!;

    /// <summary>Schlüsselring des Servers (#658). Gehört nie in ein Artefakt: Er öffnet Cookies und Zugänge.</summary>
    private static string SchluesselOrdner => Path.Combine(DatenOrdner, "schluessel");

    private static string DatenOrdner => Path.Combine(WebTestUmgebung.ArtefaktOrdner, "server", "daten");

    /// <summary>Arbeitsspeicher des Serverprozesses (Working Set) – nur für die Messung (#797 K5), nie für eine Prüfung.</summary>
    public long ArbeitsspeicherBytes
    {
        get
        {
            _prozess!.Refresh();
            return _prozess.WorkingSet64;
        }
    }

    public async ValueTask InitializeAsync()
    {
        // Belege eines früheren Laufs sollen nicht neben den neuen liegen
        if (Directory.Exists(WebTestUmgebung.ArtefaktOrdner)) Directory.Delete(WebTestUmgebung.ArtefaktOrdner, recursive: true);
        var serverOrdner = Path.Combine(WebTestUmgebung.ArtefaktOrdner, "server");
        Directory.CreateDirectory(serverOrdner);
        _konsolendatei = new StreamWriter(Path.Combine(serverOrdner, "konsole.log")) { AutoFlush = true };

        var port = FreienPortFinden();
        Adresse = new Uri($"http://127.0.0.1:{port}/");
        try
        {
            var uhr = Stopwatch.StartNew();
            _prozess = ProzessStarten();
            await BereitAbwartenAsync();
            // Für die Laufzeitmessung (#796 K4): Der Workflow schreibt die Zeit in die Zusammenfassung
            await File.WriteAllTextAsync(Path.Combine(WebTestUmgebung.ArtefaktOrdner, "serverstart.txt"),
                $"Serverstart bis zur ersten Antwort (Migration und Seed): {uhr.Elapsed.TotalSeconds:0.0} s{Environment.NewLine}");
        }
        catch
        {
            // Scheitert der Start, ist ungewiss, ob xunit die Fixture noch freigibt: Prozess und Datenbank hier wegräumen
            await DisposeAsync();
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_prozess is { HasExited: false }) _prozess.Kill(entireProcessTree: true);
        if (_prozess is not null) await _prozess.WaitForExitAsync();
        _prozess?.Dispose();
        _konsolendatei?.Dispose();
        if (Directory.Exists(SchluesselOrdner)) Directory.Delete(SchluesselOrdner, recursive: true);
        await Datenbank.DisposeAsync();
    }

    private Process ProzessStarten()
    {
        var prozess = new Process { StartInfo = Startangaben("") };
        prozess.OutputDataReceived += (_, e) => KonsoleSchreiben(e.Data);
        prozess.ErrorDataReceived += (_, e) => KonsoleSchreiben(e.Data);
        prozess.Start();
        prozess.BeginOutputReadLine();
        prozess.BeginErrorReadLine();
        return prozess;
    }

    /// <summary>Holt einen Einmal-Link für den Administrator (#658) über den Startbefehl, wie auf einem Rechner ohne die
    /// WinUI-App. Seine Ausgabe geht nicht in <c>konsole.log</c>.</summary>
    public async Task<Uri> AdministratorLinkAsync()
    {
        using var prozess = Process.Start(Startangaben("--administrator-link"))!;
        var fehler = prozess.StandardError.ReadToEndAsync();
        var ausgabe = await prozess.StandardOutput.ReadToEndAsync();
        await prozess.WaitForExitAsync();
        return prozess.ExitCode == 0
            ? new Uri(ausgabe.Trim())
            : throw new InvalidOperationException($"Kein Einmal-Link (Exit-Code {prozess.ExitCode}).\n{await fehler}");
    }

    /// <summary>Server und Startbefehl brauchen dieselbe Adresse und denselben Datenordner.</summary>
    private ProcessStartInfo Startangaben(string befehl)
    {
        var start = new ProcessStartInfo("dotnet", $"\"{WebTestUmgebung.WebDll()}\" {befehl}")
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            // Absichtlich nicht das Programmverzeichnis: Der Server muss seine Dateien selbst finden.
            WorkingDirectory = Path.GetTempPath()
        };
        // Development: Im Build-Ausgabeordner findet MapStaticAssets die Bibliotheks-Assets (blazor.web.js, MudBlazor)
        // nur über das Static-Web-Assets-Manifest, und das liest der Server nur in dieser Umgebung.
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        start.Environment["ASPNETCORE_URLS"] = Adresse.GetLeftPart(UriPartial.Authority);
        start.Environment["ConnectionStrings__Standard"] = Datenbank.Verbindung;
        start.Environment["TURNIERVERWALTUNG_DATENPFAD"] = DatenOrdner;
        start.Environment["Zufall__Seed"] = WebTestUmgebung.ZUFALLS_SEED;
        // Geerbte Portvorgaben würden die Adresse überstimmen oder vom Server als „nicht erlaubt“ abgelehnt
        foreach (var variable in new[] { "HTTP_PORTS", "HTTPS_PORTS", "ASPNETCORE_HTTP_PORTS", "ASPNETCORE_HTTPS_PORTS", "DOTNET_URLS" })
            start.Environment.Remove(variable);
        return start;
    }

    /// <summary>Fragt <c>GET /</c> ab, bis die Startseite antwortet. Endet der Prozess vorher, steht seine Ausgabe in der
    /// Fehlermeldung.</summary>
    private async Task BereitAbwartenAsync()
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        var uhr = Stopwatch.StartNew();
        while (uhr.Elapsed < _bereitFrist)
        {
            if (_prozess!.HasExited)
                throw new InvalidOperationException(
                    $"Der Web-Server hat sich mit Exit-Code {_prozess.ExitCode} beendet.\n{KonsoleText()}");
            if (await StartseiteErreichbarAsync(http)) return;
            await Task.Delay(500);
        }
        throw new TimeoutException($"Der Web-Server war nach {_bereitFrist.TotalSeconds:0} s nicht bereit.\n{KonsoleText()}");
    }

    private async Task<bool> StartseiteErreichbarAsync(HttpClient http)
    {
        try
        {
            using var antwort = await http.GetAsync(Adresse);
            return antwort.StatusCode == HttpStatusCode.OK;
        }
        catch (HttpRequestException)
        {
            return false; // Der Server lauscht noch nicht
        }
        catch (TaskCanceledException)
        {
            return false; // Migration und Seed laufen noch
        }
    }

    private void KonsoleSchreiben(string? zeile)
    {
        if (zeile is null) return;
        lock (_konsoleSperre)
        {
            _konsole.AppendLine(zeile);
            _konsolendatei?.WriteLine(zeile);
        }
    }

    private string KonsoleText()
    {
        lock (_konsoleSperre) return _konsole.ToString();
    }

    private static int FreienPortFinden()
    {
        var lauscher = new TcpListener(IPAddress.Loopback, 0);
        lauscher.Start();
        try { return ((IPEndPoint)lauscher.LocalEndpoint).Port; }
        finally { lauscher.Stop(); }
    }
}
