using Fussballturnierverwaltung.Domain.Entitaeten;
using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;

namespace Fussballturnierverwaltung.Application.Zugaenge;

/// <summary>Die Namen zu den Nummern an den Datensätzen (#660). Gespeichert ist nur die Nummer: Umbenennen und
/// Anonymisieren wirken damit auch auf ältere Angaben. Lesen darf das jeder Angemeldete.</summary>
public sealed class ProtokollService(IBenutzerkontoRepository konten)
{
    public async Task<IReadOnlyDictionary<int, string>> NamenAbrufenAsync(CancellationToken ct = default)
    {
        var namen = (await konten.AlleAsync(ct)).ToDictionary(
            k => k.Id, k => k.Anonymisiert ? Anmeldeeintrag.AnonymerName(k.Id) : k.Name);
        namen[ProtokollierteEntitaet.ADMINISTRATOR_NUMMER] = Benutzer.Administrator.Anzeigename;
        return namen;
    }
}
