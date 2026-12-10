namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Sammelt, was auf den Kontext gepostet wird, und führt es erst auf Abruf aus — so lässt sich prüfen, dass etwas
/// <i>später</i> läuft (#335, #447). Setzt den bisherigen Kontext beim Verwerfen zurück; die statische Hinterlegung des
/// <c>OberflaechenTakt</c> bleibt unberührt, weil Testklassen parallel laufen.</summary>
internal sealed class SammelKontext : SynchronizationContext, IDisposable
{
    private readonly SynchronizationContext? _vorher = Current;
    private readonly Queue<Action> _aktionen = new();

    public SammelKontext() => SetSynchronizationContext(this);

    public int Wartend => _aktionen.Count;

    public override void Post(SendOrPostCallback d, object? state) => _aktionen.Enqueue(() => d(state));

    /// <summary>Führt alles Gesammelte aus, auch das, was dabei neu hinzukommt.</summary>
    public void AllesAusfuehren()
    {
        while (_aktionen.Count > 0) _aktionen.Dequeue()();
    }

    public void Dispose() => SetSynchronizationContext(_vorher);
}
