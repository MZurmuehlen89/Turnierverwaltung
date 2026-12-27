namespace Fussballturnierverwaltung.Application.Zugaenge;

/// <summary>Die zentrale Prüfung der Dienste (#659): Jede öffentliche Methode, die etwas ändert, verlangt hier als Erstes ihre
/// <see cref="Berechtigung"/>. Schritte, die ein Dienst für einen anderen erledigt, sind stattdessen <c>internal</c>: Der
/// Turnierhelfer trägt ein Ergebnis ein, und Folgerunde, Finale und Turnierbaum ziehen ohne eigenes Recht nach.</summary>
public sealed class Rechtepruefung(IAktuellerBenutzer benutzer, ITurnierHerkunft herkunft)
{
    /// <inheritdoc cref="BenutzerRechte.Verlangen(IAktuellerBenutzer, Berechtigung)"/>
    public void Verlangen(Berechtigung berechtigung) => benutzer.Verlangen(berechtigung);

    /// <inheritdoc cref="BenutzerRechte.Verlangen(IAktuellerBenutzer, Berechtigung, int)"/>
    public void Verlangen(Berechtigung berechtigung, int turnierId) => benutzer.Verlangen(berechtigung, turnierId);

    /// <summary>Verlangt das Recht in den Turnieren, zu denen alle <paramref name="ids"/> gehören. Eine unbekannte Id gilt
    /// als fremd; beim App-Administrator meldet sie wie bisher der Dienst, gefragt wird dafür nichts.</summary>
    /// <exception cref="KeinZugriffException">Mindestens eine Id gehört zu einem Turnier ohne dieses Recht.</exception>
    public async Task VerlangenAsync(
        Berechtigung berechtigung, Turnierteil teil, IReadOnlyCollection<int> ids, CancellationToken ct = default)
    {
        if (benutzer.Aktuell.IstAdministrator) return;
        benutzer.Verlangen(berechtigung);

        var turniere = await herkunft.TurniereAsync(teil, ids, ct);
        if (!ids.All(id => turniere.TryGetValue(id, out int turnierId) && benutzer.Aktuell.Darf(berechtigung, turnierId)))
            throw KeinZugriffException.Fuer(berechtigung);
    }

    public Task VerlangenAsync(Berechtigung berechtigung, Turnierteil teil, int id, CancellationToken ct = default)
        => VerlangenAsync(berechtigung, teil, [id], ct);
}
