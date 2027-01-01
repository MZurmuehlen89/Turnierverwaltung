using Fussballturnierverwaltung.Application;
using Fussballturnierverwaltung.Application.Webzugang;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Infrastructure.Erweiterungen;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Zugaenge;
using Fussballturnierverwaltung.Praesentation;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.Helpers;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Tests.Persistenz;
using Fussballturnierverwaltung.Tests.Webzugang;
using Fussballturnierverwaltung.Tests.Zufall;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Objektgraph der App für ViewModel-Tests (#782): echte Fachdienste und Repositories (dieselben
/// Registrierungen wie die App) auf EF InMemory, der Dialogdienst ist eine <see cref="DialogAttrappe"/>. Was nur
/// PostgreSQL zeigt (Speichern und Neuladen, Kaskaden, Sortierung), prüft weiter der GUI-Roundtrip.
/// <para>Ein Scope je Umgebung, wie die Seite in der App: Alle ViewModels eines Tests teilen den DbContext.
/// <see cref="Vorbereiten"/> legt Daten in einem eigenen Scope an, damit das ViewModel sie laden muss statt sie
/// schon nachverfolgt vorzufinden.</para></summary>
internal sealed class ViewModelUmgebung : IDisposable
{
    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;
    private readonly WebZugangUmgebung _web = new();

    /// <param name="anpassen">Ersetzt einzelne Registrierungen, z. B. durch eine <see cref="AusfallendeAbfrage"/>.</param>
    /// <param name="postgres">Statt InMemory, für alles, was die Datenbank selbst feststellt (#656). Mehrere Umgebungen auf
    /// derselben Datenbank sind mehrere Geräte.</param>
    public ViewModelUmgebung(Action<IServiceCollection>? anpassen = null, PostgresDatenbank? postgres = null)
    {
        var datenbank = Guid.NewGuid().ToString();
        var dienste = new ServiceCollection();
        dienste.AddLogging();
        dienste.AddDbContext<TurnierverwaltungDbContext>(optionen =>
        {
            if (postgres is null) optionen.UseInMemoryDatabase(datenbank);
            else optionen.UseNpgsql(postgres.Verbindung);
        });
        dienste.AddRepositories();
        // Statt des Schlüsselrings im Datenordner (#658)
        dienste.AddSingleton<IGeheimnisSchutz>(new GeheimnisSchutz(new EphemeralDataProtectionProvider()));
        dienste.AddFachdienste();
        dienste.AddPraesentation();
        // Die Dienste, die in der App DienstRegistrierung (WinUi) beisteuert.
        dienste.AddSingleton<AusgewaehlteTurnierInstanzService>();
        dienste.AddSingleton<TurnierGruppenzustand>();
        dienste.AddSingleton<IAktuellerBenutzer, HostBenutzer>();
        dienste.AddSingleton(TestZufall.Folge());
        dienste.AddSingleton<IDialogService>(Dialog);
        dienste.AddSingleton<Application.Einstellungen.IDatenbankEinrichtung, EinrichtungAttrappe>();
        dienste.AddSingleton<IWebServer>(_web.Server);
        dienste.AddSingleton(_web.Zugang);
        dienste.AddSingleton<IServerAdresse>(Server);
        dienste.AddSingleton<INetzwerk>(Netzwerk);
        dienste.AddSingleton<IFirewall>(Firewall);
        dienste.AddSingleton<IZertifikatAblage>(Zertifikate);
        dienste.AddSingleton(_ => new Freigabesperre(NetzGesperrt));
        dienste.AddSingleton<Freigabevoraussetzungen>();
        dienste.AddSingleton<Netzfreigabe>();
        anpassen?.Invoke(dienste);
        _provider = dienste.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        _scope = _provider.CreateScope();
    }

    public DialogAttrappe Dialog { get; } = new();

    public ServerAdresseAttrappe Server { get; } = new();

    public WebServerAttrappe WebServer => _web.Server;
    public NetzwerkAttrappe Netzwerk { get; } = new();
    public FirewallAttrappe Firewall { get; } = new();
    public AblageAttrappe Zertifikate { get; } = new();

    /// <summary>Vor dem ersten <c>Erzeugen</c> setzen: Die Sperre der Netzfreigabe (#843).</summary>
    public bool NetzGesperrt { get; set; }

    /// <summary>Der DbContext der Umgebung — derselbe, den die ViewModels bekommen.</summary>
    public TurnierverwaltungDbContext Kontext => Erzeugen<TurnierverwaltungDbContext>();

    /// <summary>Liefert ein ViewModel (oder einen anderen registrierten Dienst) aus dem Scope der Umgebung.</summary>
    public T Erzeugen<T>() where T : notnull => _scope.ServiceProvider.GetRequiredService<T>();

    public object Erzeugen(Type typ) => _scope.ServiceProvider.GetRequiredService(typ);

    /// <summary>Legt Daten in einem eigenen Scope an und speichert sie; das ViewModel sieht sie danach wie nach einem
    /// Neustart der Seite.</summary>
    public void Vorbereiten(Action<TurnierverwaltungDbContext> anlegen)
    {
        using var scope = _provider.CreateScope();
        var kontext = scope.ServiceProvider.GetRequiredService<TurnierverwaltungDbContext>();
        anlegen(kontext);
        kontext.SaveChanges();
    }

    public void Dispose()
    {
        _scope.Dispose();
        _provider.Dispose();
        _web.Dispose();
    }
}
