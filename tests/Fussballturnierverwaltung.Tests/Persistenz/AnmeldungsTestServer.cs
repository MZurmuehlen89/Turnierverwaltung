using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Npgsql;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>Spielt einen PostgreSQL-Server, der jede Anmeldung scheitern lässt (#680): entweder mit einem harten
/// Abbruch (RST), wie ihn PostgreSQL unter Windows gelegentlich statt der Fehlermeldung auslöst, oder mit einer
/// regulären Ablehnung. So lässt sich der Abbruch jedes Mal gleich nachstellen.</summary>
internal sealed class AnmeldungsTestServer : IAsyncDisposable
{
    /// <summary>Statt eines SQLSTATE: Die Verbindung wird ohne Antwort hart abgebrochen.</summary>
    public const string ABBRUCH = "RST";

    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _ende = new();
    private readonly string[] _antworten;
    private readonly Task _annahme;
    private int _verbindungen;

    /// <param name="antworten">Je Verbindung <see cref="ABBRUCH"/> oder der SQLSTATE der Ablehnung; weitere
    /// Verbindungen bekommen die letzte Antwort.</param>
    public AnmeldungsTestServer(params string[] antworten)
    {
        _antworten = antworten;
        _listener.Start();
        _annahme = VerbindungenAnnehmenAsync();
    }

    public int Verbindungen => Volatile.Read(ref _verbindungen);

    /// <summary>Ohne SSL und GSS, sonst fragt Npgsql vor der Startnachricht erst nach der Verschlüsselung.</summary>
    public NpgsqlConnectionStringBuilder Ziel => new()
    {
        Host = IPAddress.Loopback.ToString(),
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port,
        Database = "turniere",
        Username = "helfer",
        Password = "falsch",
        SslMode = SslMode.Disable,
        GssEncryptionMode = GssEncryptionMode.Disable,
        Pooling = false
    };

    private async Task VerbindungenAnnehmenAsync()
    {
        try
        {
            while (true)
            {
                using var verbindung = await _listener.AcceptSocketAsync(_ende.Token);
                var nummer = Interlocked.Increment(ref _verbindungen);
                await BeantwortenAsync(verbindung, _antworten[Math.Min(nummer, _antworten.Length) - 1]);
            }
        }
        catch (Exception ex) when (IstEndeDesTests(ex, _ende.IsCancellationRequested))
        {
            // Der Test ist zu Ende.
        }
    }

    /// <summary>Bricht <see cref="DisposeAsync"/> ab, während gerade das nächste Annehmen startet, meldet .NET das
    /// selten als <see cref="SocketException"/> statt als <see cref="OperationCanceledException"/> (#819). Ohne
    /// angefordertes Ende bleibt derselbe Fehler ein Fehler.</summary>
    internal static bool IstEndeDesTests(Exception ex, bool endeAngefordert) =>
        ex is OperationCanceledException
        || (endeAngefordert && ex is SocketException { SocketErrorCode: SocketError.OperationAborted });

    private async Task BeantwortenAsync(Socket verbindung, string antwort)
    {
        await using var strom = new NetworkStream(verbindung);
        await StartnachrichtLesenAsync(strom);
        if (antwort == ABBRUCH)
        {
            // Linger mit Wartezeit 0: Das Schließen schickt RST statt FIN.
            verbindung.LingerState = new LingerOption(true, 0);
            return;
        }

        await strom.WriteAsync(Ablehnung(antwort), _ende.Token);
        verbindung.Shutdown(SocketShutdown.Send);
        await AufSchliessenWartenAsync(strom);
    }

    private async Task StartnachrichtLesenAsync(NetworkStream strom)
    {
        var laenge = new byte[4];
        await strom.ReadExactlyAsync(laenge, _ende.Token);
        await strom.ReadExactlyAsync(new byte[BinaryPrimitives.ReadInt32BigEndian(laenge) - laenge.Length], _ende.Token);
    }

    private async Task AufSchliessenWartenAsync(NetworkStream strom)
    {
        try
        {
            var rest = new byte[64];
            while (await strom.ReadAsync(rest, _ende.Token) > 0)
            {
                // Was der Client noch schickt, ist egal; ungelesen würde es beim Schließen einen RST auslösen.
            }
        }
        catch (IOException)
        {
            // Der Client hat seinerseits hart geschlossen – die Ablehnung hat er da schon gelesen.
        }
    }

    /// <summary>ErrorResponse des PostgreSQL-Protokolls: Kennung „E“, Länge (ohne Kennung), nullterminierte Felder.</summary>
    private static byte[] Ablehnung(string sqlState)
    {
        var felder = Encoding.UTF8.GetBytes($"SFATAL\0VFATAL\0C{sqlState}\0MAblehnung des Test-Servers\0\0");
        var nachricht = new byte[1 + 4 + felder.Length];
        nachricht[0] = (byte)'E';
        BinaryPrimitives.WriteInt32BigEndian(nachricht.AsSpan(1), 4 + felder.Length);
        felder.CopyTo(nachricht, 5);
        return nachricht;
    }

    public async ValueTask DisposeAsync()
    {
        await _ende.CancelAsync();
        // Scheitert der Server selbst, schlägt der Test hier mit dessen Ausnahme fehl.
        try
        {
            await _annahme;
        }
        finally
        {
            _listener.Dispose();
            _ende.Dispose();
        }
    }
}
