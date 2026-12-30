using System.Net;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Webzugang;
using Fussballturnierverwaltung.Web.Betrieb;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>Nur localhost (#795, K2 = K6 aus #611). Host- und Herkunftsprüfung laufen gegen einen echten Kestrel auf
/// 127.0.0.1, mit selbst gesetzten Kopfzeilen; die Adressprüfung ist rein.</summary>
public sealed class LokalerZugriffTests : IAsyncLifetime
{
    private WebApplication _app = null!;
    private HttpClient _client = null!;
    private string _adresse = null!;

    public async ValueTask InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        LokalerZugriff.Konfigurieren(builder.Configuration);
        _app = builder.Build();
        _app.HerkunftPruefen();
        _app.MapGet("/", () => "seite");
        _app.MapGet("/_blazor/negotiate", () => "verbindung");
        await _app.StartAsync();
        _adresse = _app.Urls.First();
        _client = new HttpClient();
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    // ── Host ───────────────────────────────────────────────

    [Theory]
    [InlineData("localhost", HttpStatusCode.OK)]
    [InlineData("localhost:5099", HttpStatusCode.OK)]
    [InlineData("127.0.0.1", HttpStatusCode.OK)]
    [InlineData("[::1]:5099", HttpStatusCode.OK)]
    [InlineData("evil.example", HttpStatusCode.BadRequest)]
    [InlineData("evil.example:5099", HttpStatusCode.BadRequest)]
    [InlineData("192.168.1.20", HttpStatusCode.BadRequest)]
    public async Task Host_NurLokaleNamenWerdenBedient(string host, HttpStatusCode erwartet)
    {
        var antwort = await SendenAsync("/", host: host);

        antwort.Should().Be(erwartet);
    }

    // ── Herkunft ───────────────────────────────────────────

    [Fact]
    public async Task Herkunft_EigenerOriginGehtDurch()
    {
        (await SendenAsync("/_blazor/negotiate", origin: _adresse)).Should().Be(HttpStatusCode.OK);
    }

    /// <summary>#843 K3: Ein gewöhnliches GET der eigenen Seite kommt ohne <c>Origin</c>, aber mit
    /// <c>Sec-Fetch-Site</c>.</summary>
    [Fact]
    public async Task Herkunft_OhneOrigin_ReichtSecFetchSiteSameOrigin()
    {
        (await SendenAsync("/_blazor/negotiate", fetchSite: "same-origin")).Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("cross-site")]
    [InlineData("same-site")]
    [InlineData("none")]
    public async Task Herkunft_OhneOriginUndOhneEigeneAngabeWirdAbgelehnt(string? fetchSite)
    {
        (await SendenAsync("/_blazor/negotiate", fetchSite: fetchSite)).Should().Be(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("http://evil.example")]
    [InlineData("https://127.0.0.1")]
    [InlineData("http://localhost:9")]
    [InlineData("null")]
    public async Task Herkunft_FremderOriginWirdAbgelehnt(string origin)
    {
        (await SendenAsync("/_blazor/negotiate", origin: origin)).Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Herkunft_GiltNurFuerBlazor_SeitenBleibenErreichbar()
    {
        (await SendenAsync("/", origin: "http://evil.example")).Should().Be(HttpStatusCode.OK);
    }

    // ── Adresse ────────────────────────────────────────────

    [Theory]
    [InlineData("http://localhost:5099")]
    [InlineData("http://127.0.0.1:5099")]
    [InlineData("https://[::1]:5099")]
    [InlineData("http://localhost:0")]
    [InlineData("http://localhost:5099;http://127.0.0.1:5100")]
    public void Adresse_LokaleAdressenSindErlaubt(string urls) =>
        LokalerZugriff.AdressFehler(Konfiguration(("urls", urls))).Should().BeNull();

    [Theory]
    [InlineData("http://0.0.0.0:5099")]
    [InlineData("http://[::]:5099")]
    [InlineData("http://*:5099")]
    [InlineData("http://+:5099")]
    [InlineData("http://192.168.1.20:5099")]
    [InlineData("http://meinpc:5099")]
    [InlineData("http://localhost:5099;http://0.0.0.0:5100")]
    [InlineData("unix:/tmp/tv.sock")]
    public void Adresse_JedeAndereVerhindertDenStart(string urls) =>
        LokalerZugriff.AdressFehler(Konfiguration(("urls", urls))).Should().Contain("localhost");

    [Fact]
    public void Adresse_KestrelEndpunktMitFremderAdresseVerhindertDenStart() =>
        LokalerZugriff.AdressFehler(Konfiguration(("Kestrel:Endpoints:Web:Url", "http://0.0.0.0:80")))
            .Should().Contain("0.0.0.0");

    [Theory]
    [InlineData("HTTP_PORTS")]
    [InlineData("HTTPS_PORTS")]
    public void Adresse_PortFreigabeOhneAdresseBindetAnAlleSchnittstellen(string schluessel) =>
        LokalerZugriff.AdressFehler(Konfiguration((schluessel, "8080"))).Should().Contain(schluessel);

    [Fact]
    public void Adresse_OhneAngabeGiltDerLokaleStandard() =>
        LokalerZugriff.AdressFehler(Konfiguration()).Should().BeNull();

    // ── Freigabe im Netz (#843) ────────────────────────────

    private static readonly Netzzugang Netz = new("turnier.example.org", IPAddress.Parse("192.168.1.20"), 5443, "x");

    [Theory]
    [InlineData("http://localhost:5080;https://192.168.1.20:5443")]
    [InlineData("https://192.168.1.20:5443/")]
    public void Freigabe_LocalhostUndGenauDieEineAdresseSindErlaubt(string urls) =>
        LokalerZugriff.AdressFehler(Konfiguration(("urls", urls)), Netz).Should().BeNull();

    [Theory]
    [InlineData("http://192.168.1.20:5443")]
    [InlineData("http://192.168.1.20:5080")]
    [InlineData("https://192.168.1.20:5444")]
    [InlineData("https://192.168.1.21:5443")]
    [InlineData("https://0.0.0.0:5443")]
    [InlineData("https://*:5443")]
    [InlineData("https://turnier.example.org:5443")]
    public void Freigabe_JedeAndereAdresseVerhindertDenStart(string urls) =>
        LokalerZugriff.AdressFehler(Konfiguration(("urls", urls)), Netz).Should().Contain(urls);

    [Fact]
    public void Freigabe_DerNameGiltAlsHost_AndereNamenNicht()
    {
        LokalerZugriff.IstErlaubterHost("turnier.example.org", Netz).Should().BeTrue();
        LokalerZugriff.IstErlaubterHost("localhost", Netz).Should().BeTrue();
        LokalerZugriff.IstErlaubterHost("evil.example", Netz).Should().BeFalse();
        LokalerZugriff.IstErlaubterHost("192.168.1.20", Netz).Should().BeFalse("Geräte rufen den Namen");
        LokalerZugriff.IstErlaubterHost("turnier.example.org").Should().BeFalse("ohne Freigabe nur dieser Rechner");
    }

    // ── Hilfen ─────────────────────────────────────────────

    private static IConfiguration Konfiguration(params (string Schluessel, string Wert)[] werte) =>
        new ConfigurationBuilder().AddInMemoryCollection(
            werte.ToDictionary(w => w.Schluessel, w => (string?)w.Wert)).Build();

    private async Task<HttpStatusCode> SendenAsync(
        string pfad, string? host = null, string? origin = null, string? fetchSite = null)
    {
        using var anfrage = new HttpRequestMessage(HttpMethod.Get, _adresse + pfad);
        if (host is not null) anfrage.Headers.Host = host;
        if (origin is not null) anfrage.Headers.TryAddWithoutValidation("Origin", origin);
        if (fetchSite is not null) anfrage.Headers.TryAddWithoutValidation("Sec-Fetch-Site", fetchSite);
        using var antwort = await _client.SendAsync(anfrage);
        return antwort.StatusCode;
    }
}
