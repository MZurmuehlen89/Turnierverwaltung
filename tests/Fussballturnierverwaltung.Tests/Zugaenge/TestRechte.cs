using Fussballturnierverwaltung.Application.Zugaenge;

namespace Fussballturnierverwaltung.Tests.Zugaenge;

/// <summary>Für Tests, in denen es nicht um Rechte geht: Es arbeitet der Host, und der wird nie nach dem Turnier zu einer Id
/// gefragt.</summary>
internal static class TestRechte
{
    public static Rechtepruefung Host() => new(new HostBenutzer(), new KeineHerkunft());

    private sealed class KeineHerkunft : ITurnierHerkunft
    {
        public Task<IReadOnlyDictionary<int, int>> TurniereAsync(
            Turnierteil teil, IReadOnlyCollection<int> ids, CancellationToken ct = default) =>
            throw new InvalidOperationException("Beim App-Administrator kostet die Prüfung keine Abfrage.");
    }
}
