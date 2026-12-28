using System.Security.Claims;
using Bunit;
using Bunit.TestDoubles;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Tests.Zugaenge;
using Fussballturnierverwaltung.Web.Anmeldung;
using Fussballturnierverwaltung.Web.Components;
using Fussballturnierverwaltung.Web.Sitzung;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#658 K7, K9, K13, #847 K5: Das Wurzel-Bauteil lässt nur Angemeldete herein und bemerkt laufend, was der Administrator
/// am Zugang ändert. Der echte Browser folgt in den Web-Tests.</summary>
public sealed class OffeneSitzungTests : IAsyncLifetime
{
    private const string HAUPTFENSTER = "[data-testid='Hauptfenster']";
    private const string BENUTZER = "[data-testid='Hauptfenster.Benutzer']";

    private readonly StellbareZeit _zeit = new();
    private readonly AnmeldungAttrappe _anmeldung = new();
    private BunitContext _kontext = null!;

    public ValueTask InitializeAsync()
    {
        _kontext = KomponentenUmgebung.Erstellen(dienste =>
        {
            dienste.AddScoped<SitzungsBenutzer>();
            dienste.AddSingleton<TimeProvider>(_zeit);
            dienste.AddSingleton<AuthenticationStateProvider>(_anmeldung);
            dienste.AddSingleton(new SitzungsPruefabstand(TimeSpan.FromMilliseconds(30)));
        });
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync() => await _kontext.DisposeAsync();

    [Fact]
    public async Task OhneAnmeldung_ErscheintKeineSeite()
    {
        var wurzel = _kontext.Render<Routes>();

        await wurzel.AbwartenAsync(() => Adresse().Should().Be("/anmelden"));
        wurzel.FindAll(HAUPTFENSTER).Should().BeEmpty();
    }

    [Fact]
    public void Administrator_SiehtDieOberflaeche()
    {
        _anmeldung.Benutzer = _kontext.Services.GetRequiredService<AnmeldePruefung>().Administrator().AlsPrincipal();

        var wurzel = _kontext.Render<Routes>();

        wurzel.WaitForAssertion(() => wurzel.Find(BENUTZER).TextContent.Should().Be("Administrator"));
    }

    public static TheoryData<string, string> Enden => new()
    {
        { "deaktiviert", "deaktiviert" }, { "anonymisiert", "deaktiviert" }, { "neuer Code", "unbekannt" }, { "abgelaufen", "abgelaufen" }
    };

    [Theory]
    [MemberData(nameof(Enden))]
    public async Task GiltDerZugangNichtMehr_VerschwindetDieOffeneSeite(string anlass, string grund)
    {
        int id = await AnmeldenAsync("Feld 1 – Anna");
        var wurzel = _kontext.Render<Routes>();
        wurzel.WaitForAssertion(() => wurzel.Find(BENUTZER).TextContent.Should().Be("Feld 1 – Anna"));

        if (anlass == "abgelaufen") _zeit.Weiter(TimeSpan.FromDays(2));
        else
            await MitVerwaltungAsync(v => anlass switch
            {
                "deaktiviert" => v.DeaktiviertSetzenAsync(id, true),
                "anonymisiert" => v.AnonymisierenAsync(id),
                _ => v.CodeErneuernAsync(id)
            });

        // Bei abgelaufener Frist hängt ihr Ende an (&bis=…)
        await wurzel.AbwartenAsync(() => Adresse().Split('&')[0].Should().Be($"/anmelden?grund={grund}"));
        wurzel.FindAll(HAUPTFENSTER).Should().BeEmpty();
        FluentActions.Invoking(() => _kontext.Services.GetRequiredService<IAktuellerBenutzer>().Aktuell)
            .Should().Throw<NichtAngemeldetException>();
    }

    [Fact]
    public async Task Umbenannt_ZeigtDieOffeneSeiteDenNeuenNamen()
    {
        int id = await AnmeldenAsync("Feld 1 – Anna");
        var wurzel = _kontext.Render<Routes>();
        wurzel.WaitForAssertion(() => wurzel.Find(BENUTZER).TextContent.Should().Be("Feld 1 – Anna"));

        await MitVerwaltungAsync(v => v.AktualisierenAsync(id, new("Feld 1 – Ben", _zeit.Jetzt.UtcDateTime.AddDays(1))));

        wurzel.WaitForAssertion(() => wurzel.Find(BENUTZER).TextContent.Should().Be("Feld 1 – Ben"));
        Adresse().Should().Be("/");
    }

    /// <summary>Ohne Frist gilt die Anmeldung weiter, egal wie lange die Seite offen ist.</summary>
    [Fact]
    public async Task OhneFrist_BleibtDieOffeneSeiteStehen()
    {
        int id = await AnmeldenAsync("Anna");
        await MitVerwaltungAsync(v => v.AktualisierenAsync(id, new("Anna")));
        var wurzel = _kontext.Render<Routes>();

        _zeit.Weiter(TimeSpan.FromDays(3650));
        // Die nächste Prüfung ist belegt, sobald der neue Name ankommt
        await MitVerwaltungAsync(v => v.AktualisierenAsync(id, new("Ben")));

        wurzel.WaitForAssertion(() => wurzel.Find(BENUTZER).TextContent.Should().Be("Ben"));
        Adresse().Should().Be("/");
    }

    /// <summary>#847 K9: Offene Seiten halten eine Verbindung mit den Rechten von vorhin. Der Benutzer bleibt angemeldet,
    /// aber die Sitzung beginnt neu.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AppAdministratorGeaendert_BeginntDieSitzungNeu(bool vorher)
    {
        int id = await AnmeldenAsync("Anna", vorher);
        var wurzel = _kontext.Render<Routes>();
        wurzel.WaitForAssertion(() => wurzel.Find(BENUTZER).TextContent.Should().Be("Anna"));
        _kontext.Services.GetRequiredService<IAktuellerBenutzer>().Aktuell.IstAdministrator.Should().Be(vorher);

        await MitVerwaltungAsync(v => v.AktualisierenAsync(id, new("Anna", null, !vorher)));

        await wurzel.AbwartenAsync(() => wurzel.FindAll(HAUPTFENSTER).Should().BeEmpty());
        await wurzel.AbwartenAsync(() => ((BunitNavigationManager)_kontext.Services.GetRequiredService<NavigationManager>())
            .History.First().Should().Match<NavigationHistory>(n => n.Uri == "/" && n.Options.ForceLoad));
        FluentActions.Invoking(() => _kontext.Services.GetRequiredService<IAktuellerBenutzer>().Aktuell)
            .Should().Throw<NichtAngemeldetException>();
    }

    // ── Hilfen ─────────────────────────────────────

    private string Adresse() => new Uri(_kontext.Services.GetRequiredService<NavigationManager>().Uri).PathAndQuery;

    private async Task<int> AnmeldenAsync(string name, bool appAdministrator = false)
    {
        int id = 0;
        await AlsAdministratorAsync(async dienste =>
        {
            var verwaltung = dienste.GetRequiredService<BenutzerkontoService>();
            id = await verwaltung.AnlegenAsync(new(name, _zeit.Jetzt.UtcDateTime.AddDays(1), appAdministrator));
            var code = (await verwaltung.CodeAbrufenAsync(id))!;
            var geraet = (await dienste.GetRequiredService<ZugangsAnmeldung>().MitSchluesselAsync(code.Schluessel, null)).Geraet!;
            _anmeldung.Benutzer = new Anmeldedaten(geraet.Geraet, id).AlsPrincipal();
        });
        return id;
    }

    private Task MitVerwaltungAsync(Func<BenutzerkontoService, Task> aktion) =>
        AlsAdministratorAsync(d => aktion(d.GetRequiredService<BenutzerkontoService>()));

    private async Task AlsAdministratorAsync(Func<IServiceProvider, Task> aktion)
    {
        await using var scope = _kontext.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<SitzungsBenutzer>().Setzen(Benutzer.Administrator);
        await aktion(scope.ServiceProvider);
    }

    private sealed class AnmeldungAttrappe : AuthenticationStateProvider
    {
        public ClaimsPrincipal Benutzer { get; set; } = new();
        public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(new AuthenticationState(Benutzer));
    }
}
