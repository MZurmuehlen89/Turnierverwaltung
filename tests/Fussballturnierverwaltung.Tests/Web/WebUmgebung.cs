using Fussballturnierverwaltung.Application.Einstellungen;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Infrastructure.Erweiterungen;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Zugaenge;
using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Tests.Persistenz;
using Fussballturnierverwaltung.Tests.Zufall;
using Fussballturnierverwaltung.Web;
using Fussballturnierverwaltung.Web.Sitzung;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>Der Objektgraph der Web-Oberfläche (#794) mit denselben Registrierungen wie <c>Program</c>, aber auf EF
/// InMemory. <see cref="SitzungOeffnen"/> legt einen Scope an wie Blazor Server je Circuit.</summary>
internal sealed class WebUmgebung : IAsyncDisposable
{
    private readonly ServiceProvider _provider;

    /// <param name="anpassen">Ergänzt Testseiten oder ersetzt Registrierungen (z. B. für die Gegenprobe).</param>
    public WebUmgebung(Action<IServiceCollection>? anpassen = null)
    {
        var dienste = new ServiceCollection();
        Registrieren(dienste);
        // In Blazor Server je Circuit vorhanden
        dienste.AddScoped<JsAttrappe>();
        dienste.AddScoped<IJSRuntime>(sp => sp.GetRequiredService<JsAttrappe>());
        dienste.AddScoped<NavigationManager, NavigationAttrappe>();
        anpassen?.Invoke(dienste);
        _provider = dienste.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    /// <summary>Mit der Datenbankregistrierung der App statt EF InMemory.</summary>
    public static WebUmgebung AufPostgres(PostgresDatenbank datenbank, ILoggerProvider? protokoll = null) => new(dienste =>
    {
        dienste.RemoveAll<DbContextOptions<TurnierverwaltungDbContext>>();
        dienste.RemoveAll<IDbContextOptionsConfiguration<TurnierverwaltungDbContext>>();
        dienste.AddInfrastruktur(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Standard"] = datenbank.Verbindung }).Build());
        dienste.AddSingleton<IGeheimnisSchutz>(new GeheimnisSchutz(new EphemeralDataProtectionProvider()));
        if (protokoll is not null) dienste.AddSingleton(protokoll);
    });

    /// <summary>Die Registrierungen von <c>Program</c> ohne Npgsql und ohne JS; auch für die Komponententests
    /// (<see cref="KomponentenUmgebung"/>).</summary>
    public static void Registrieren(IServiceCollection dienste)
    {
        var datenbank = Guid.NewGuid().ToString();
        dienste.AddLogging();
        dienste.AddDbContext<TurnierverwaltungDbContext>(optionen => optionen.UseInMemoryDatabase(datenbank));
        dienste.AddRepositories();
        // Statt des Schlüsselrings im Datenordner (#658)
        dienste.AddSingleton<IGeheimnisSchutz>(new GeheimnisSchutz(new EphemeralDataProtectionProvider()));
        // Aus AddInfrastruktur (ohne Npgsql); die Tests lesen damit nur, schreiben nichts
        dienste.AddSingleton<EinstellungenService>();
        dienste.AddWebOberflaeche(TestZufall.Folge());
    }

    /// <summary>Eine Browser-Sitzung: der Circuit-Scope, angemeldet als Administrator (oder als <paramref name="benutzer"/>).</summary>
    public AsyncServiceScope SitzungOeffnen(Benutzer? benutzer = null)
    {
        var sitzung = SitzungOhneAnmeldung();
        sitzung.ServiceProvider.GetRequiredService<SitzungsBenutzer>().Setzen(benutzer ?? Benutzer.Administrator);
        return sitzung;
    }

    public AsyncServiceScope SitzungOhneAnmeldung() => _provider.CreateAsyncScope();

    public ValueTask DisposeAsync() => _provider.DisposeAsync();
}

/// <summary>Eine Seite, die ihren eigenen Scope offenlegt und mitzählt, wie oft sie geladen wurde.</summary>
internal sealed class SondenSeite(IServiceProvider seite, Freigabesonde sonde) : Fussballturnierverwaltung.Praesentation.ViewModels.ViewModelBase
{
    public IServiceProvider Seite { get; } = seite;
    public Freigabesonde Sonde { get; } = sonde;
    public int Aktivierungen { get; private set; }

    /// <summary>Gesetzt: das Laden wartet darauf, wie eine langsame Abfrage.</summary>
    public TaskCompletionSource? Laden { get; set; }

    /// <summary>Was die Seite nach dem Öffnen noch tut (#850).</summary>
    public Task Arbeit { get; set; } = Task.CompletedTask;

    public override Task LaufendeArbeitAbwartenAsync() => Arbeit;

    public override async Task AktivierenAsync()
    {
        Aktivierungen++;
        if (Laden is { } laden) await laden.Task;
    }
}

/// <summary>Ein Dienst im Seiten-Scope, der seine Freigabe meldet.</summary>
internal sealed class Freigabesonde : IDisposable
{
    public bool Freigegeben { get; private set; }
    public void Dispose() => Freigegeben = true;
}

internal static class WebUmgebungErweiterungen
{
    public static IServiceCollection AddSondenSeite(this IServiceCollection dienste) =>
        dienste.AddTransient<SondenSeite>().AddScoped<Freigabesonde>();

    /// <summary>Öffnet die <see cref="SondenSeite"/> in der Sitzung und liefert sie.</summary>
    public static async Task<SondenSeite> SondenSeiteOeffnenAsync(this AsyncServiceScope sitzung)
    {
        var navigation = sitzung.ServiceProvider.GetRequiredService<INavigationService>();
        await navigation.NavigiereZuAsync<SondenSeite>();
        return (SondenSeite)navigation.AktuellesViewModel!;
    }
}

internal sealed class NavigationAttrappe : NavigationManager
{
    public NavigationAttrappe() => Initialize("http://localhost/", "http://localhost/");
}

/// <summary>Zeichnet JS-Aufrufe auf, statt sie auszuführen.</summary>
internal sealed class JsAttrappe : IJSRuntime
{
    public List<(string Funktion, object?[]? Argumente)> Aufrufe { get; } = [];

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
    {
        Aufrufe.Add((identifier, args));
        return ValueTask.FromResult(default(TValue)!);
    }

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        => InvokeAsync<TValue>(identifier, args);
}
