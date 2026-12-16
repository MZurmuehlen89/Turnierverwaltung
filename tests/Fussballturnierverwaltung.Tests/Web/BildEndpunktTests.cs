using System.Net;
using FluentAssertions;
using Fussballturnierverwaltung.Web.Betrieb;
using Fussballturnierverwaltung.Web.Bilder;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#797 K4: <c>/bild/{schlüssel}</c> gegen einen echten Kestrel auf 127.0.0.1 (wie <see cref="LokalerZugriffTests"/>).</summary>
public sealed class BildEndpunktTests : IAsyncLifetime
{
    private static readonly byte[] _png = [0x89, 0x50, 0x4E, 0x47, 1, 2, 3];
    private WebApplication _app = null!;
    private HttpClient _client = null!;
    private string _adresse = null!;
    private string _schluessel = null!;

    public async ValueTask InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        LokalerZugriff.Konfigurieren(builder.Configuration);
        builder.Services.AddSingleton<BildAblage>();
        _app = builder.Build();
        _app.MapBilder();
        _schluessel = _app.Services.GetRequiredService<BildAblage>().Schluessel(_png);
        await _app.StartAsync();
        _adresse = _app.Urls.First();
        _client = new HttpClient();
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Fact]
    public async Task BekannterSchluessel_LiefertDasBildMitCacheKopfzeilen()
    {
        using var antwort = await _client.GetAsync($"{_adresse}/bild/{_schluessel}");

        antwort.StatusCode.Should().Be(HttpStatusCode.OK);
        antwort.Content.Headers.ContentType!.MediaType.Should().Be("image/png");
        antwort.Headers.CacheControl!.ToString().Should().Be("public, max-age=31536000, immutable");
        antwort.Headers.GetValues("X-Content-Type-Options").Should().Equal("nosniff");
        (await antwort.Content.ReadAsByteArrayAsync()).Should().Equal(_png);
    }

    [Fact]
    public async Task UnbekannterSchluessel_Gibt404()
    {
        using var antwort = await _client.GetAsync($"{_adresse}/bild/gibtesnicht");

        antwort.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task FremderHost_Gibt400()
    {
        using var anfrage = new HttpRequestMessage(HttpMethod.Get, $"{_adresse}/bild/{_schluessel}");
        anfrage.Headers.Host = "evil.example";

        using var antwort = await _client.SendAsync(anfrage);

        antwort.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
