using Fussballturnierverwaltung.Application.Diagnose;
using Microsoft.AspNetCore.Components.Server.Circuits;

namespace Fussballturnierverwaltung.Web.Sitzung;

/// <summary>Spike #789, Frage a): Lebenszyklus der Sitzung. Setzt für jede eingehende Aktivität (Ereignis, JS-Interop,
/// Rendern) die Sitzung im <see cref="AblaufVorgang"/>, damit die Ladeanzeige nur eigene Vorgänge zeigt. Liegt im
/// Circuit-Scope, kennt also den <see cref="SitzungsKontext"/> der Sitzung.</summary>
public sealed class SitzungsAktivitaet(SitzungsKontext kontext, WebDialogService dialoge, ILogger<SitzungsAktivitaet> logger)
    : CircuitHandler
{
    public override Func<CircuitInboundActivityContext, Task> CreateInboundActivityHandler(
        Func<CircuitInboundActivityContext, Task> next) =>
        context =>
        {
            AblaufVorgang.SitzungSetzen(kontext.Id);
            return next(context);
        };

    public override Task OnCircuitOpenedAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        SpikeZaehler.SitzungOffen();
        logger.LogInformation("Sitzung {Sitzung} geöffnet (Circuit {Circuit})", kontext.Id, circuit.Id);
        return Task.CompletedTask;
    }

    public override Task OnConnectionDownAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        logger.LogInformation("Sitzung {Sitzung}: Verbindung unterbrochen", kontext.Id);
        return Task.CompletedTask;
    }

    public override Task OnConnectionUpAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        logger.LogInformation("Sitzung {Sitzung}: Verbindung (wieder) da", kontext.Id);
        return Task.CompletedTask;
    }

    public override Task OnCircuitClosedAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        SpikeZaehler.SitzungZu();
        dialoge.Abbrechen();
        logger.LogInformation("Sitzung {Sitzung} geschlossen", kontext.Id);
        return Task.CompletedTask;
    }
}
