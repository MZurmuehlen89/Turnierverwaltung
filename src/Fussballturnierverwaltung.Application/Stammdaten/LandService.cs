using Fussballturnierverwaltung.Application.Stammdaten.Eingaben;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Microsoft.Extensions.Logging;

namespace Fussballturnierverwaltung.Application.Stammdaten;

public class LandService(ILandRepository repository, LandValidator validator, IAktuellerBenutzer benutzer, ILogger<LandService> logger)
{
    public Task<IReadOnlyList<Land>> AlleAbrufenAsync(CancellationToken ct = default)
        => repository.AlleFindenAsync(ct);

    public Task<IReadOnlyList<Land>> AlleAbrufenMitVerbandAsync(CancellationToken ct = default)
        => repository.AlleFindenMitVerbandAsync(ct);

    public async Task<Land?> FindenNachIdAsync(int id, CancellationToken ct = default)
        => await repository.FindenNachIdAsync(id, ct);

    public async Task<Land> ErstellenAsync(LandErstellenEingabe eingabe, CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.StammdatenVerwalten);
        ValidationException.WerfenWennUngueltig(validator.Validieren(eingabe));
        var land = new Land
        {
            Name = eingabe.Name.Trim(),
            Kurzname = eingabe.Kurzname.Trim(),
            FifaCode = eingabe.FifaCode.Trim().ToUpperInvariant(),
            Kontinent = eingabe.Kontinent,
            VerbandId = eingabe.VerbandId,
            Flagge = eingabe.Flagge,
            RanglisteId = eingabe.RanglisteId
        };
        await repository.HinzufuegenAsync(land, ct);
        logger.LogInformation("Land '{Name}' angelegt (ID {Id}).", land.Name, land.Id);
        return land;
    }

    public async Task AktualisierenAsync(int id, LandAktualisierenEingabe eingabe, CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.StammdatenVerwalten);
        var land = await repository.FindenNachIdAsync(id, ct)
            ?? throw new InvalidOperationException($"Land mit ID {id} nicht gefunden.");
        ValidationException.WerfenWennUngueltig(validator.Validieren(eingabe));
        land.Name = eingabe.Name.Trim();
        land.Kurzname = eingabe.Kurzname.Trim();
        land.FifaCode = eingabe.FifaCode.Trim().ToUpperInvariant();
        land.Kontinent = eingabe.Kontinent;
        land.VerbandId = eingabe.VerbandId;
        land.Flagge = eingabe.Flagge;
        land.RanglisteId = eingabe.RanglisteId;
        await repository.AktualisierenAsync(land, ct);
    }

    /// <summary>Grund, warum das Land nicht gelöscht werden kann (#559); null = löschbar.</summary>
    public async Task<string?> LoeschSperreAsync(int id, CancellationToken ct = default)
        => await SperreAsync(await LandFindenAsync(id, ct), ct);

    public async Task LoeschenAsync(int id, CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.StammdatenVerwalten);
        var land = await LandFindenAsync(id, ct);
        var sperre = await SperreAsync(land, ct);
        if (sperre is not null) throw new InvalidOperationException(sperre);
        await repository.LoeschenAsync(land, ct);
    }

    private async Task<string?> SperreAsync(Land land, CancellationToken ct) =>
        LoeschSperre.FuerLand(land.Name, await repository.BezuegeZaehlenAsync(land.Id, ct));

    private async Task<Land> LandFindenAsync(int id, CancellationToken ct) =>
        await repository.FindenNachIdAsync(id, ct)
            ?? throw new InvalidOperationException($"Land mit ID {id} nicht gefunden.");
}
