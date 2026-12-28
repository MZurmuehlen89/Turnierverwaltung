using System.Reflection;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Repository, das eine gewählte Abfrage anhält, bis der Test sie freigibt oder scheitern lässt (#856): So wird
/// geprüft, was ein ViewModel während des Ladens zeigt, ohne Wartezeiten.</summary>
public class AngehalteneAbfrage : DispatchProxy
{
    private object? _echt;
    private Haltepunkt? _halt;

    public static T Als<T>(T echt, Haltepunkt halt) where T : class
    {
        var proxy = Create<T, AngehalteneAbfrage>();
        var abfrage = (AngehalteneAbfrage)(object)proxy;
        abfrage._echt = echt;
        abfrage._halt = halt;
        return proxy;
    }

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        if (!_halt!.Trifft(targetMethod!.Name, out var warten)) return targetMethod.Invoke(_echt, args);

        return typeof(AngehalteneAbfrage)
            .GetMethod(nameof(NachFreigabeAsync), BindingFlags.Instance | BindingFlags.NonPublic)!
            .MakeGenericMethod(targetMethod.ReturnType.GetGenericArguments())
            .Invoke(this, [warten, targetMethod, args]);
    }

    private async Task<T> NachFreigabeAsync<T>(Task warten, MethodInfo methode, object?[]? args)
    {
        await warten;
        return await (Task<T>)methode.Invoke(_echt, args)!;
    }
}

/// <summary>Steuert eine <see cref="AngehalteneAbfrage"/>: Ohne <see cref="Anhalten"/> läuft alles durch.</summary>
public sealed class Haltepunkt
{
    private string? _methode;
    private TaskCompletionSource _freigabe = new();
    private TaskCompletionSource _erreicht = new();

    /// <summary>Erfüllt, sobald die angehaltene Abfrage gestellt wurde.</summary>
    public Task Erreicht => _erreicht.Task;

    public void Anhalten(string methode)
    {
        _freigabe = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _erreicht = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _methode = methode;
    }

    public void Freigeben()
    {
        _methode = null;
        _freigabe.SetResult();
    }

    public void Scheitern()
    {
        _methode = null;
        _freigabe.SetException(new InvalidOperationException(AusfallendeAbfrage.MELDUNG));
    }

    /// <summary>Ob diese Abfrage angehalten wird; dann liefert <paramref name="warten"/> die Freigabe.</summary>
    public bool Trifft(string methode, out Task warten)
    {
        warten = _freigabe.Task;
        if (methode != _methode) return false;
        _erreicht.TrySetResult();
        return true;
    }
}
