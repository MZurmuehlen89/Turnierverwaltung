using Fussballturnierverwaltung.Application.Zugaenge;

namespace Fussballturnierverwaltung.Web.Sitzung;

/// <summary>Der angemeldete Benutzer einer Browser-Sitzung (#658). Das Wurzel-Bauteil setzt ihn vor allen Seiten.
/// Solange niemand gesetzt ist, wirft <see cref="Aktuell"/>: Ein vergessener Weg endet ohne Zugriff, nicht mit vollem.
/// Außerhalb einer Sitzung arbeitet der Server ausdrücklich als er selbst (<see cref="ServerScope"/>).</summary>
public sealed class SitzungsBenutzer : IAktuellerBenutzer
{
    private Benutzer? _benutzer;

    public Benutzer Aktuell => _benutzer ?? throw new NichtAngemeldetException();

    /// <summary>Der Administrator hat den Benutzer umbenannt (#658 K13).</summary>
    public event Action? Geaendert;

    public void Setzen(Benutzer benutzer)
    {
        if (_benutzer == benutzer) return;
        _benutzer = benutzer;
        Geaendert?.Invoke();
    }

    /// <summary>Nach einem deaktivierten oder abgelaufenen Zugang: Ab jetzt hat die Sitzung keinen Zugriff mehr.</summary>
    public void Abmelden() => _benutzer = null;
}

public static class ServerScope
{
    /// <summary>Ein Scope für die Arbeit des Servers selbst: Migration, Anmeldung, Prüfung der Zugänge.</summary>
    public static AsyncServiceScope ServerScopeAnlegen(this IServiceProvider dienste)
    {
        var scope = dienste.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<SitzungsBenutzer>().Setzen(Benutzer.Server);
        return scope;
    }
}
