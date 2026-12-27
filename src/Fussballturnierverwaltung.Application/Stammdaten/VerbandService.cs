using Fussballturnierverwaltung.Application.Stammdaten.Eingaben;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Microsoft.Extensions.Logging;

namespace Fussballturnierverwaltung.Application.Stammdaten;

public class VerbandService(IVerbandRepository repository, VerbandValidator validator, IAktuellerBenutzer benutzer, ILogger<VerbandService> logger)
{
    public Task<IReadOnlyList<Verband>> AlleAbrufenAsync(CancellationToken ct = default)
        => repository.AlleFindenAsync(ct);

    public async Task<Verband> ErstellenAsync(VerbandErstellenEingabe eingabe, CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.StammdatenVerwalten);
        ValidationException.WerfenWennUngueltig(validator.Validieren(eingabe));
        var verband = new Verband
        {
            Name = eingabe.Name.Trim(),
            Kurzname = eingabe.Kurzname.Trim().ToUpperInvariant(),
            Logo = eingabe.Logo,
            RanglisteId = eingabe.RanglisteId,
            VereinsRanglisteId = eingabe.VereinsRanglisteId
        };
        await repository.HinzufuegenAsync(verband, ct);
        logger.LogInformation("Verband '{Name}' angelegt (ID {Id}).", verband.Name, verband.Id);
        return verband;
    }

    public async Task AktualisierenAsync(int id, VerbandAktualisierenEingabe eingabe, CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.StammdatenVerwalten);
        var verband = await repository.FindenNachIdAsync(id, ct)
            ?? throw new InvalidOperationException($"Verband mit ID {id} nicht gefunden.");
        ValidationException.WerfenWennUngueltig(validator.Validieren(eingabe));
        verband.Name = eingabe.Name.Trim();
        verband.Kurzname = eingabe.Kurzname.Trim().ToUpperInvariant();
        verband.Logo = eingabe.Logo;
        verband.RanglisteId = eingabe.RanglisteId;
        verband.VereinsRanglisteId = eingabe.VereinsRanglisteId;
        await repository.AktualisierenAsync(verband, ct);
    }

    /// <summary>Grund, warum der Verband nicht gelöscht werden kann (#559); null = löschbar.</summary>
    public async Task<string?> LoeschSperreAsync(int id, CancellationToken ct = default)
        => await SperreAsync(await VerbandFindenAsync(id, ct), ct);

    public async Task LoeschenAsync(int id, CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.StammdatenVerwalten);
        var verband = await VerbandFindenAsync(id, ct);
        var sperre = await SperreAsync(verband, ct);
        if (sperre is not null) throw new InvalidOperationException(sperre);
        await repository.LoeschenAsync(verband, ct);
    }

    private async Task<string?> SperreAsync(Verband verband, CancellationToken ct) =>
        LoeschSperre.FuerVerband(verband.Name, await repository.BezuegeZaehlenAsync(verband.Id, ct));

    private async Task<Verband> VerbandFindenAsync(int id, CancellationToken ct) =>
        await repository.FindenNachIdAsync(id, ct)
            ?? throw new InvalidOperationException($"Verband mit ID {id} nicht gefunden.");
}
