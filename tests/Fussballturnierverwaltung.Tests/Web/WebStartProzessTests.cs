using System.Diagnostics;
using System.Net;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Webzugang;
using Fussballturnierverwaltung.Tests.Webzugang;
using Fussballturnierverwaltung.Web.Betrieb;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>Startet den echten Web-Server als eigenen Prozess (#795, K3 und K4): ohne oder mit falscher Verbindung muss
/// er sich mit Exit-Code 1 und einer verständlichen Meldung im Log beenden, und das Log liegt im Datenordner, auf den
/// <c>TURNIERVERWALTUNG_DATENPFAD</c> zeigt. Das Kennwort steht in keiner Meldung.</summary>
public sealed class WebStartProzessTests : IDisposable
{
    private readonly string _datenordner = Path.Combine(Path.GetTempPath(), $"tv_webstart_{Guid.NewGuid():N}");

    public void Dispose()
    {
        try { Directory.Delete(_datenordner, recursive: true); }
        catch (IOException) { /* Der Prozess kann die Logdatei noch einen Moment halten. */ }
    }

    // ── K3: Verbindung fehlt oder ist falsch ───────────────

    [Fact]
    public async Task OhneVerbindung_BeendetSichMitHinweisWoSieEinzutragenIst()
    {
        var ergebnis = await StartenAsync(verbindung: null);

        ergebnis.ExitCode.Should().Be(WebStart.FEHLER);
        ergebnis.Konsole.Should().Contain("ConnectionStrings:Standard").And.Contain("pgpass.conf");
        LogInhalt().Should().Contain("Der Web-Server startet nicht").And.Contain("ConnectionStrings:Standard");
    }

    [Fact]
    public async Task MitUnerreichbarerDatenbank_NenntServerUndPortUndKeinKennwort()
    {
        // Port 1: dort lauscht nichts
        var ergebnis = await StartenAsync(
            "Host=localhost;Port=1;Database=turnierverwaltung;Username=turnierverwaltung;Password=geheim-4711;Timeout=3");

        ergebnis.ExitCode.Should().Be(WebStart.FEHLER);
        LogInhalt().Should().Contain("Keine Verbindung zu localhost:1");
        (ergebnis.Konsole + LogInhalt()).Should().NotContain("geheim-4711");
    }

    [Fact]
    public async Task MitUngueltigerZeichenfolge_BeendetSichMitMeldungStattMitAbsturz()
    {
        var ergebnis = await StartenAsync("kaputt;Kennwort=geheim-4711");

        ergebnis.ExitCode.Should().Be(WebStart.FEHLER);
        ergebnis.Konsole.Should().Contain("ungültig").And.NotContain("Unhandled exception");
        (ergebnis.Konsole + LogInhalt()).Should().NotContain("geheim-4711");
    }

    [Theory]
    [InlineData("http://0.0.0.0:5099")]
    [InlineData("http://*:5099")]
    public async Task MitAdresseFuerAlleSchnittstellen_StartetNichtUndSagtWarum(string urls)
    {
        // Eine gültige Verbindung zeigt: Es liegt allein an der Adresse, nicht an der Datenbank.
        var ergebnis = await StartenAsync(
            "Host=localhost;Port=1;Database=turnierverwaltung;Username=turnierverwaltung", urls);

        ergebnis.ExitCode.Should().Be(WebStart.FEHLER);
        ergebnis.Konsole.Should().Contain("nicht erlaubt").And.Contain(urls);
        LogInhalt().Should().NotContain("Keine Verbindung", "die Adresse wird vor der Datenbank geprüft");
    }

    // ── Freigabe im Netz (#843 K2) ─────────────────────────

    [Theory]
    [InlineData("192.168.1.20", "http://localhost:5099", null, "kein Zertifikat")]
    [InlineData("192.168.1.20", "http://localhost:5099", -1, "abgelaufen")]
    [InlineData("0.0.0.0", "http://localhost:5099", 30, "unvollständig")]
    [InlineData("192.168.1.20", "http://192.168.1.20:5099", 30, "nicht erlaubt")]
    public async Task Freigabe_DieNichtStimmt_VerhindertDenStartMitMeldung(
        string adresse, string urls, int? zertifikatTage, string meldung)
    {
        var netz = new Netzzugang("turnier.test", IPAddress.Parse(adresse), 5443, Path.Combine(_datenordner, "zertifikate"));
        if (zertifikatTage is { } tage)
            TestZertifikat.Schreiben(netz.Zertifikatsordner, netz.Name,
                DateTimeOffset.UtcNow.AddDays(-30), DateTimeOffset.UtcNow.AddDays(tage));

        var ergebnis = await StartenAsync(
            "Host=localhost;Port=1;Database=turnierverwaltung;Username=turnierverwaltung", urls, netz: netz);

        ergebnis.ExitCode.Should().Be(WebStart.FEHLER);
        ergebnis.Konsole.Should().Contain(meldung).And.NotContain("Unhandled exception");
        LogInhalt().Should().NotContain("Keine Verbindung", "die Freigabe wird vor der Datenbank geprüft");
    }

    // ── K4: Datenordner ────────────────────────────────────

    [Fact]
    public async Task LogLiegtImDatenordnerAusDerUmgebungsvariable_InEigenerWebDatei()
    {
        await StartenAsync(verbindung: null);

        Directory.GetFiles(Path.Combine(_datenordner, "logs"), "turnierverwaltung-web-*.log").Should().ContainSingle();
    }

    // ── Einmal-Link (#658 K3, K11) ─────────────────────────

    [Fact]
    public async Task AdministratorLink_StehtNurAufDerKonsole_UndBrauchtKeineDatenbank()
    {
        var ergebnis = await StartenAsync(verbindung: null, "http://localhost:5099", WebStart.ADMINISTRATOR_LINK);

        ergebnis.ExitCode.Should().Be(WebStart.ERFOLG);
        var link = new Uri(ergebnis.Konsole.Trim());
        link.GetLeftPart(UriPartial.Path).Should().Be("http://localhost:5099/administrator");
        var logs = Path.Combine(_datenordner, "logs");
        (Directory.Exists(logs) && Directory.GetFiles(logs).Any(f => File.ReadAllText(f).Contains(link.Fragment[1..]))).Should().BeFalse();
    }

    /// <summary>192.0.2.1 ist für Beispiele reserviert und gehört keinem Rechner.</summary>
    [Fact]
    public async Task AdresseDieDemRechnerNichtGehoert_EndetMitMeldungStattMitAbsturz()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://192.0.2.1:5443");

        var ergebnis = await WebStart.AusfuehrenAsync(builder.Build());

        ergebnis.Should().Be(WebStart.FEHLER);
    }

    // ── Reine Teile ────────────────────────────────────────

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("  ", true)]
    [InlineData("Host=x;Database=y", false)]
    public void VerbindungFehlt_NurBeiLeererOderFehlenderZeichenfolge(string? wert, bool fehlt)
    {
        var konfiguration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Standard"] = wert }).Build();

        (WebStart.VerbindungFehlt(konfiguration) is not null).Should().Be(fehlt);
    }

    [Fact]
    public void Ursache_EnthaeltZielDerVerbindungAberNieDasKennwort()
    {
        var text = WebStart.Ursache(new InvalidOperationException("kaputt"),
            "Host=db;Port=5433;Database=turnier;Username=u;Password=geheim-4711");

        text.Should().Contain("turnier").And.Contain("db:5433").And.Contain("kaputt").And.NotContain("geheim-4711");
    }

    // ── Prozess ────────────────────────────────────────────

    private string LogInhalt()
    {
        var dateien = Directory.GetFiles(Path.Combine(_datenordner, "logs"), "turnierverwaltung-web-*.log");
        return string.Join("\n", dateien.Select(f => File.ReadAllText(f)));
    }

    private async Task<(int ExitCode, string Konsole)> StartenAsync(
        string? verbindung, string urls = "http://localhost:0", string befehl = "", Netzzugang? netz = null)
    {
        var start = new ProcessStartInfo("dotnet", $"\"{WebDll()}\" {befehl}")
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            StandardErrorEncoding = System.Text.Encoding.UTF8,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
            // Absichtlich nicht das Programmverzeichnis: Der Server muss seine Dateien selbst finden.
            WorkingDirectory = Path.GetTempPath()
        };
        start.Environment["TURNIERVERWALTUNG_DATENPFAD"] = _datenordner;
        start.Environment["ASPNETCORE_URLS"] = urls;
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Production";
        foreach (var (name, wert) in netz?.Umgebung() ?? new Dictionary<string, string>()) start.Environment[name] = wert;
        start.Environment.Remove("ConnectionStrings__Standard");
        if (verbindung is not null) start.Environment["ConnectionStrings__Standard"] = verbindung;

        using var prozess = Process.Start(start)!;
        var fehler = prozess.StandardError.ReadToEndAsync();
        var ausgabe = prozess.StandardOutput.ReadToEndAsync();
        try
        {
            await prozess.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(60));
        }
        catch (TimeoutException)
        {
            prozess.Kill(entireProcessTree: true);
            throw;
        }
        return (prozess.ExitCode, await fehler + await ausgabe);
    }

    /// <summary>Die gebaute Web-Anwendung im Quellbaum (der Testbau baut sie über die Projektverweis mit, in derselben
    /// Konfiguration).</summary>
    private static string WebDll()
    {
        var konfiguration = new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name;
        for (var ordner = new DirectoryInfo(AppContext.BaseDirectory); ordner is not null; ordner = ordner.Parent)
        {
            var dll = Path.Combine(ordner.FullName, "src", "Fussballturnierverwaltung.Web", "bin", konfiguration,
                "net10.0", "Fussballturnierverwaltung.Web.dll");
            if (File.Exists(dll)) return dll;
        }
        throw new FileNotFoundException("Fussballturnierverwaltung.Web.dll im Quellbaum nicht gefunden.");
    }
}
