namespace Fussballturnierverwaltung.Web.Sitzung;

/// <summary>Spike #789, Frage a): Brücke vom Seiten-Scope zur Sitzung (Circuit-Scope).
/// <para>Blazor Server legt je Circuit einen DI-Scope an; dort sind <c>Scoped</c>-Dienste je Browser-Sitzung.
/// Der <c>NavigationService</c> legt aber je Seite einen <b>eigenen</b> Scope an (MS-DI kennt keine verschachtelten
/// Scopes, jeder Scope hängt direkt am Root). Ohne Brücke bekäme die Seite eigene Instanzen von Dialog,
/// Turnierauswahl, Navigation und Theme. Deshalb trägt jeder Seiten-Scope einen Verweis auf den Provider der
/// Sitzung, und die Sitzungsdienste lösen sich im Seiten-Scope über ihn auf.</para></summary>
public sealed class SitzungsKontext
{
    /// <summary>Provider des Circuit-Scopes; <c>null</c> im Circuit-Scope selbst.</summary>
    public IServiceProvider? Sitzung { get; private set; }

    public string Id { get; private set; } = Guid.NewGuid().ToString("N")[..8];

    internal void AlsSeiteVon(IServiceProvider sitzung, string sitzungsId)
    {
        Sitzung = sitzung;
        Id = sitzungsId;
    }
}
