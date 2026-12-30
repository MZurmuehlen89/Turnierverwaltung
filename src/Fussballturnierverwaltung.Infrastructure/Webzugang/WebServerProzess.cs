using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using Fussballturnierverwaltung.Application.Einstellungen;
using Fussballturnierverwaltung.Application.Webzugang;
using Fussballturnierverwaltung.Infrastructure.Datenbankserver;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Fussballturnierverwaltung.Infrastructure.Webzugang;

/// <summary>Startet den Web-Server neben der App (#52): das Programm aus der Konfiguration (Entwicklung, Tests), sonst
/// <c>web\Fussballturnierverwaltung.Web.exe</c> (so liefert ihn der Installer). Er lauscht nur auf localhost und bekommt
/// die Verbindung der App als Umgebungsvariable, nie auf der Befehlszeile – die ist für andere Programme sichtbar.</summary>
public sealed class WebServerProzess(
    Verbindungseinstellung verbindung, IConfiguration konfiguration, string anwendungsordner, string datenordner,
    ILogger<WebServerProzess> logger) : IWebServer, IDisposable
{
    public const string PROGRAMM_SCHLUESSEL = WebProgramm.SCHLUESSEL;
    public const string PORT_SCHLUESSEL = "Web:Port";
    public const int STANDARDPORT = 5080;
    public const string PROGRAMMNAME = WebProgramm.NAME;
    private const int HOECHSTE_FEHLERZEILEN = 10;

    // Beim ersten Start spielt der Server Migrationen und Stammdaten selbst ein, falls die App es noch nicht tat.
    private static readonly TimeSpan _startzeit = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan _pruefabstand = TimeSpan.FromMilliseconds(200);

    private ProzessBindung? _bindung;
    private Lauf? _lauf;

    public async Task<WebServerLauf> StartenAsync(Netzzugang? netz = null, CancellationToken abbruch = default)
    {
        await BeendenAsync();
        var programm = ProgrammFinden();
        var port = FreienPortLesen();
        if (netz is not null && !PortSuche.IstFrei(netz.Port))
            throw new WebServerException($"Der Port {netz.Port} ist belegt. Bitte das Programm beenden, das ihn benutzt.");
        var lauf = Vorbereiten(programm, $"http://localhost:{port}", netz);
        lauf.Prozess.Start();
        _lauf = lauf;
        try
        {
            Anbinden(lauf);
            await BereitAbwartenAsync(lauf, abbruch);
        }
        catch (Exception ex)
        {
            if (ex is WebServerException) logger.LogError("Der Web-Server startet nicht. {Ursache}", ex.Message);
            await BeendenAsync(lauf);
            throw;
        }
        logger.LogInformation("Der Web-Server läuft unter {Adresse}.", lauf.Adresse);
        return new WebServerLauf(lauf.Adresse, EndeAbwartenAsync(lauf));
    }

    public Task BeendenAsync() => _lauf is { } lauf ? BeendenAsync(lauf) : Task.CompletedTask;

    /// <summary>Wirkt wie das Ende der App: Windows beendet den Server mit dem Auftragsobjekt.</summary>
    public void Dispose()
    {
        if (OperatingSystem.IsWindows()) _bindung?.Dispose();
    }

    // Nur diesen Lauf: Ein abgebrochener Start räumt erst auf, wenn vielleicht schon der nächste läuft. Auch ein zweiter
    // Aufruf wartet auf das Ende, sonst fände ein gleich folgender Start den Port noch belegt.
    private static async Task BeendenAsync(Lauf lauf)
    {
        if (!lauf.VonDerAppBeendet)
        {
            lauf.VonDerAppBeendet = true;
            // Ohne Vorwarnung: Gespeichert wird in Transaktionen, es bleibt nichts Halbes zurück.
            lauf.Prozess.Kill(entireProcessTree: true);
        }
        await lauf.Prozess.WaitForExitAsync();
    }

    private string ProgrammFinden() =>
        WebProgramm.Finden(konfiguration, anwendungsordner)
        ?? throw new WebServerException(
            $"Das Web-Programm fehlt: {WebProgramm.Ausgeliefert(anwendungsordner)} gibt es nicht.");

    private int FreienPortLesen()
    {
        var port = STANDARDPORT;
        if (konfiguration[PORT_SCHLUESSEL] is { } eintrag
            && !int.TryParse(eintrag, NumberStyles.None, CultureInfo.InvariantCulture, out port))
            throw new WebServerException($"Die Einstellung „{PORT_SCHLUESSEL}“ ist keine Portnummer: {eintrag}");

        // Vorher prüfen: Antwortete dort ein fremdes Programm, gälte der Server sonst als bereit.
        return PortSuche.IstFrei(port)
            ? port
            : throw new WebServerException(
                $"Der Port {port} ist belegt. Bitte das Programm beenden, das ihn benutzt, oder unter "
                + $"„{PORT_SCHLUESSEL}“ einen anderen Port einstellen.");
    }

    private Lauf Vorbereiten(string programm, string adresse, Netzzugang? netz)
    {
        var start = new ProcessStartInfo(programm)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(programm)!,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        start.ArgumentList.Add("--urls");
        start.ArgumentList.Add(adresse);
        start.Environment["ConnectionStrings__Standard"] = verbindung.Verbindungszeichenfolge();
        start.Environment[Datenpfade.UMGEBUNGSVARIABLE] = datenordner;
        NetzUebergeben(start, netz);

        var lauf = new Lauf(new Process { StartInfo = start }, adresse);
        lauf.Prozess.ErrorDataReceived += (_, e) =>
        {
            if (!string.IsNullOrWhiteSpace(e.Data) && lauf.Fehlerausgabe.Count < HOECHSTE_FEHLERZEILEN)
                lauf.Fehlerausgabe.Enqueue(e.Data);
        };
        return lauf;
    }

    // Geerbte Angaben weg: Ins Netz geht der Server nur, wenn die App es sagt
    private static void NetzUebergeben(ProcessStartInfo start, Netzzugang? netz)
    {
        foreach (var name in start.Environment.Keys.Where(k => k.StartsWith("Netz__", StringComparison.OrdinalIgnoreCase)).ToList())
            start.Environment.Remove(name);
        foreach (var (name, wert) in netz?.Umgebung() ?? new Dictionary<string, string>()) start.Environment[name] = wert;
    }

    private void Anbinden(Lauf lauf)
    {
        if (OperatingSystem.IsWindows()) (_bindung ??= new ProzessBindung()).Binden(lauf.Prozess);
        // Beide Ströme leeren, sonst bleibt der Server an einem vollen Puffer stehen
        lauf.Prozess.BeginOutputReadLine();
        lauf.Prozess.BeginErrorReadLine();
    }

    private async Task BereitAbwartenAsync(Lauf lauf, CancellationToken abbruch)
    {
        using var handler = new HttpClientHandler { UseProxy = false };
        using var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(5) };
        var uhr = Stopwatch.StartNew();
        while (true)
        {
            abbruch.ThrowIfCancellationRequested();
            if (lauf.Prozess.HasExited)
            {
                await lauf.Prozess.WaitForExitAsync(abbruch); // erst danach ist die Fehlerausgabe vollständig
                throw new WebServerException(Ursache(lauf));
            }
            if (await AntwortetAsync(http, lauf.Adresse, abbruch)) return;
            if (uhr.Elapsed > _startzeit)
                throw new WebServerException(
                    $"Der Web-Server antwortet nach {_startzeit.TotalMinutes:0} Minuten nicht unter {lauf.Adresse}.");
            await Task.Delay(_pruefabstand, abbruch);
        }
    }

    // Jede Antwort zählt, auch eine Fehlerseite: Gefragt ist nur, ob der Server lauscht.
    private static async Task<bool> AntwortetAsync(HttpClient http, string adresse, CancellationToken abbruch)
    {
        try
        {
            using var antwort = await http.GetAsync(adresse, HttpCompletionOption.ResponseHeadersRead, abbruch);
            return true;
        }
        catch (HttpRequestException)
        {
            return false;
        }
        catch (TaskCanceledException) when (!abbruch.IsCancellationRequested)
        {
            return false;
        }
    }

    private async Task<string?> EndeAbwartenAsync(Lauf lauf)
    {
        await lauf.Prozess.WaitForExitAsync();
        if (lauf.VonDerAppBeendet) return null;
        var ursache = Ursache(lauf);
        logger.LogError("Der Web-Server hat sich beendet. {Ursache}", ursache);
        return ursache;
    }

    private string Ursache(Lauf lauf) =>
        lauf.Fehlerausgabe.IsEmpty
            ? $"Der Web-Server hat sich beendet (Exit-Code {lauf.Prozess.ExitCode}). Einzelheiten stehen im Log unter "
              + $"{Path.Combine(datenordner, "logs")}."
            : string.Join(Environment.NewLine, lauf.Fehlerausgabe);

    private sealed class Lauf(Process prozess, string adresse)
    {
        public Process Prozess { get; } = prozess;
        public string Adresse { get; } = adresse;
        public ConcurrentQueue<string> Fehlerausgabe { get; } = new();
        public bool VonDerAppBeendet { get; set; }
    }
}
