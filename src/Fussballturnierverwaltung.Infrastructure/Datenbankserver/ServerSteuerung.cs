using System.Diagnostics;
using System.Globalization;
using Fussballturnierverwaltung.Application.Einstellungen;
using Fussballturnierverwaltung.Infrastructure.Wartung;

namespace Fussballturnierverwaltung.Infrastructure.Datenbankserver;

/// <summary>Ruft <c>initdb</c> und <c>pg_ctl</c> für den eigenen Datenbankserver auf (#52).</summary>
internal sealed class ServerSteuerung(string programmordner, ServerAblage ablage)
{
    public const string ADMINISTRATOR = "postgres";
    private const string NEUER_ORDNER = "initdb-";

    // Zeilen von postmaster.pid: 4 = Port, 8 = Zustand
    private const int ZEILE_PORT = 3;
    private const int ZEILE_ZUSTAND = 7;
    private const int ZEILEN_DER_MELDUNG = 8;
    private static readonly TimeSpan _hoechstensHochfahren = TimeSpan.FromMinutes(2);

    public bool IstAngelegt => Directory.Exists(ablage.Daten);

    /// <summary>Legt den Datenordner an, wenn er fehlt. Angelegt wird daneben und erst bei Erfolg umbenannt: Ein
    /// Abbruch hinterlässt so nie einen halben Datenordner.</summary>
    public async Task AnlegenWennFehltAsync(string administratorKennwort, CancellationToken ct)
    {
        ResteEntfernen();
        if (IstAngelegt)
            return;

        var neu = Path.Combine(ablage.Ordner, NEUER_ORDNER + Guid.NewGuid().ToString("N"));
        await File.WriteAllTextAsync(ablage.Kennwortdatei, administratorKennwort, ct);
        try
        {
            var fehler = await AufrufenAsync("initdb", ct,
                "-D", neu, "-U", ADMINISTRATOR, "-A", "scram-sha-256", $"--pwfile={ablage.Kennwortdatei}",
                "-E", "UTF8", "--locale-provider=icu", "--icu-locale=de-DE", "--locale=C");
            if (fehler is not null)
                throw new DatenbankEinrichtungException($"Der Datenbankordner ließ sich nicht anlegen: {fehler}");
            Directory.Move(neu, ablage.Daten);
        }
        finally
        {
            ResteEntfernen();
        }
    }

    // Auch die eines früheren, hart beendeten Laufs. Hält dessen initdb noch Dateien, bleibt der Ordner bis zum
    // nächsten Mal liegen – er hat einen eigenen Namen und stört nicht.
    private void ResteEntfernen()
    {
        File.Delete(ablage.Kennwortdatei);
        foreach (var ordner in Directory.EnumerateDirectories(ablage.Ordner, NEUER_ORDNER + "*"))
        {
            try
            {
                Directory.Delete(ordner, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Noch in Benutzung
            }
        }
    }

    /// <returns>Den Port des laufenden Servers, sobald er Verbindungen annimmt, oder <c>null</c>, wenn keiner
    /// läuft.</returns>
    public async Task<int?> LaufenderPortAsync(CancellationToken ct)
    {
        var seit = Stopwatch.StartNew();
        while (await AufrufenAsync("pg_ctl", ct, "status", "-D", ablage.Daten) is null)
        {
            var zeilen = PidDateiLesen();
            if (zeilen.Length > ZEILE_ZUSTAND && zeilen[ZEILE_ZUSTAND].Trim() == "ready")
                return int.Parse(zeilen[ZEILE_PORT], CultureInfo.InvariantCulture);
            if (seit.Elapsed > _hoechstensHochfahren)
                throw new DatenbankEinrichtungException("Der Datenbankserver läuft, nimmt aber keine Verbindungen an. "
                    + $"Protokoll: {ablage.Protokoll}");
            await Task.Delay(TimeSpan.FromMilliseconds(200), ct);
        }
        return null;
    }

    private string[] PidDateiLesen()
    {
        try
        {
            using var datei = new FileStream(Path.Combine(ablage.Daten, "postmaster.pid"),
                FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var leser = new StreamReader(datei);
            return leser.ReadToEnd().Split('\n');
        }
        catch (IOException)
        {
            return []; // gerade erst im Entstehen oder schon wieder weg
        }
    }

    public async Task StartenAsync(int port, CancellationToken ct)
    {
        var bisher = new FileInfo(ablage.Protokoll) is { Exists: true } protokoll ? protokoll.Length : 0;

        // Nie mit umgeleiteter Ausgabe (#52): Der Server erbte sie, und der Aufruf kehrte nicht zurück.
        var start = new ProcessStartInfo(Programm("pg_ctl")) { UseShellExecute = false, CreateNoWindow = true };
        foreach (var argument in (string[])["start", "-w", "-D", ablage.Daten, "-l", ablage.Protokoll,
                     "-o", $"-p {port} -c listen_addresses=localhost"])
            start.ArgumentList.Add(argument);

        // Auch bei einem Abbruch zu Ende warten (höchstens 60 s, pg_ctl -w): Ein Stoppen, das den startenden Server noch
        // nicht sieht, ließe ihn verwaist weiterlaufen.
        using var prozess = Process.Start(start)!;
        await prozess.WaitForExitAsync(CancellationToken.None);
        ct.ThrowIfCancellationRequested();
        if (prozess.ExitCode != 0)
            throw new DatenbankEinrichtungException(
                $"Der Datenbankserver ist nicht gestartet. {Startfehler(bisher, prozess.ExitCode)}");
    }

    // Lehnt pg_ctl schon den Ordner ab, steht die Meldung nur in seiner Ausgabe, die nicht gelesen werden darf.
    private string Startfehler(long protokollstelle, int exitcode) =>
        ProtokollAb(protokollstelle) is { Length: > 0 } meldung
            ? meldung
            : $"Ist der Datenbankordner „{ablage.Daten}“ vollständig? (pg_ctl, Exitcode {exitcode})";

    /// <summary>Die letzten Zeilen, die dieser Start ins Protokoll geschrieben hat.</summary>
    private string ProtokollAb(long stelle)
    {
        if (!File.Exists(ablage.Protokoll))
            return "";
        using var datei = new FileStream(ablage.Protokoll, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        datei.Seek(stelle, SeekOrigin.Begin);
        using var leser = new StreamReader(datei);
        var zeilen = leser.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return string.Join(Environment.NewLine, zeilen.TakeLast(ZEILEN_DER_MELDUNG));
    }

    /// <returns>Die Fehlerausgabe, oder <c>null</c>, wenn der Server beendet ist.</returns>
    public Task<string?> BeendenAsync(CancellationToken ct) =>
        AufrufenAsync("pg_ctl", ct, "stop", "-m", "fast", "-w", "-D", ablage.Daten);

    private string Programm(string name) =>
        new PostgresWerkzeuge([programmordner]).Finden(name)
        ?? throw new DatenbankEinrichtungException($"Das Programm {name} fehlt im Ordner „{programmordner}“.");

    // Nur für Aufrufe, die keinen dauerhaften Prozess starten – siehe StartenAsync.
    private Task<string?> AufrufenAsync(string programm, CancellationToken ct, params string[] argumente)
    {
        var start = new ProcessStartInfo(Programm(programm))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            StandardErrorEncoding = WerkzeugAufruf.Ausgabekodierung(),
        };
        foreach (var argument in argumente)
            start.ArgumentList.Add(argument);
        return WerkzeugAufruf.AusfuehrenAsync(start, ct);
    }
}
