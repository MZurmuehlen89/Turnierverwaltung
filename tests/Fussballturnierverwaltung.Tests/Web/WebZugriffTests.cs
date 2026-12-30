using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Zugaenge;
using Fussballturnierverwaltung.Tests.Zugaenge;
using Fussballturnierverwaltung.Web.Anmeldung;
using Fussballturnierverwaltung.Web.Betrieb;
using Fussballturnierverwaltung.Web.Bilder;
using Fussballturnierverwaltung.Web.Sitzung;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#658 K2–K6, K11: die Pipeline von <c>Program</c> auf einem echten Kestrel, mit EF InMemory.</summary>
public sealed partial class WebZugriffTests : IAsyncLifetime
{
    private readonly StellbareZeit _zeit = new() { Jetzt = DateTimeOffset.UtcNow };
    private readonly LogSammler _log = new();
    private readonly string _schluesselOrdner = Path.Combine(Path.GetTempPath(), $"tv_webzugriff_{Guid.NewGuid():N}");
    private readonly string _datenbank = Guid.NewGuid().ToString();
    private readonly InMemoryDatabaseRoot _speicher = new();
    private WebApplication _app = null!;
    private Uri _adresse = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        Directory.CreateDirectory(_schluesselOrdner);
        _app = await ServerStartenAsync();
        _adresse = new Uri(_app.Urls.First());
        await MitDiensten(async dienste =>
        {
            var context = dienste.GetRequiredService<TurnierverwaltungDbContext>();
            context.Add(new TurnierInstanz { Id = 1, Name = "Sommerturnier", SaisonOderJahr = "2027" });
            await context.SaveChangesAsync(Ct);
        });
    }

    /// <summary>Ein Serverlauf. Datenbank und Schlüsselring überdauern ihn, wie im Betrieb.</summary>
    private async Task<WebApplication> ServerStartenAsync(
        Anfragegrenzen? grenzen = null, Action<WebApplicationBuilder>? einrichten = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        LokalerZugriff.Konfigurieren(builder.Configuration);
        einrichten?.Invoke(builder);
        builder.Logging.SetMinimumLevel(LogLevel.Trace).ClearProviders().AddProvider(_log);
        builder.Services.AddSingleton<TimeProvider>(_zeit);
        builder.Services.AddRazorComponents().AddInteractiveServerComponents();
        WebUmgebung.Registrieren(builder.Services);
        // Danach, damit diese Angaben gelten
        if (grenzen is not null) builder.Services.AddSingleton(grenzen);
        builder.Services.AddDbContext<TurnierverwaltungDbContext>(o => o.UseInMemoryDatabase(_datenbank, _speicher));
        GeheimnisSchutz.Registrieren(builder.Services, _schluesselOrdner);
        var app = builder.Build();
        app.EndpunkteEinrichten("Fussballturnierverwaltung.Web.staticwebassets.endpoints.json");
        await app.StartAsync(Ct);
        return app;
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        Directory.Delete(_schluesselOrdner, recursive: true);
    }

    // ── Ohne Anmeldung (K2) ────────────────────────

    [Theory]
    [InlineData("/")]
    [InlineData("/gibtesnicht")]
    [InlineData("/bereiche/bereich-wartung.jpg")]
    [InlineData("/abmelden")]
    public async Task OhneAnmeldung_FuehrtJedeSeiteZurAnmeldung(string pfad)
    {
        using var geraet = new Geraet(_adresse);

        (await geraet.HolenAsync(pfad)).Should().Be((HttpStatusCode.Redirect, "/anmelden"));
    }

    [Fact]
    public async Task OhneAnmeldung_BekommenBlazorUndBilderNur401()
    {
        using var geraet = new Geraet(_adresse);
        var bild = _app.Services.GetRequiredService<BildAblage>().Anmelden([0x89, 0x50, 0x4E, 0x47]);

        (await geraet.HolenAsync("/bild/" + bild)).Status.Should().Be(HttpStatusCode.Unauthorized);
        (await geraet.HolenAsync("/_blazor/initializers", EigeneSeite)).Status.Should().Be(HttpStatusCode.Unauthorized);
        using var anfrage = new HttpRequestMessage(HttpMethod.Post, "/_blazor/negotiate?negotiateVersion=1");
        anfrage.Headers.Add("Origin", _adresse.GetLeftPart(UriPartial.Authority));
        using var verbinden = await geraet.Client.SendAsync(anfrage, Ct);
        verbinden.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await verbinden.Content.ReadAsStringAsync(Ct)).Should().BeEmpty();
    }

    [Theory]
    [InlineData("/anmelden")]
    [InlineData("/zugang")]
    [InlineData("/administrator")]
    [InlineData("/anmeldung.css")]
    [InlineData("/anmeldung.js")]
    [InlineData("/favicon.ico")]
    public async Task OhneAnmeldung_SindNurDieSeitenZumAnmeldenErreichbar(string pfad)
    {
        using var geraet = new Geraet(_adresse);

        (await geraet.HolenAsync(pfad)).Status.Should().Be(HttpStatusCode.OK);
    }

    /// <summary>Wer einen Endpunkt von der Anmeldung ausnimmt, muss ihn hier eintragen.</summary>
    [Fact]
    public void OffeneEndpunkte_SindGenauDieseUndDieStatischenDateien()
    {
        var offen = _app.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Where(e => e.Metadata.All(m => m.GetType().Name != "StaticAssetDescriptor"))
            .Select(e => "/" + e.RoutePattern.RawText!.Trim('/')).Distinct();

        offen.Should().BeEquivalentTo("/anmelden", "/zugang", "/administrator", "/favicon.ico");
    }

    // ── Helfer (K5, K6) ────────────────────────────

    [Theory]
    [InlineData("/zugang")]
    [InlineData("/anmelden")]
    public async Task Helfer_MeldetSichMitQrCodeOderPinAn(string seite)
    {
        var (id, code) = await ZugangAnlegenAsync();
        using var geraet = new Geraet(_adresse);

        (await geraet.SendenAsync(seite, seite == "/zugang" ? code.Schluessel : code.Pin)).Should().Be("/");

        (await geraet.HolenAsync("/")).Status.Should().Be(HttpStatusCode.OK);
        (await geraet.HolenAsync("/_blazor/initializers", EigeneSeite)).Status.Should().Be(HttpStatusCode.OK);
        geraet.CookieLaeuftAb().Should().BeAfter(DateTime.Now.AddDays(100), "das Cookie übersteht das Schließen des Browsers");
        await MitDiensten(async d => (await d.GetRequiredService<BenutzerkontoService>().AlleAbrufenAsync(Ct))
            .Single(z => z.Id == id).Zustand.Should().Be(BenutzerZustand.Angemeldet), Benutzer.Administrator);
    }

    [Fact]
    public async Task ZweitesGeraet_BekommtEineVerstaendlicheMeldung()
    {
        var (_, code) = await ZugangAnlegenAsync();
        using var erstes = new Geraet(_adresse);
        using var zweites = new Geraet(_adresse);
        await erstes.SendenAsync("/zugang", code.Schluessel);

        var ziel = await zweites.SendenAsync("/zugang", code.Schluessel);

        ziel.Should().Be("/anmelden?grund=anderesgeraet");
        WebUtility.HtmlDecode(await zweites.Client.GetStringAsync(ziel, Ct)).Should().Contain(ZugangsFehler.AnderesGeraet.Meldung());
        (await erstes.SendenAsync("/zugang", code.Schluessel)).Should().Be("/", "dasselbe Gerät darf erneut scannen");
    }

    [Fact]
    public async Task DeaktivierterBenutzer_WirdBeimNaechstenAufrufMitGrundAbgemeldet()
    {
        var (id, code) = await ZugangAnlegenAsync();
        using var geraet = new Geraet(_adresse);
        await geraet.SendenAsync("/zugang", code.Schluessel);

        await MitDiensten(d => d.GetRequiredService<BenutzerkontoService>().DeaktiviertSetzenAsync(id, true, Ct), Benutzer.Administrator);

        (await geraet.HolenAsync("/")).Should().Be((HttpStatusCode.Redirect, "/anmelden?grund=deaktiviert"));
        (await geraet.HolenAsync("/")).Should().Be((HttpStatusCode.Redirect, "/anmelden"), "das Cookie ist gelöscht");
    }

    /// <summary>#843 K4: Abmelden nur per POST mit dem Token der eigenen Seite.</summary>
    [Fact]
    public async Task Abmelden_GehtNurAusDerEigenenSeite_UndGibtDenCodeFrei()
    {
        var (_, code) = await ZugangAnlegenAsync();
        using var erstes = new Geraet(_adresse);
        using var zweites = new Geraet(_adresse);
        await erstes.SendenAsync("/anmelden", code.Pin);
        var fremderToken = await zweites.TokenHolenAsync("/anmelden");

        (await erstes.HolenAsync("/abmelden")).Ziel.Should().NotBe("/anmelden?grund=abgemeldet");
        (await erstes.AbmeldenAsync(token: null)).Should().Be("/");
        (await erstes.AbmeldenAsync(fremderToken)).Should().Be("/");
        (await erstes.HolenAsync("/")).Status.Should().Be(HttpStatusCode.OK);

        (await erstes.AbmeldenAsync()).Should().Be("/anmelden?grund=abgemeldet");
        (await erstes.HolenAsync("/")).Status.Should().Be(HttpStatusCode.Redirect);
        (await zweites.SendenAsync("/anmelden", code.Pin)).Should().Be("/");
    }

    [Fact]
    public async Task WechselZuEinemAnderenZugang_GibtDenBisherigenFrei()
    {
        var (_, anna) = await ZugangAnlegenAsync();
        var (_, ben) = await ZugangAnlegenAsync();
        using var erstes = new Geraet(_adresse);
        using var zweites = new Geraet(_adresse);
        await erstes.SendenAsync("/zugang", anna.Schluessel);

        (await erstes.SendenAsync("/zugang", ben.Schluessel)).Should().Be("/");

        (await zweites.SendenAsync("/zugang", anna.Schluessel)).Should().Be("/");
    }

    [Fact]
    public async Task Anmelden_OhneFormularDerSeite_WirdAbgelehnt()
    {
        var (_, code) = await ZugangAnlegenAsync();
        using var geraet = new Geraet(_adresse);
        using var formular = new FormUrlEncodedContent([new("code", code.Schluessel)]);

        using var antwort = await geraet.Client.PostAsync("/zugang", formular, Ct);

        antwort.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task UnbekannterGrund_WirdNichtAngezeigt()
    {
        using var geraet = new Geraet(_adresse);

        var seite = await geraet.Client.GetStringAsync("/anmelden?grund=Ruf+0900+an", Ct);

        seite.Should().NotContain("0900").And.NotContain("role=\"alert\"");
    }

    [Fact]
    public async Task Neustart_HelferBleibtAngemeldet_AdministratorNicht()
    {
        var (_, code) = await ZugangAnlegenAsync();
        using var helfer = new Geraet(_adresse);
        using var administrator = new Geraet(_adresse);
        await helfer.SendenAsync("/zugang", code.Schluessel);
        await administrator.SendenAsync("/administrator",
            _app.Services.GetRequiredService<AdministratorLink>().Ausstellen(_adresse).Fragment[1..]);

        await using var neu = await ServerStartenAsync();
        var adresse = neu.Urls.First();

        // Cookies gelten je Host, nicht je Port: Der neue Lauf bekommt dieselben
        (await helfer.HolenAsync(adresse + "/")).Status.Should().Be(HttpStatusCode.OK);
        (await administrator.HolenAsync(adresse + "/")).Status.Should().Be(HttpStatusCode.Redirect);
    }

    // ── PIN-Sperre (K4) ────────────────────────────

    [Fact]
    public async Task NachFuenfFalschenPins_GiltAuchDieRichtigeErstNachDerWartezeit()
    {
        var (_, code) = await ZugangAnlegenAsync();
        using var geraet = new Geraet(_adresse);
        for (int i = 0; i < Fehlversuchssperre.MAX_JE_QUELLE; i++)
            (await geraet.SendenAsync("/anmelden", "falsch")).Should().Be("/anmelden?grund=unbekannt");

        (await geraet.SendenAsync("/anmelden", code.Pin)).Should().Be("/anmelden?grund=warten");

        _zeit.Weiter(Fehlversuchssperre.ZEITRAUM);
        (await geraet.SendenAsync("/anmelden", code.Pin)).Should().Be("/");
    }

    /// <summary>Wer selbst einen Zugang hat, darf damit nicht die PINs der anderen durchprobieren können.</summary>
    [Fact]
    public async Task EigeneGueltigePin_SetztDieFehlversucheNichtZurueck()
    {
        var (_, code) = await ZugangAnlegenAsync();
        using var geraet = new Geraet(_adresse);
        for (int i = 0; i < Fehlversuchssperre.MAX_JE_QUELLE - 1; i++) await geraet.SendenAsync("/anmelden", "falsch");
        (await geraet.SendenAsync("/anmelden", code.Pin)).Should().Be("/");

        (await geraet.SendenAsync("/anmelden", "falsch")).Should().Be("/anmelden?grund=unbekannt");
        (await geraet.SendenAsync("/anmelden", "falsch")).Should().Be("/anmelden?grund=warten");
    }

    /// <summary>#843 K5: Ein gesperrtes Gerät sperrt die anderen nicht.</summary>
    [Fact]
    public async Task GesperrtesGeraet_SperrtDiePinNichtFuerAndere()
    {
        var (_, code) = await ZugangAnlegenAsync();
        using var gesperrt = new Geraet(_adresse, IPAddress.Parse("127.0.0.2"));
        using var anderes = new Geraet(_adresse, IPAddress.Parse("127.0.0.3"));
        for (int i = 0; i < Fehlversuchssperre.MAX_JE_QUELLE; i++) await gesperrt.SendenAsync("/anmelden", "falsch");
        (await gesperrt.SendenAsync("/anmelden", code.Pin)).Should().Be("/anmelden?grund=warten");

        (await anderes.SendenAsync("/anmelden", code.Pin)).Should().Be("/");
    }

    /// <summary>#843 K5: Ohne Prüfung heißt: kein Fehlversuch, kein Eintrag im Protokoll.</summary>
    [Theory]
    [InlineData("/anmelden")]
    [InlineData("/zugang")]
    [InlineData("/administrator")]
    public async Task ZuLangerCode_WirdVorJederPruefungAbgewiesen(string seite)
    {
        var (_, code) = await ZugangAnlegenAsync();
        using var geraet = new Geraet(_adresse);
        var zuLang = new string('1', AnmeldeEndpunkte.CODE_HOECHSTLAENGE + 1);

        for (int i = 0; i <= Fehlversuchssperre.MAX_JE_QUELLE; i++)
            (await geraet.SendenAsync(seite, zuLang)).Should().Be("/anmelden?grund=unbekannt");

        await MitDiensten(async d => (await d.GetRequiredService<TurnierverwaltungDbContext>().Anmeldeprotokoll.CountAsync(Ct))
            .Should().Be(0));
        (await geraet.SendenAsync("/anmelden", code.Pin)).Should().Be("/");
    }

    [Fact]
    public async Task UebergrosseAnfrage_WirdNichtGelesen()
    {
        using var geraet = new Geraet(_adresse);
        using var formular = new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", await geraet.TokenHolenAsync("/anmelden")),
            new("code", new string('1', 20_000))
        ]);

        using var antwort = await geraet.Client.PostAsync("/anmelden", formular, Ct);

        ((int)antwort.StatusCode).Should().BeInRange(400, 499);
    }

    // ── Administrator (K3) ─────────────────────────

    [Fact]
    public async Task EinmalLink_MeldetGenauEinenBrowserAlsAdministratorAn()
    {
        var code = _app.Services.GetRequiredService<AdministratorLink>().Ausstellen(_adresse).Fragment[1..];
        using var browser = new Geraet(_adresse);
        using var anderer = new Geraet(_adresse);

        (await browser.SendenAsync("/administrator", code)).Should().Be("/");
        (await anderer.SendenAsync("/administrator", code)).Should().Be("/anmelden?grund=link");

        (await browser.HolenAsync("/")).Status.Should().Be(HttpStatusCode.OK);
        (await anderer.HolenAsync("/")).Status.Should().Be(HttpStatusCode.Redirect);
        browser.CookieLaeuftAb().Should().Be(DateTime.MinValue, "die Anmeldung endet mit dem Browser");
    }

    [Fact]
    public async Task Abmelden_DesAdministrators_BeendetAlleSeineAnmeldungen()
    {
        var link = _app.Services.GetRequiredService<AdministratorLink>();
        using var erstes = new Geraet(_adresse);
        using var zweites = new Geraet(_adresse);
        await erstes.SendenAsync("/administrator", link.Ausstellen(_adresse).Fragment[1..]);
        await zweites.SendenAsync("/administrator", link.Ausstellen(_adresse).Fragment[1..]);

        await zweites.AbmeldenAsync();

        (await erstes.HolenAsync("/")).Status.Should().Be(HttpStatusCode.Redirect);
    }

    [Fact]
    public async Task Administrator_EinesFrueherenServerlaufs_GiltNicht()
    {
        var frueher = new AnmeldePruefung(_app.Services).Administrator().AlsPrincipal();

        var pruefung = _app.Services.GetRequiredService<AnmeldePruefung>();

        (await pruefung.PruefenAsync(frueher, Ct)).Benutzer.Should().BeNull();
        (await pruefung.PruefenAsync(pruefung.Administrator().AlsPrincipal(), Ct)).Benutzer.Should().Be(Benutzer.Administrator);
    }
    /// <summary>#847: Ein App-Administrator meldet sich mit seinem eigenen Code an und ist trotzdem Administrator. Meldet er
    /// sich ab, endet nur seine Anmeldung, nicht die am Host.</summary>
    [Fact]
    public async Task AppAdministrator_MeldetSichMitPinAn_UndBeendetNurSeineAnmeldung()
    {
        var (_, code) = await ZugangAnlegenAsync(appAdministrator: true);
        using var host = new Geraet(_adresse);
        using var geraet = new Geraet(_adresse);
        await host.SendenAsync("/administrator", _app.Services.GetRequiredService<AdministratorLink>().Ausstellen(_adresse).Fragment[1..]);

        (await geraet.SendenAsync("/anmelden", code.Pin)).Should().Be("/");
        (await geraet.HolenAsync("/")).Status.Should().Be(HttpStatusCode.OK);

        await geraet.AbmeldenAsync();
        (await geraet.HolenAsync("/")).Status.Should().Be(HttpStatusCode.Redirect);
        (await host.HolenAsync("/")).Status.Should().Be(HttpStatusCode.OK);
    }

    // ── Rückfrage bei bestehender Anmeldung (#864) ─

    [Theory]
    [InlineData("/zugang")]
    [InlineData("/administrator")]
    public async Task Codeseite_FragtAngemeldeteHelferMitNamenNach(string seite)
    {
        var (_, code) = await ZugangAnlegenAsync();
        using var geraet = new Geraet(_adresse);
        (await geraet.Client.GetStringAsync(seite, Ct)).Should().NotContain("id=\"code-rueckfrage\"", "niemand ist angemeldet");
        await geraet.SendenAsync("/anmelden", code.Pin);

        var html = WebUtility.HtmlDecode(await geraet.Client.GetStringAsync(seite, Ct));

        html.Should().Contain("id=\"code-rueckfrage\"").And.Contain("Feld 1 – Anna");
    }

    /// <summary>Der Einmal-Link wechselt beim angemeldeten Administrator kein Konto, ein Helfer-Code schon.</summary>
    [Theory]
    [InlineData("/zugang", true)]
    [InlineData("/administrator", false)]
    public async Task Codeseite_FragtDenAdministratorNurBeiEinemKontowechsel(string seite, bool rueckfrage)
    {
        using var geraet = new Geraet(_adresse);
        await geraet.SendenAsync("/administrator", _app.Services.GetRequiredService<AdministratorLink>().Ausstellen(_adresse).Fragment[1..]);

        var html = await geraet.Client.GetStringAsync(seite, Ct);

        html.Contains("id=\"code-rueckfrage\"").Should().Be(rueckfrage);
    }

    // ── Kopfzeilen (#843 K7) ───────────────────────

    [Theory]
    [InlineData("/")]
    [InlineData("/anmelden")]
    [InlineData("/zugang")]
    [InlineData("/anmeldung.js")]
    [InlineData("/gibtesnicht")]
    [InlineData("/bild/keines")]
    [InlineData("/_blazor/initializers")]
    public async Task JedeAntwort_TraegtRichtlinieEinbettungsverbotUndNosniff(string pfad)
    {
        using var geraet = new Geraet(_adresse);

        using var antwort = await geraet.Client.GetAsync(pfad, Ct);

        Richtlinie(antwort).Should().Contain("default-src 'self'").And.Contain("frame-ancestors 'none'")
            .And.NotContain("unsafe-eval");
        antwort.Headers.GetValues("X-Content-Type-Options").Should().Equal("nosniff");
        antwort.Headers.Contains("Strict-Transport-Security").Should().BeFalse("ohne HTTPS gilt HSTS nicht");
    }

    /// <summary>Dass die Import-Map ihn trägt, zeigen die Web-Tests: Ohne ihn meldet der Browser einen Verstoß.</summary>
    [Fact]
    public async Task Richtlinie_HatJeAntwortEinenNeuenEinmalwert()
    {
        using var geraet = new Geraet(_adresse);

        using var erste = await geraet.Client.GetAsync("/anmelden", Ct);
        using var zweite = await geraet.Client.GetAsync("/anmelden", Ct);

        Richtlinie(erste).Should().Contain("'nonce-").And.NotBe(Richtlinie(zweite));
    }

    private static string Richtlinie(HttpResponseMessage antwort) =>
        antwort.Headers.GetValues("Content-Security-Policy").Should().ContainSingle().Which;

    // ── Geheimnisse (K11) ──────────────────────────

    [Fact]
    public async Task Log_EnthaeltAuchAufDerFeinstenStufeKeinenCode()
    {
        var (_, code) = await ZugangAnlegenAsync();
        var link = _app.Services.GetRequiredService<AdministratorLink>().Ausstellen(_adresse).Fragment[1..];
        using var geraet = new Geraet(_adresse);
        await geraet.SendenAsync("/zugang", code.Schluessel);
        await geraet.SendenAsync("/anmelden", code.Pin);
        await geraet.SendenAsync("/administrator", link);

        var log = _log.Text;
        log.Should().Contain("/zugang", "sonst prüft der Test nichts");
        new[] { code.Schluessel, code.Pin, link }.Any(log.Contains).Should().BeFalse();
    }

    // ── Hilfen ─────────────────────────────────────

    /// <summary>Was der Browser an ein gewöhnliches GET der eigenen Seite hängt.</summary>
    private static readonly (string, string) EigeneSeite = ("Sec-Fetch-Site", "same-origin");

    private async Task<(int Id, ZugangCode Code)> ZugangAnlegenAsync(bool appAdministrator = false)
    {
        (int, ZugangCode) ergebnis = default;
        await MitDiensten(async dienste =>
        {
            var verwaltung = dienste.GetRequiredService<BenutzerkontoService>();
            int id = await verwaltung.AnlegenAsync(new("Feld 1 – Anna", _zeit.Jetzt.UtcDateTime.AddDays(1), appAdministrator), Ct);
            ergebnis = (id, (await verwaltung.CodeAbrufenAsync(id, Ct))!);
        }, Benutzer.Administrator);
        return ergebnis;
    }

    private async Task MitDiensten(Func<IServiceProvider, Task> aktion, Benutzer? benutzer = null)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<SitzungsBenutzer>().Setzen(benutzer ?? Benutzer.Server);
        await aktion(scope.ServiceProvider);
    }

    /// <summary>Ein Browser ohne Oberfläche: eigene Cookies, folgt keiner Umleitung.</summary>
    private sealed partial class Geraet : IDisposable
    {
        private readonly CookieContainer _cookies = new();
        private readonly Uri _adresse;

        /// <param name="quelle">Andere Adresse auf diesem Rechner (127.0.0.x): für den Server ein anderes Gerät.</param>
        /// <param name="anpassen">Für die Freigabe im Netz: Name auflösen und Zertifikat prüfen.</param>
        public Geraet(Uri adresse, IPAddress? quelle = null, Action<SocketsHttpHandler>? anpassen = null)
        {
            _adresse = adresse;
            var handler = new SocketsHttpHandler { CookieContainer = _cookies, AllowAutoRedirect = false };
            if (quelle is not null) handler.ConnectCallback = (verbindung, ct) => VonAdresseVerbindenAsync(quelle, verbindung, ct);
            anpassen?.Invoke(handler);
            Client = new HttpClient(handler) { BaseAddress = adresse };
        }

        private static async ValueTask<Stream> VonAdresseVerbindenAsync(
            IPAddress quelle, SocketsHttpConnectionContext verbindung, CancellationToken ct)
        {
            var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            socket.Bind(new IPEndPoint(quelle, 0));
            await socket.ConnectAsync(verbindung.DnsEndPoint, ct);
            return new NetworkStream(socket, ownsSocket: true);
        }

        public HttpClient Client { get; }

        public async Task<(HttpStatusCode Status, string? Ziel)> HolenAsync(string pfad, params (string Name, string Wert)[] kopf)
        {
            using var anfrage = new HttpRequestMessage(HttpMethod.Get, pfad);
            foreach (var (name, wert) in kopf) anfrage.Headers.Add(name, wert);
            using var antwort = await Client.SendAsync(anfrage, Ct);
            return (antwort.StatusCode, Ziel(antwort));
        }

        public async Task<string> TokenHolenAsync(string seite) =>
            FormularToken().Match(await Client.GetStringAsync(seite, Ct)).Groups[1].Value;

        /// <summary>Schickt das Abmelde-Formular der Startseite ab.</summary>
        public async Task<string?> AbmeldenAsync() => await AbmeldenAsync(await TokenHolenAsync("/"));

        public async Task<string?> AbmeldenAsync(string? token)
        {
            using var formular = new FormUrlEncodedContent(
                token is null ? [] : [new KeyValuePair<string, string>("__RequestVerificationToken", token)]);
            using var antwort = await Client.PostAsync("/abmelden", formular, Ct);
            antwort.StatusCode.Should().Be(HttpStatusCode.Redirect);
            return Ziel(antwort);
        }

        /// <summary>Öffnet die Seite und schickt ihr Formular ab, wie es der Browser täte.</summary>
        public async Task<string?> SendenAsync(string seite, string code)
        {
            using var formular = new FormUrlEncodedContent(
            [
                new("__RequestVerificationToken", await TokenHolenAsync(seite)), new("code", code)
            ]);
            using var antwort = await Client.PostAsync(seite, formular, Ct);
            antwort.StatusCode.Should().Be(HttpStatusCode.Redirect);
            return Ziel(antwort);
        }

        public DateTime CookieLaeuftAb() => _cookies.GetCookies(_adresse)[AnmeldeDienste.COOKIE]!.Expires;

        public bool CookieNurUeberHttps() => _cookies.GetCookies(_adresse)[AnmeldeDienste.COOKIE]!.Secure;

        public void Dispose() => Client.Dispose();

        private static string? Ziel(HttpResponseMessage antwort) =>
            antwort.Headers.Location is not { } ziel ? null : ziel.IsAbsoluteUri ? ziel.PathAndQuery : ziel.OriginalString;

        [GeneratedRegex("name=\"__RequestVerificationToken\" value=\"([^\"]+)\"")]
        private static partial Regex FormularToken();
    }

    private sealed class LogSammler : ILoggerProvider, ILogger
    {
        private readonly System.Collections.Concurrent.ConcurrentQueue<string> _zeilen = new();

        public string Text => string.Join('\n', _zeilen);

        public ILogger CreateLogger(string categoryName) => this;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => _zeilen.Enqueue(formatter(state, exception) + exception);
        public void Dispose() { }
    }
}
