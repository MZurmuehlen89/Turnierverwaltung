using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Webzugang;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Webzugang;
using Fussballturnierverwaltung.Tests.Datenbankserver;
using Fussballturnierverwaltung.Web.Betrieb;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fussballturnierverwaltung.Tests.Webzugang;

/// <summary>Der Web-Server als eigener Prozess (#52, K3): echtes Programm aus dem Quellbaum gegen den eigenen
/// Datenbankserver, wie in der App. Nur Windows (Auftragsobjekt).</summary>
public sealed class WebServerProzessTests(EingerichteterServer server) : IClassFixture<EingerichteterServer>, IDisposable
{
    private readonly string _datenordner = Path.Combine(Path.GetTempPath(), $"tv web ü {Guid.NewGuid():N}");

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_datenordner)) Directory.Delete(_datenordner, recursive: true);
        }
        catch (IOException) { /* Ein gerade beendeter Prozess kann die Logdatei noch einen Moment halten. */ }
    }

    // ── Start, Verbindung und Ende ─────────────────

    [Fact]
    public async Task Starten_AntwortetMitDerVerbindungDerApp_UndBeendenStopptDenServer()
    {
        Serverumgebung.VerfuegbarOderUeberspringen();
        var datenbank = server.Umgebung.Instanz();
        await datenbank.StartenAsync();
        var port = FreierPort();
        using var web = Prozess(server.Umgebung.Einstellung(), port);

        // Bereit wird er nur, wenn er die Datenbank erreicht; die Verbindung bekommt er allein von hier
        var lauf = await web.StartenAsync();

        lauf.Adresse.Should().Be($"http://localhost:{port}");
        (await AntwortetAsync(lauf.Adresse)).Should().BeTrue();
        lauf.Ende.IsCompleted.Should().BeFalse();
        // Auch aus dem Build-Ordner und ohne ASPNETCORE_ENVIRONMENT gehört die Oberfläche dazu (#845)
        (await InhaltAsync($"{lauf.Adresse}/app.css")).Should().NotBeEmpty();
        (await InhaltAsync($"{lauf.Adresse}/_framework/blazor.web.js")).Should().NotBeEmpty();
        Directory.GetFiles(Path.Combine(_datenordner, "logs"), "turnierverwaltung-web-*.log")
            .Should().NotBeEmpty("der Server nutzt den Datenordner der App");

        await web.BeendenAsync();

        (await lauf.Ende.WaitAsync(TimeSpan.FromSeconds(10))).Should().BeNull("die App hat ihn beendet");
        (await AntwortetAsync(lauf.Adresse)).Should().BeFalse();
        await datenbank.BeendenAsync();
    }

    [Fact]
    public async Task EndeDerApp_OhneBeenden_BeendetAuchDenServer()
    {
        Serverumgebung.VerfuegbarOderUeberspringen();
        var datenbank = server.Umgebung.Instanz();
        await datenbank.StartenAsync();
        var web = Prozess(server.Umgebung.Einstellung(), FreierPort());
        var lauf = await web.StartenAsync();

        // Wie beim Absturz: Niemand ruft BeendenAsync, nur das Handle des Auftragsobjekts schließt sich
        web.Dispose();

        (await lauf.Ende.WaitAsync(TimeSpan.FromSeconds(10))).Should().NotBeNullOrEmpty();
        (await AntwortetAsync(lauf.Adresse)).Should().BeFalse();
        await datenbank.BeendenAsync();
    }

    // ── Startfehler (K3 d) ─────────────────────────

    [Fact]
    public async Task OhneErreichbareDatenbank_NenntDieUrsacheDesServersOhneKennwort()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Den Web-Server startet die App nur unter Windows.");
        // Port 1: dort lauscht nichts
        using var web = Prozess(Vorgabe(
            "Host=localhost;Port=1;Database=turnierverwaltung;Username=turnierverwaltung;Password=geheim-4711;Timeout=3"),
            FreierPort());

        var starten = () => web.StartenAsync();

        var meldung = (await starten.Should().ThrowAsync<WebServerException>()).Which.Message;
        meldung.Should().Contain("Keine Verbindung zu localhost:1").And.Contain("„turnierverwaltung“")
            .And.NotContain("geheim-4711");
    }

    [Fact]
    public async Task BelegterPort_WirdGenanntStattEineFremdeAntwortAlsBereitZuNehmen()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Den Web-Server startet die App nur unter Windows.");
        using var fremd = new TcpListener(IPAddress.Loopback, 0);
        fremd.Start();
        var port = ((IPEndPoint)fremd.LocalEndpoint).Port;
        using var web = Prozess(Vorgabe("Host=localhost"), port);

        var starten = () => web.StartenAsync();

        await starten.Should().ThrowAsync<WebServerException>().WithMessage($"Der Port {port} ist belegt*Web:Port*");
    }

    [Theory]
    [InlineData(WebServerProzess.PROGRAMM_SCHLUESSEL, @"C:\gibt\es\nicht.exe", "*Web-Programm fehlt*")]
    [InlineData(WebServerProzess.PORT_SCHLUESSEL, "achtzig", "*keine Portnummer: achtzig")]
    public async Task FalscheEinstellung_WirdGenannt(string schluessel, string wert, string meldung)
    {
        var konfiguration = Konfiguration(FreierPort(), (schluessel, wert));
        using var web = Prozess(Vorgabe("Host=localhost"), konfiguration);

        var starten = () => web.StartenAsync();

        await starten.Should().ThrowAsync<WebServerException>().WithMessage(meldung);
    }

    /// <summary>Kommt der Port erst nach der Prüfung der App in Gebrauch, meldet ihn der Server selbst.</summary>
    [Fact]
    public async Task WebStart_BeiBelegtemPort_EndetMitFehlerStattMitAusnahme()
    {
        using var fremd = new TcpListener(IPAddress.Loopback, 0);
        fremd.Start();
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls($"http://127.0.0.1:{((IPEndPoint)fremd.LocalEndpoint).Port}");
        builder.Logging.ClearProviders();

        var ergebnis = await WebStart.AusfuehrenAsync(builder.Build());

        ergebnis.Should().Be(WebStart.FEHLER);
    }

    [Fact]
    public async Task EingestelltesProgramm_GewinntGegenDenOrdnerWebNebenDerApp()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Den Web-Server startet die App nur unter Windows.");
        // Eine veraltete Handkopie (#845); als „Programm“ wäre sie nicht einmal startbar
        var kopie = Directory.CreateDirectory(Path.Combine(_datenordner, "web")).FullName;
        await File.WriteAllTextAsync(Path.Combine(kopie, WebServerProzess.PROGRAMMNAME), "alt", TestContext.Current.CancellationToken);
        using var web = Prozess(Vorgabe(
            "Host=localhost;Port=1;Database=turnierverwaltung;Username=turnierverwaltung;Password=geheim-4711;Timeout=3"),
            FreierPort());

        var starten = () => web.StartenAsync();

        // Die Meldung kommt vom eingestellten Server: Er lief und erreichte die Datenbank nicht
        await starten.Should().ThrowAsync<WebServerException>().WithMessage("*Keine Verbindung zu localhost:1*");
    }

    // ── Hilfen ─────────────────────────────────────

    private WebServerProzess Prozess(Verbindungseinstellung verbindung, int port) =>
        Prozess(verbindung, Konfiguration(port));

    private WebServerProzess Prozess(Verbindungseinstellung verbindung, IConfiguration konfiguration) =>
        new(verbindung, konfiguration, _datenordner, _datenordner, NullLogger<WebServerProzess>.Instance);

    private static IConfiguration Konfiguration(int port, (string Schluessel, string Wert)? abweichung = null)
    {
        var werte = new Dictionary<string, string?>
        {
            [WebServerProzess.PROGRAMM_SCHLUESSEL] = WebProgramm(),
            [WebServerProzess.PORT_SCHLUESSEL] = port.ToString(System.Globalization.CultureInfo.InvariantCulture)
        };
        if (abweichung is { } eintrag) werte[eintrag.Schluessel] = eintrag.Wert;
        return new ConfigurationBuilder().AddInMemoryCollection(werte).Build();
    }

    private Verbindungseinstellung Vorgabe(string zeichenfolge) =>
        new(new Application.Einstellungen.EinstellungenService(Path.Combine(_datenordner, "einstellungen.json")),
            new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Standard"] = zeichenfolge })
                .Build());

    private static int FreierPort()
    {
        using var lauscher = new TcpListener(IPAddress.Loopback, 0);
        lauscher.Start();
        return ((IPEndPoint)lauscher.LocalEndpoint).Port;
    }

    private static async Task<bool> AntwortetAsync(string adresse)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        try
        {
            using var antwort = await http.GetAsync(adresse);
            return antwort.IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return false;
        }
    }

    private static async Task<string> InhaltAsync(string adresse)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        return await http.GetStringAsync(adresse, TestContext.Current.CancellationToken);
    }

    /// <summary>Das gebaute Web-Programm im Quellbaum, in derselben Konfiguration wie die Tests.</summary>
    private static string WebProgramm()
    {
        var konfiguration = new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name;
        for (var ordner = new DirectoryInfo(AppContext.BaseDirectory); ordner is not null; ordner = ordner.Parent)
        {
            var programm = Path.Combine(ordner.FullName, "src", "Fussballturnierverwaltung.Web", "bin",
                konfiguration, "net10.0",
                "Fussballturnierverwaltung.Web" + (OperatingSystem.IsWindows() ? ".exe" : ""));
            if (File.Exists(programm)) return programm;
        }
        throw new FileNotFoundException("Das Web-Programm im Quellbaum nicht gefunden.");
    }
}
