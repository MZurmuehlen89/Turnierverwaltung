using System.Net;
using System.Net.Sockets;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Webzugang;
using Fussballturnierverwaltung.Tests.Webzugang;
using Fussballturnierverwaltung.Web.Betrieb;
using Microsoft.AspNetCore.Builder;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#843 K1–K3, K7: die Freigabe im Netz auf einem echten Kestrel mit Testzertifikat. Als Adresse im Netz steht
/// eine zweite Adresse dieses Rechners, als Name einer, den nur der Test auflöst.</summary>
public sealed partial class WebZugriffTests
{
    private const string NETZNAME = "turnier.test";
    private static readonly IPAddress Netzadresse = IPAddress.Parse("127.0.0.2");
    private string _fingerabdruck = "";

    [Fact]
    public async Task OhneFreigabe_LauschtDerServerNurAnSeinerLokalenAdresse()
    {
        await using var server = await ServerStartenAsync(einrichten: builder =>
            Netzbetrieb.Einrichten(builder, _zeit).Should().BeNull());

        server.Urls.Should().ContainSingle().Which.Should().StartWith("http://127.0.0.1:");
    }

    [Fact]
    public void Freigabe_NichtNebenEingetragenenKestrelEndpunkten()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["Kestrel:Endpoints:Web:Url"] = "http://localhost:5080";
        foreach (var (name, wert) in new Netzzugang(NETZNAME, Netzadresse, 0, "ordner").Umgebung())
            builder.Configuration[name.Replace("__", ":")] = wert;

        Netzbetrieb.Einrichten(builder, _zeit).Should().Contain("Kestrel:Endpoints");
    }

    [Fact]
    public async Task Freigabe_LauschtLokalUndMitHttpsAnGenauEinerAdresse()
    {
        await using var server = await FreigabeStartenAsync();

        server.Urls.Select(u => (new Uri(u).Scheme, new Uri(u).Host))
            .Should().BeEquivalentTo([("http", "127.0.0.1"), ("https", Netzadresse.ToString())]);
    }

    [Fact]
    public async Task Freigabe_UeberHttps_MitHsts_UndDasAnmeldeCookieGiltNurDort()
    {
        var (_, code) = await ZugangAnlegenAsync();
        await using var server = await FreigabeStartenAsync();
        using var geraet = Netzgeraet(server);

        using var seite = await geraet.Client.GetAsync("/anmelden", Ct);
        seite.Headers.GetValues("Strict-Transport-Security").Should().ContainSingle();
        await geraet.SendenAsync("/anmelden", code.Pin);

        geraet.CookieNurUeberHttps().Should().BeTrue();
        (await geraet.HolenAsync("/")).Status.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Freigabe_FremderNameUndFremdeHerkunftBleibenDraussen()
    {
        await using var server = await FreigabeStartenAsync();
        using var geraet = Netzgeraet(server);
        var eigene = geraet.Client.BaseAddress!.GetLeftPart(UriPartial.Authority);

        using var fremderName = new HttpRequestMessage(HttpMethod.Get, "/anmelden");
        fremderName.Headers.Host = "evil.example";
        using var antwort = await geraet.Client.SendAsync(fremderName, Ct);

        antwort.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await geraet.HolenAsync("/_blazor/initializers", ("Origin", "https://evil.example"))).Status
            .Should().Be(HttpStatusCode.Forbidden);
        (await geraet.HolenAsync("/_blazor/initializers")).Status.Should().Be(HttpStatusCode.Forbidden);
        // Die eigene Herkunft kommt durch bis zur Anmeldung
        (await geraet.HolenAsync("/_blazor/initializers", ("Origin", eigene))).Status
            .Should().Be(HttpStatusCode.Unauthorized);
    }

    private async Task<WebApplication> FreigabeStartenAsync()
    {
        var ordner = Path.Combine(_schluesselOrdner, "zertifikate");
        _fingerabdruck = TestZertifikat.Schreiben(ordner, NETZNAME);
        var netz = new Netzzugang(NETZNAME, Netzadresse, Port: 0, ordner);
        return await ServerStartenAsync(einrichten: builder =>
        {
            foreach (var (name, wert) in netz.Umgebung()) builder.Configuration[name.Replace("__", ":")] = wert;
            Netzbetrieb.Einrichten(builder, TimeProvider.System).Should().BeNull();
        });
    }

    /// <summary>Ein Gerät, das den Namen auf die Netzadresse auflöst und nur dem Testzertifikat traut.</summary>
    private Geraet Netzgeraet(WebApplication server)
    {
        int port = server.Urls.Select(u => new Uri(u)).Single(u => u.Scheme == Uri.UriSchemeHttps).Port;
        return new Geraet(new Uri($"https://{NETZNAME}:{port}"), anpassen: handler =>
        {
            handler.ConnectCallback = async (_, ct) =>
            {
                var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                await socket.ConnectAsync(new IPEndPoint(Netzadresse, port), ct);
                return new NetworkStream(socket, ownsSocket: true);
            };
            handler.SslOptions.RemoteCertificateValidationCallback =
                (_, zertifikat, _, _) => zertifikat?.GetCertHashString() == _fingerabdruck;
        });
    }
}
