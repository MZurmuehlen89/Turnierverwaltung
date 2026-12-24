using System.Reflection;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Repository, dessen sämtliche Abfragen scheitern (#513): prüft, was ein ViewModel nach einem Fehler beim
/// Laden anzeigt. Eingehängt über den Parameter von <see cref="ViewModelUmgebung"/>.</summary>
public class AusfallendeAbfrage : DispatchProxy
{
    public const string MELDUNG = "Abfrage gescheitert";

    private object? _echt;
    private Func<bool>? _scheitert;

    public static T Als<T>() where T : class => Create<T, AusfallendeAbfrage>();

    /// <summary>Reicht an <paramref name="echt"/> durch, bis <paramref name="scheitert"/> wahr liefert – für Fehler erst
    /// beim zweiten Laden (#822).</summary>
    public static T Umschaltbar<T>(T echt, Func<bool> scheitert) where T : class
    {
        var proxy = Create<T, AusfallendeAbfrage>();
        var abfrage = (AusfallendeAbfrage)(object)proxy;
        abfrage._echt = echt;
        abfrage._scheitert = scheitert;
        return proxy;
    }

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
        _echt is not null && !_scheitert!()
            ? targetMethod!.Invoke(_echt, args)
            : throw new InvalidOperationException(MELDUNG);
}
