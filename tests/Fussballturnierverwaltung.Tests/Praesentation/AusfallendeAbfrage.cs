using System.Reflection;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Repository, dessen sämtliche Abfragen scheitern (#513): prüft, was ein ViewModel nach einem Fehler beim
/// Laden anzeigt. Eingehängt über den Parameter von <see cref="ViewModelUmgebung"/>.</summary>
public class AusfallendeAbfrage : DispatchProxy
{
    public const string MELDUNG = "Abfrage gescheitert";

    public static T Als<T>() where T : class => Create<T, AusfallendeAbfrage>();

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
        throw new InvalidOperationException(MELDUNG);
}
