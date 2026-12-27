using System.Security.Claims;
using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Tests.Zugaenge;
using Fussballturnierverwaltung.Web.Anmeldung;
using Fussballturnierverwaltung.Web.Components;
using Fussballturnierverwaltung.Web.Sitzung;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#658 K7, K9, K13: Das Wurzel-Bauteil lässt nur Angemeldete herein und bemerkt laufend, was der Administrator
/// am Zugang ändert. Der echte Browser folgt in den Web-Tests.</summary>
public sealed class OffeneSitzungTests : IAsyncLifetime
{
    private const string HAUPTFENSTER = "[data-testid='Hauptfenster']";
    private const string BENUTZER = "[data-testid='Hauptfenster.Benutzer']";

    private readonly StellbareZeit _zeit = new();
    private readonly AnmeldungAttrappe _anmeldung = new();
    private BunitContext _kontext = null!;

    public async ValueTask InitializeAsync()
    {
        _kontext = KomponentenUmgebung.Erstellen(dienste =>
        {
            dienste.AddScoped<SitzungsBenutzer>();
            dienste.AddSingleton<TimeProvider>(_zeit);
            dienste.AddSingleton<AuthenticationStateProvider>(_anmeldung);
            dienste.AddSingleton(new SitzungsPruefabstand(TimeSpan.FromMilliseconds(30)));
        });
        await AlsAdministratorAsync(async dienste =>
        {
            var context = dienste.GetRequiredService<TurnierverwaltungDbContext>();
            context.Add(new TurnierInstanz { Id = 1, Name = "Sommerturnier", SaisonOderJahr = "2027" });
            await context.SaveChangesAsync();
        });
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
        { "gesperrt", "gesperrt" }, { "geloescht", "unbekannt" }, { "neuer Code", "unbekannt" }, { "abgelaufen", "abgelaufen" }
    };

    [Theory]
    [MemberData(nameof(Enden))]
    public async Task GiltDerZugangNichtMehr_VerschwindetDieOffeneSeite(string anlass, string grund)
    {
        int id = await HelferAnmeldenAsync("Feld 1 – Anna");
        var wurzel = _kontext.Render<Routes>();
        wurzel.WaitForAssertion(() => wurzel.Find(BENUTZER).TextContent.Should().Be("Feld 1 – Anna"));

        if (anlass == "abgelaufen") _zeit.Weiter(TimeSpan.FromDays(2));
        else
            await MitVerwaltungAsync(v => anlass switch
            {
                "gesperrt" => v.SperreSetzenAsync(id, true),
                "geloescht" => v.LoeschenAsync(id),
                _ => v.CodeErneuernAsync(id)
            });

        await wurzel.AbwartenAsync(() => Adresse().Should().Be($"/anmelden?grund={grund}"));
        wurzel.FindAll(HAUPTFENSTER).Should().BeEmpty();
        FluentActions.Invoking(() => _kontext.Services.GetRequiredService<IAktuellerBenutzer>().Aktuell)
            .Should().Throw<NichtAngemeldetException>();
    }

    [Fact]
    public async Task Umbenannt_ZeigtDieOffeneSeiteDenNeuenNamen()
    {
        int id = await HelferAnmeldenAsync("Feld 1 – Anna");
        var wurzel = _kontext.Render<Routes>();
        wurzel.WaitForAssertion(() => wurzel.Find(BENUTZER).TextContent.Should().Be("Feld 1 – Anna"));

        await MitVerwaltungAsync(v => v.AktualisierenAsync(id, new("Feld 1 – Ben", _zeit.Jetzt.UtcDateTime.AddDays(1))));

        wurzel.WaitForAssertion(() => wurzel.Find(BENUTZER).TextContent.Should().Be("Feld 1 – Ben"));
        Adresse().Should().Be("/");
    }

    // ── Hilfen ─────────────────────────────────────

    private string Adresse() => new Uri(_kontext.Services.GetRequiredService<NavigationManager>().Uri).PathAndQuery;

    private async Task<int> HelferAnmeldenAsync(string bezeichnung)
    {
        int id = 0;
        await AlsAdministratorAsync(async dienste =>
        {
            var verwaltung = dienste.GetRequiredService<TurnierZugangService>();
            id = await verwaltung.AnlegenAsync(1, new(bezeichnung, _zeit.Jetzt.UtcDateTime.AddDays(1)));
            var code = (await verwaltung.CodeAbrufenAsync(id))!;
            var geraet = (await dienste.GetRequiredService<ZugangsAnmeldung>().MitSchluesselAsync(code.Schluessel, null)).Geraet!;
            _anmeldung.Benutzer = new Anmeldedaten(BenutzerArt.Helfer, geraet.Geraet, id).AlsPrincipal();
        });
        return id;
    }

    private Task MitVerwaltungAsync(Func<TurnierZugangService, Task> aktion) =>
        AlsAdministratorAsync(d => aktion(d.GetRequiredService<TurnierZugangService>()));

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
