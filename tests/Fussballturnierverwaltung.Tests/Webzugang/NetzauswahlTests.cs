using System.Net;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Webzugang;
using Fussballturnierverwaltung.Infrastructure.Webzugang;

namespace Fussballturnierverwaltung.Tests.Webzugang;

/// <summary>#843 K18 und die Firewall-Regel: welcher Anschluss zählt, wann die Firewall durchlässt und womit die Regel
/// angelegt wird.</summary>
public sealed class NetzauswahlTests
{
    private const string PROGRAMM = @"C:\Programme\Turnier verwaltung\web\Fussballturnierverwaltung.Web.exe";

    // ── Anschluss ──────────────────────────────────────────

    [Fact]
    public void Bevorzugt_DerMitDerKleinstenMetrik()
    {
        var wlan = Anschluss(Verbindungsart.Wlan, metrik: 50);
        var kabel = Anschluss(Verbindungsart.Kabel, metrik: 25);

        Netzauswahl.Bevorzugt([wlan, kabel]).Should().Be(kabel);
    }

    [Fact]
    public void Bevorzugt_NieVpnOderVirtuell_AuchWennWindowsSieVorzieht()
    {
        var vpn = Anschluss(null, metrik: 1, eingebaut: false);
        var virtuell = Anschluss(Verbindungsart.Kabel, metrik: 2, eingebaut: false);
        var mobilfunk = Anschluss(null, metrik: 3);
        var wlan = Anschluss(Verbindungsart.Wlan, metrik: 50);

        Netzauswahl.Bevorzugt([vpn, virtuell, mobilfunk, wlan]).Should().Be(wlan);
        Netzauswahl.Bevorzugt([vpn, virtuell, mobilfunk]).Should().BeNull();
    }

    // ── Firewall ───────────────────────────────────────────

    [Theory]
    [InlineData("5443", 2, true)]
    [InlineData("*", 0x7FFFFFFF, true)]
    [InlineData("80,5000-6000", 3, true)]
    [InlineData("5444", 2, false)]
    [InlineData("80,5444-6000", 2, false)]
    [InlineData("RPC", 2, false)]
    [InlineData("5443", 4, false)]
    [InlineData("5443", 1, false)]
    public void Firewall_PortUndProfilMuessenPassen(string ports, int profile, bool laesstDurch) =>
        LaesstDurch(Regel(ports: ports, profile: profile)).Should().Be(laesstDurch);

    [Fact]
    public void Firewall_NurEingeschalteteEingehendeTcpRegelnDesProgramms()
    {
        LaesstDurch().Should().BeFalse();
        LaesstDurch(Regel() with { Aktiv = false }).Should().BeFalse();
        LaesstDurch(Regel() with { Eingehend = false }).Should().BeFalse();
        LaesstDurch(Regel() with { Protokoll = 17 }).Should().BeFalse();
        LaesstDurch(Regel() with { Programm = @"C:\anderes.exe" }).Should().BeFalse();
        LaesstDurch(Regel() with { Programm = PROGRAMM.ToUpperInvariant(), Protokoll = 256 }).Should().BeTrue();
    }

    [Fact]
    public void Firewall_EineSperrregelGehtVor() =>
        LaesstDurch(Regel(), Regel(ports: "*") with { Erlaubt = false }).Should().BeFalse();

    [Fact]
    public void Firewall_DerBefehlRaeumtAufUndErlaubtNurDasNoetige() =>
        WindowsFirewall.Befehl(@"C:\Windows\netsh.exe", PROGRAMM, 5443).Should().Be(
            "/d /v:off /s /c \""
            + $"\"C:\\Windows\\netsh.exe\" advfirewall firewall delete rule name=all dir=in program=\"{PROGRAMM}\""
            + " & "
            + "\"C:\\Windows\\netsh.exe\" advfirewall firewall add rule name=\"Turnierverwaltung Web-Zugang\" dir=in "
            + $"action=allow program=\"{PROGRAMM}\" protocol=TCP localport=5443 profile=private remoteip=localsubnet\"");

    [Theory]
    [InlineData(@"C:\%TEMP%\web.exe")]
    [InlineData("C:\\a\" & calc & \"\\web.exe")]
    public void Firewall_KeinBefehlFuerEinenPfadDenCmdAuslegte(string programm) =>
        WindowsFirewall.Befehl("netsh.exe", programm, 5443).Should().BeNull();

    // ── Windows selbst ─────────────────────────────────────

    /// <summary>Nur lesend: die Aufrufe und Schnittstellen passen zu diesem Windows.</summary>
    [Fact]
    public async Task Windows_NetzUndFirewallLassenSichOhneAdminrechteLesen()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Nur unter Windows.");
        using var netzwerk = new WindowsNetzwerk(Microsoft.Extensions.Logging.Abstractions.NullLogger<WindowsNetzwerk>.Instance);
        var firewall = new WindowsFirewall(() => PROGRAMM, Microsoft.Extensions.Logging.Abstractions.NullLogger<WindowsFirewall>.Instance);

        var verbindung = await netzwerk.VerwendetAsync();

        (await firewall.LaesstDurchAsync(5443)).Should().BeFalse("für dieses Programm gibt es keine Regel");
        // Ohne Netz (etwa in einer abgeschotteten Umgebung) gibt es nichts zu prüfen
        if (verbindung is null) return;
        verbindung.Netzname.Should().NotBeEmpty();
        verbindung.Adresse.Should().NotBe(IPAddress.Any);
    }

    // ── Hilfen ─────────────────────────────────────────────

    private static Netzadapter Anschluss(Verbindungsart? art, int metrik, bool eingebaut = true) =>
        new(Guid.NewGuid(), eingebaut, art, IPAddress.Parse("192.168.1.20"), IPAddress.Parse("192.168.1.1"), metrik);

    private static Firewallregel Regel(string ports = "5443", int profile = 2) =>
        new(PROGRAMM, Aktiv: true, Eingehend: true, Erlaubt: true, Protokoll: 6, ports, profile);

    private static bool LaesstDurch(params Firewallregel[] regeln) => Firewallpruefung.LaesstDurch(regeln, PROGRAMM, 5443);
}
