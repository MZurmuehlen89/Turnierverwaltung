using System.Net;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Einstellungen;
using Fussballturnierverwaltung.Application.Webzugang;
using Fussballturnierverwaltung.Infrastructure.Webzugang;

namespace Fussballturnierverwaltung.Tests.Webzugang;

/// <summary>#843 K2: was die Freigabe braucht und womit sie nicht startet.</summary>
public sealed class NetzzugangTests : IDisposable
{
    private const string NAME = "turnier.example.org";
    private readonly string _ordner = Path.Combine(Path.GetTempPath(), $"tv_zertifikat_{Guid.NewGuid():N}");
    private Netzzugang Netz => new(NAME, IPAddress.Parse("192.168.1.20"), 5443, _ordner);

    public void Dispose()
    {
        if (Directory.Exists(_ordner)) Directory.Delete(_ordner, recursive: true);
    }

    // ── Übergabe an den Web-Server ─────────────────────────

    [Fact]
    public void Umgebung_LiestDerWebServerUnveraendert()
    {
        var umgebung = Netz.Umgebung();

        Netzzugang.Lesen(schluessel => umgebung.GetValueOrDefault(schluessel.Replace(":", "__"))).Should().Be(Netz);
        Netz.Url.Should().Be(new Uri("https://turnier.example.org:5443"));
    }

    [Fact]
    public void OhnePort_GiltDerStandard() => Lesen(port: null)!.Port.Should().Be(Netzzugang.STANDARDPORT);

    [Theory]
    [InlineData(null, "192.168.1.20", "5443")]
    [InlineData("192.168.1.20", "192.168.1.20", "5443")]
    [InlineData("*", "192.168.1.20", "5443")]
    [InlineData(NAME, "0.0.0.0", "5443")]
    [InlineData(NAME, "255.255.255.255", "5443")]
    [InlineData(NAME, "::", "5443")]
    [InlineData(NAME, "fe80::1", "5443")]
    [InlineData(NAME, "meinpc", "5443")]
    [InlineData(NAME, null, "5443")]
    [InlineData(NAME, "192.168.1.20", "65536")]
    [InlineData(NAME, "192.168.1.20", "-1")]
    [InlineData(NAME, "192.168.1.20", "https")]
    public void UnbrauchbareAngaben_ErgebenKeineFreigabe(string? name, string? adresse, string? port) =>
        Lesen(name, adresse, port).Should().BeNull();

    // ── Zertifikat ─────────────────────────────────────────

    [Fact]
    public void Zertifikat_WirdMitSchluesselGeladen()
    {
        var fingerabdruck = TestZertifikat.Schreiben(_ordner, NAME);

        using var geladen = Serverzertifikat.Laden(Netz, DateTimeOffset.UtcNow);

        geladen.Zertifikat.GetCertHashString().Should().Be(fingerabdruck);
        geladen.Zertifikat.HasPrivateKey.Should().BeTrue();
        geladen.Kette.Should().ContainSingle();
    }

    [Fact]
    public void Zertifikat_Fehlt() => Meldung(DateTimeOffset.UtcNow).Should().Contain("kein Zertifikat");

    [Fact]
    public void Zertifikat_FuerEinenAnderenNamen()
    {
        TestZertifikat.Schreiben(_ordner, "fremd.example.org", dateiname: NAME);

        Meldung(DateTimeOffset.UtcNow).Should().Contain("gilt nicht für den Namen");
    }

    [Theory]
    [InlineData(60, "abgelaufen")]
    [InlineData(-60, "gilt erst ab")]
    public void Zertifikat_AusserhalbSeinerZeit(int tage, string meldung)
    {
        TestZertifikat.Schreiben(_ordner, NAME);

        Meldung(DateTimeOffset.UtcNow.AddDays(tage)).Should().Contain(meldung);
    }

    [Fact]
    public void Zertifikat_Unlesbar()
    {
        TestZertifikat.Schreiben(_ordner, NAME);
        File.WriteAllText(Path.Combine(_ordner, NAME + ".crt"), "kein Zertifikat");

        Meldung(DateTimeOffset.UtcNow).Should().Contain("nicht lesen");
    }

    [Fact]
    public void Zertifikat_GeradeGesperrt()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Nur Windows sperrt geöffnete Dateien.");
        TestZertifikat.Schreiben(_ordner, NAME);
        using var sperre = new FileStream(Path.Combine(_ordner, NAME + ".crt"), FileMode.Open, FileAccess.Read, FileShare.None);
        var einstellungen = new EinstellungenService(Path.Combine(_ordner, "einstellungen.json"));
        var alle = einstellungen.Laden();
        alle.NetzName = NAME;
        einstellungen.Speichern(alle);

        new Zertifikatablage(einstellungen, _ordner).Lesen().GueltigBis.Should().BeNull();
        Meldung(DateTimeOffset.UtcNow).Should().Contain("nicht lesen");
    }

    // ── Hilfen ─────────────────────────────────────────────

    private string Meldung(DateTimeOffset jetzt) =>
        FluentActions.Invoking(() => Serverzertifikat.Laden(Netz, jetzt))
            .Should().Throw<WebServerException>().Which.Message;

    private static Netzzugang? Lesen(string? name = NAME, string? adresse = "192.168.1.20", string? port = "5443")
    {
        var werte = new Dictionary<string, string?>
        {
            [Netzzugang.NAME_SCHLUESSEL] = name,
            [Netzzugang.ADRESSE_SCHLUESSEL] = adresse,
            [Netzzugang.PORT_SCHLUESSEL] = port,
            [Netzzugang.ZERTIFIKATE_SCHLUESSEL] = "ordner",
        };
        return Netzzugang.Lesen(werte.GetValueOrDefault);
    }
}
