using Fussballturnierverwaltung.Application.Einstellungen;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Fussballturnierverwaltung.Infrastructure.Datenbankserver;

/// <summary>Der eigene Datenbankserver auf diesem PC (#52). Jeder Schritt prüft zuerst, ob er schon erledigt ist:
/// Ein abgebrochener, auch hart beendeter Lauf wird beim nächsten Mal fertig.</summary>
/// <param name="grunddaten">Migrationen und Seed gegen die gespeicherte Verbindung.</param>
/// <param name="ordner">Ablage des Servers (<see cref="Datenpfade.Datenbankserver"/>).</param>
public sealed class DatenbankEinrichtung(
    Verbindungseinstellung einstellung,
    DatenbankserverProgramme programme,
    Func<CancellationToken, Task> grunddaten,
    string ordner,
    ILogger<DatenbankEinrichtung> logger) : IDatenbankEinrichtung, IDisposable
{
    private const string SERVER = "localhost";

    private readonly ServerAblage _ablage = new(ordner);

    // Gehalten, solange diese Instanz den Server nutzt.
    private FileStream? _nutzung;

    public bool IstMoeglich => programme.Ordner() is not null;

    public async Task EinrichtenAsync(
        IProgress<EinrichtungsSchritt>? fortschritt = null, CancellationToken ct = default)
    {
        var server = Steuerung();
        Directory.CreateDirectory(_ablage.Ordner);
        await using var start = await Dateisperre.HaltenAsync(_ablage.StartSperre, FileShare.None, ct);

        fortschritt?.Report(EinrichtungsSchritt.Datenbankordner);
        var kennwort = AdministratorKennwort(server);
        await server.AnlegenWennFehltAsync(kennwort, ct);

        fortschritt?.Report(EinrichtungsSchritt.ServerStart);
        var port = await NutzenAsync(server, ct);

        fortschritt?.Report(EinrichtungsSchritt.Datenbank);
        await AnbindenAsync(port, kennwort, ct);

        fortschritt?.Report(EinrichtungsSchritt.Grunddaten);
        await grunddaten(ct);
    }

    public async Task StartenAsync(CancellationToken ct = default)
    {
        var server = Steuerung();
        if (!server.IstAngelegt)
            throw new DatenbankEinrichtungException(
                $"Der Datenbankordner „{_ablage.Daten}“ fehlt. Er gehört zum eigenen Datenbankserver dieses PCs.");
        await using var start = await Dateisperre.HaltenAsync(_ablage.StartSperre, FileShare.None, ct);
        PortNachfuehren(await NutzenAsync(server, ct));
    }

    public async Task BeendenAsync(CancellationToken ct = default)
    {
        if (_nutzung is null)
            return;
        NutzungBeenden();
        NpgsqlConnection.ClearAllPools();

        // Exklusiv heißt: keine zweite Instanz nutzt den Server. Die Sperre bleibt während des Stoppens gehalten, damit
        // eine gerade startende Instanz wartet, statt den endenden Server zu übernehmen.
        await using var allein = Dateisperre.Versuchen(_ablage.InstanzSperre, FileShare.None);
        if (allein is null)
            return;
        try
        {
            if (await Steuerung().BeendenAsync(ct) is { } fehler)
                logger.LogWarning("Der eigene Datenbankserver ließ sich nicht beenden: {Fehler}", fehler);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Der eigene Datenbankserver ließ sich nicht beenden.");
        }
    }

    public void Dispose() => NutzungBeenden();

    private void NutzungBeenden()
    {
        _nutzung?.Dispose();
        _nutzung = null;
    }

    private ServerSteuerung Steuerung() => new(
        programme.Ordner() ?? throw new DatenbankEinrichtungException(
            "Die PostgreSQL-Programme fehlen (Ordner pgsql\\bin neben der App). Bitte die App neu installieren."),
        _ablage);

    /// <summary>Das Kennwort steht vor <c>initdb</c> fest und wird bei jedem weiteren Lauf wiederverwendet.</summary>
    private string AdministratorKennwort(ServerSteuerung server)
    {
        var zugang = ServerZugang.Lesen(_ablage.Zugang);
        if (zugang.Kennwort() is { } vorhanden)
            return vorhanden;
        if (server.IstAngelegt)
            throw new DatenbankEinrichtungException(
                $"In „{_ablage.Ordner}“ liegt schon eine Datenbank, aber ihr Zugang (zugang.json) fehlt oder ist für "
                + "diesen Windows-Benutzer nicht lesbar. Die Datenbank bleibt unverändert.");

        var kennwort = ServerZugang.NeuesKennwort();
        (zugang with { KennwortVerschluesselt = Kennwortschutz.Verschluesseln(kennwort) }).Speichern(_ablage.Zugang);
        return kennwort;
    }

    /// <summary>Übernimmt den laufenden Server (zweite Instanz, Neustart, Absturz) oder startet ihn.</summary>
    private async Task<int> NutzenAsync(ServerSteuerung server, CancellationToken ct)
    {
        _nutzung ??= await Dateisperre.HaltenAsync(_ablage.InstanzSperre, FileShare.Read, ct);
        if (await server.LaufenderPortAsync(ct) is { } laufend)
            return laufend;

        var zugang = ServerZugang.Lesen(_ablage.Zugang);
        var port = PortSuche.Waehlen(zugang.Port, PortSuche.IstFrei);
        await server.StartenAsync(port, ct);
        (zugang with { Port = port }).Speichern(_ablage.Zugang);
        return port;
    }

    /// <summary>Anmeldung, Datenbank und gespeicherte Verbindung – nur, wenn die gespeicherte nicht schon steht.</summary>
    private async Task AnbindenAsync(int port, string administratorKennwort, CancellationToken ct)
    {
        if (await IstAngebundenAsync(port, ct))
            return;

        var administrator = new NpgsqlConnectionStringBuilder
        {
            Host = SERVER,
            Port = port,
            Database = ServerSteuerung.ADMINISTRATOR,
            Username = ServerSteuerung.ADMINISTRATOR,
            Password = administratorKennwort,
            Pooling = false
        };
        var kennwort = ServerZugang.NeuesKennwort();
        await EigeneDatenbank.AnlegenAsync(administrator.ConnectionString, kennwort, ct);

        Speichern(new DatenbankVerbindung
        {
            Server = SERVER,
            Port = port,
            Datenbank = EigeneDatenbank.DATENBANK,
            Benutzer = EigeneDatenbank.ANMELDUNG,
            EigenerServer = true
        }, kennwort);
    }

    private async Task<bool> IstAngebundenAsync(int port, CancellationToken ct)
    {
        var gespeichert = einstellung.Anzeigen();
        if (!gespeichert.EigenerServer || gespeichert.Port != port || gespeichert.Datenbank != EigeneDatenbank.DATENBANK)
            return false;

        var zeichenfolge = new NpgsqlConnectionStringBuilder(Verbindungseinstellung.Zusammensetzen(gespeichert))
        {
            Pooling = false
        }.ConnectionString;
        return await Verbindungspruefung.PruefenAsync(zeichenfolge, ct) is null;
    }

    private void PortNachfuehren(int port)
    {
        var gespeichert = einstellung.Anzeigen();
        if (!gespeichert.EigenerServer || gespeichert.Port == port)
            return;
        gespeichert.Port = port;
        Speichern(gespeichert, null);
    }

    private void Speichern(DatenbankVerbindung verbindung, string? kennwort)
    {
        einstellung.Speichern(verbindung, kennwort);
        einstellung.GespeicherteUebernehmen();
    }
}
