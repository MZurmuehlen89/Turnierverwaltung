using Fussballturnierverwaltung.Application.Stammdaten.Eingaben;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Fussballturnierverwaltung.Application.Stammdaten;

public class MannschaftService(
    IMannschaftRepository repository,
    MannschaftValidator validator,
    IAktuellerBenutzer benutzer,
    ILogger<MannschaftService> logger)
{
    public Task<IReadOnlyList<Mannschaft>> AlleAbrufenAsync(CancellationToken ct = default)
        => repository.AlleFindenAsync(ct);

    public Task<IReadOnlyList<Mannschaft>> AlleAbrufenMitLandAsync(CancellationToken ct = default)
        => repository.AlleFindenMitLandAsync(ct);

    public Task<IReadOnlyList<MannschaftAuswahl>> AlleAlsAuswahlAbrufenAsync(CancellationToken ct = default)
        => repository.AlleAlsAuswahlFindenAsync(ct);

    public Task<IReadOnlyList<Mannschaft>> SuchenAsync(string suchbegriff, CancellationToken ct = default)
        => repository.SuchenAsync(suchbegriff, ct);

    public Task<IReadOnlyList<Mannschaft>> AlleNachArtAbrufenAsync(Mannschaftsart art, CancellationToken ct = default)
        => repository.AlleNachArtFindenAsync(art, ct);

    /// <summary>Mit <paramref name="turnierInstanzId"/> lässt der Verbandsfilter auch die Gastverbände des Turniers zu
    /// (#373).</summary>
    public Task<IReadOnlyList<Mannschaft>> AlleNachTurnierfilterAsync(
        int? verbandId, int? landId, MannschaftsartFilter filter, int? turnierInstanzId = null, CancellationToken ct = default)
        => repository.AlleNachTurnierfilterAsync(verbandId, landId, filter, turnierInstanzId, ct);

    public async Task<Mannschaft?> FindenNachIdAsync(int id, CancellationToken ct = default)
        => await repository.FindenNachIdMitLandAsync(id, ct);

    public async Task<Mannschaft> ErstellenAsync(MannschaftErstellenEingabe eingabe, CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.StammdatenVerwalten);
        ValidationException.WerfenWennUngueltig(validator.Validieren(eingabe));

        var mannschaft = new Mannschaft
        {
            Name             = eingabe.Name.Trim(),
            Kurzname         = eingabe.Kurzname.Trim().ToUpperInvariant(),
            Mannschaftsart   = eingabe.Mannschaftsart,
            LandId           = eingabe.LandId,
            OffensivRating   = eingabe.OffensivRating,
            MittelfeldRating = eingabe.MittelfeldRating,
            DefensivRating   = eingabe.DefensivRating,
            Heimstaerke      = eingabe.Heimstaerke,
            Auswaertsstaerke = eingabe.Auswaertsstaerke,
            Wappen           = eingabe.Wappen,
            Grundausrichtung = eingabe.Grundausrichtung,
            Flexibilitaet    = eingabe.Flexibilitaet,
            Kondition        = eingabe.Kondition,
            Nervenstaerke    = eingabe.Nervenstaerke
        };

        await repository.HinzufuegenAsync(mannschaft, ct);
        logger.LogInformation("Mannschaft '{Name}' angelegt (ID {Id}).", mannschaft.Name, mannschaft.Id);
        return mannschaft;
    }

    public async Task AktualisierenAsync(int id, MannschaftAktualisierenEingabe eingabe, CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.StammdatenVerwalten);
        var mannschaft = await repository.FindenNachIdAsync(id, ct)
            ?? throw new FachlicheException($"Mannschaft mit ID {id} nicht gefunden.");

        ValidationException.WerfenWennUngueltig(validator.Validieren(eingabe));

        mannschaft.Name             = eingabe.Name.Trim();
        mannschaft.Kurzname         = eingabe.Kurzname.Trim().ToUpperInvariant();
        mannschaft.LandId           = eingabe.LandId;
        mannschaft.OffensivRating   = eingabe.OffensivRating;
        mannschaft.MittelfeldRating = eingabe.MittelfeldRating;
        mannschaft.DefensivRating   = eingabe.DefensivRating;
        mannschaft.Heimstaerke      = eingabe.Heimstaerke;
        mannschaft.Auswaertsstaerke = eingabe.Auswaertsstaerke;
        mannschaft.Wappen           = eingabe.Wappen;
        mannschaft.Grundausrichtung = eingabe.Grundausrichtung ?? mannschaft.Grundausrichtung;
        mannschaft.Flexibilitaet    = eingabe.Flexibilitaet ?? mannschaft.Flexibilitaet;
        mannschaft.Kondition        = eingabe.Kondition ?? mannschaft.Kondition;
        mannschaft.Nervenstaerke    = eingabe.Nervenstaerke ?? mannschaft.Nervenstaerke;

        await repository.AktualisierenAsync(mannschaft, ct);
        logger.LogInformation("Mannschaft '{Name}' (ID {Id}) aktualisiert.", mannschaft.Name, mannschaft.Id);
    }

    public async Task LoeschenAsync(int id, CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.StammdatenVerwalten);
        var mannschaft = await repository.FindenNachIdAsync(id, ct)
            ?? throw new FachlicheException($"Mannschaft mit ID {id} nicht gefunden.");

        await repository.LoeschenAsync(mannschaft, ct);
        logger.LogInformation("Mannschaft '{Name}' (ID {Id}) gelöscht.", mannschaft.Name, mannschaft.Id);
    }

}
