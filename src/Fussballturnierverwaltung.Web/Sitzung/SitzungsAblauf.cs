using Fussballturnierverwaltung.Application.Diagnose;
using Fussballturnierverwaltung.Praesentation.Helpers;
using Microsoft.AspNetCore.Components.Server.Circuits;

namespace Fussballturnierverwaltung.Web.Sitzung;

/// <summary>Ordnet jede eingehende Aktivität einer Browser-Sitzung (Ereignis, JS-Aufruf, Rendern) ihrer Sitzung zu
/// (#794): Vorgänge zählen nur in deren Ladeanzeige (<see cref="AblaufVorgang"/>, K8), und der
/// <see cref="OberflaechenTakt"/> reiht Aktionen aus fremden Threads bei ihr ein (K4). Beides fließt mit dem
/// ExecutionContext in alles, was die Aktivität startet. Liegt im Circuit-Scope.</summary>
public sealed class SitzungsAblauf : CircuitHandler
{
    private readonly TaskCompletionSource _beendet = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private SynchronizationContext? _oberflaeche;

    /// <summary>Kennung der Sitzung, nur für Ladeanzeige und Log.</summary>
    public string Id { get; } = Guid.NewGuid().ToString("N")[..8];

    /// <summary>Endet, wenn die Sitzung geschlossen wird (Tab zu, Verbindung endgültig weg), noch vor der Freigabe
    /// ihrer Dienste.</summary>
    public Task Beendet => _beendet.Task;

    /// <summary>Vom Wurzel-Bauteil beim ersten Rendern aufgerufen: Dort ist der aktuelle Kontext der der Sitzung.
    /// Der Handler selbst läuft außerhalb davon.</summary>
    public void OberflaecheGestartet() => _oberflaeche = SynchronizationContext.Current;

    public override Func<CircuitInboundActivityContext, Task> CreateInboundActivityHandler(
        Func<CircuitInboundActivityContext, Task> next) =>
        kontext =>
        {
            AblaufVorgang.SitzungFuerAblaufSetzen(Id);
            OberflaechenTakt.SitzungFuerAblaufSetzen(Einreihen);
            return next(kontext);
        };

    public override Task OnCircuitClosedAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        _beendet.TrySetResult();
        return Task.CompletedTask;
    }

    private void Einreihen(Action aktion) => _oberflaeche?.Post(_ => aktion(), null);
}
