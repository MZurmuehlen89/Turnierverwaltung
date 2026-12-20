using System.Net.Sockets;
using FluentAssertions;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Npgsql;
using static Fussballturnierverwaltung.Tests.Persistenz.AnmeldungsTestServer;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>PostgreSQL bricht unter Windows eine abgelehnte Anmeldung gelegentlich hart ab, bevor der Client die
/// Meldung liest (#680). Die Verbindungsprüfung versucht es dann genau einmal neu.</summary>
public class VerbindungsabbruchTests
{
    private const string ANMELDUNG_ABGELEHNT = "Anmeldung als „helfer“ abgelehnt: Kennwort falsch oder fehlt.";

    // ── Der Test-Server selbst ────────────────────────

    [Fact]
    public async Task TestServer_Abbruch_KommtAlsConnectionResetAn()
    {
        await using var server = new AnmeldungsTestServer(ABBRUCH);

        var fehler = await FluentActions.Awaiting(() => OeffnenAsync(server)).Should().ThrowAsync<NpgsqlException>();

        fehler.Which.InnerException.Should().BeOfType<IOException>()
            .Which.InnerException.Should().BeOfType<SocketException>()
            .Which.SocketErrorCode.Should().Be(SocketError.ConnectionReset);
        server.Verbindungen.Should().Be(1, "Npgsql versucht es nicht von selbst noch einmal");
    }

    [Fact]
    public async Task TestServer_Ablehnung_KommtMitSqlStateAn()
    {
        await using var server = new AnmeldungsTestServer(PostgresErrorCodes.InvalidPassword);

        var fehler = await FluentActions.Awaiting(() => OeffnenAsync(server)).Should().ThrowAsync<PostgresException>();

        fehler.Which.SqlState.Should().Be(PostgresErrorCodes.InvalidPassword);
        server.Verbindungen.Should().Be(1);
    }

    private static async Task OeffnenAsync(AnmeldungsTestServer server)
    {
        await using var verbindung = new NpgsqlConnection(server.Ziel.ConnectionString);
        await verbindung.OpenAsync();
    }

    // #819: Bricht DisposeAsync ab, während der Server das nächste Annehmen startet, meldet .NET das selten als
    // SocketException statt als OperationCanceledException.
    [Theory]
    [InlineData(SocketError.OperationAborted, true, true)]
    [InlineData(SocketError.OperationAborted, false, false)]
    [InlineData(SocketError.ConnectionReset, true, false)]
    public void TestServer_Socketfehler_GiltNurAlsAbbruchBeimAbbauAlsEnde(
        SocketError fehler, bool endeAngefordert, bool istEnde)
        => IstEndeDesTests(new SocketException((int)fehler), endeAngefordert).Should().Be(istEnde);

    [Fact]
    public async Task TestServer_EigenerFehler_SchlaegtBeimAbbauDurch()
    {
        var server = new AnmeldungsTestServer(ABBRUCH);
        using (var client = new TcpClient())
        {
            await client.ConnectAsync(server.Ziel.Host!, server.Ziel.Port);
            var strom = client.GetStream(); // nach dem Shutdown gibt es ihn nicht mehr
            client.Client.Shutdown(SocketShutdown.Send); // keine Startnachricht
            // Der Server schließt die Verbindung erst, wenn er gescheitert ist.
            (await strom.ReadAsync(new byte[1])).Should().Be(0);
        }

        await FluentActions.Awaiting(() => server.DisposeAsync().AsTask()).Should().ThrowAsync<EndOfStreamException>();
    }

    // ── Verbindungsprüfung ────────────────────────

    // K2
    [Fact]
    public async Task EinAbbruch_DannAblehnung_NenntAnmeldung()
    {
        await using var server = new AnmeldungsTestServer(ABBRUCH, PostgresErrorCodes.InvalidPassword);

        (await Verbindungspruefung.PruefenAsync(server.Ziel.ConnectionString)).Should().Be(ANMELDUNG_ABGELEHNT);

        server.Verbindungen.Should().Be(2);
    }

    // K3
    [Fact]
    public async Task JederVersuchAbgebrochen_ZweiVersuche_NenntAbbruchStattDienst()
    {
        await using var server = new AnmeldungsTestServer(ABBRUCH);

        (await Verbindungspruefung.PruefenAsync(server.Ziel.ConnectionString)).Should().Be(
            $"Die Verbindung zu 127.0.0.1:{server.Ziel.Port} wurde abgebrochen. "
            + "Bitte Benutzername und Kennwort prüfen und es noch einmal versuchen.");

        server.Verbindungen.Should().Be(2);
    }

    // K4
    [Theory]
    [InlineData(PostgresErrorCodes.InvalidPassword)]
    [InlineData(PostgresErrorCodes.TooManyConnections)]
    public async Task Ablehnung_WirdNichtWiederholt(string sqlState)
    {
        await using var server = new AnmeldungsTestServer(sqlState);

        (await Verbindungspruefung.PruefenAsync(server.Ziel.ConnectionString)).Should().NotBeNull();

        server.Verbindungen.Should().Be(1);
    }

    // K5
    [Fact]
    public async Task DatenbankFehlt_AbbruchImZweitenSchritt_WirdWiederholt()
    {
        await using var server = new AnmeldungsTestServer(
            PostgresErrorCodes.InvalidCatalogName, ABBRUCH, PostgresErrorCodes.InvalidPassword);

        (await Verbindungspruefung.PruefenAsync(server.Ziel.ConnectionString)).Should().Be(ANMELDUNG_ABGELEHNT);

        server.Verbindungen.Should().Be(3);
    }
}
