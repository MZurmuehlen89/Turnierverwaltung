namespace Fussballturnierverwaltung.Web.Sitzung;

/// <summary>Brücke vom Seiten-Scope zur Sitzung (#794).
/// <para>Blazor Server legt je Circuit (Browser-Sitzung) einen DI-Scope an. Der <c>NavigationService</c> legt aber je
/// Seite einen <b>eigenen</b> Scope an, und MS-DI kennt keine verschachtelten Scopes: Jeder Scope hängt direkt am Root.
/// Ohne Brücke bekäme die Seite eigene Instanzen von Dialog, Turnierauswahl, Navigation und Theme. Deshalb trägt jeder
/// Seiten-Scope einen Verweis auf den Provider seiner Sitzung (<see cref="SitzungsScopeFabrik"/>), und die
/// Sitzungsdienste lösen sich im Seiten-Scope über ihn auf (<see cref="SitzungsDienste"/>).</para></summary>
public sealed class SitzungsKontext
{
    /// <summary>Provider des Circuit-Scopes; <c>null</c> im Circuit-Scope selbst.</summary>
    public IServiceProvider? Sitzung { get; private set; }

    internal void AlsSeiteVon(IServiceProvider sitzung) => Sitzung = sitzung;
}
