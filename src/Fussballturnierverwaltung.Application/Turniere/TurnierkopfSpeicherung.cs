using Fussballturnierverwaltung.Application.Abstraktionen;
using Fussballturnierverwaltung.Application.Turniere.Eingaben;
using Fussballturnierverwaltung.Application.Zugaenge;

namespace Fussballturnierverwaltung.Application.Turniere;

/// <summary>Speichert Turnierkopf und Quoten zusammen (#656): Unter einer gemeinsamen Turniersperre kommt kein anderes Gerät
/// dazwischen, dessen Änderung nach dem Kopf die Quoten scheitern ließe.</summary>
public class TurnierkopfSpeicherung(
    TurnierInstanzService turniere, VerbandsQuoteService verbandsQuoten, LandesQuoteService landesQuoten,
    IAblaufsperre ablaufsperre, IAktuellerBenutzer benutzer)
{
    public async Task SpeichernAsync(
        int turnierId, TurnierInstanzVollAktualisierenEingabe kopf, TurnierQuotenEingaben quoten, CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.TurniereBearbeiten, turnierId);
        await using var sperre = await ablaufsperre.HaltenAsync(turnierId, ct);
        await turniere.VollAktualisierenAsync(turnierId, kopf, ct);
        await verbandsQuoten.QuotenErsetzenAsync(turnierId, quoten.VerbandsQuoten, quoten.EingangsKapazitaet, ct);
        await landesQuoten.QuotenErsetzenAsync(turnierId, quoten.LandesQuoten, quoten.EingangsKapazitaet, ct);
    }
}
