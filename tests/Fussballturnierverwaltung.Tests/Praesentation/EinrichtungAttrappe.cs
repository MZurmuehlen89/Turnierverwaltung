using Fussballturnierverwaltung.Application.Einstellungen;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Einrichtung ohne Datenbankserver (#52): <see cref="Ablauf"/> bestimmt, was „Einrichten“ tut.</summary>
internal sealed class EinrichtungAttrappe : IDatenbankEinrichtung
{
    public bool IstMoeglich { get; set; } = true;

    public Func<IProgress<EinrichtungsSchritt>, CancellationToken, Task> Ablauf { get; set; } =
        (_, _) => Task.CompletedTask;

    public int Aufrufe { get; private set; }

    public Task EinrichtenAsync(IProgress<EinrichtungsSchritt>? fortschritt = null, CancellationToken ct = default)
    {
        Aufrufe++;
        return Ablauf(fortschritt!, ct);
    }

    public Task StartenAsync(CancellationToken ct = default) => Task.CompletedTask;

    public Task BeendenAsync(CancellationToken ct = default) => Task.CompletedTask;
}
