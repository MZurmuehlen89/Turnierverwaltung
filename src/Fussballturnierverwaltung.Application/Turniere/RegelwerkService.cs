using Fussballturnierverwaltung.Application.Abstraktionen;
using Fussballturnierverwaltung.Application.Turniere.Eingaben;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Fussballturnierverwaltung.Application.Turniere;

#pragma warning disable S107 // Rechte (#659) und Logger sind Querschnitt, fachlich bleiben vier Abhängigkeiten
public class RegelwerkService(
    IRegelwerkRepository repository,
    IRankingRegelSetRepository rankingRegelSetRepository,
    RegelwerkValidator validator,
    KoRegelwerkPruefung koRegelwerkPruefung, // #624
    IAktuellerBenutzer benutzer,
    ILogger<RegelwerkService> logger)
#pragma warning restore S107
{
    public Task<IReadOnlyList<Regelwerk>> AlleAbrufenAsync(CancellationToken ct = default)
        => repository.AlleFindenMitRegelnAsync(ct);

    public Task<Regelwerk?> FindenNachIdAsync(int id, CancellationToken ct = default)
        => repository.FindenNachIdMitAllenRegelnAsync(id, ct);

    public Task<IReadOnlyList<RankingRegelSet>> AlleRankingRegelSetsAbrufenAsync(CancellationToken ct = default)
        => rankingRegelSetRepository.AlleFindenMitEintraegenAsync(ct);

    public async Task<Regelwerk> ErstellenAsync(RegelwerkErstellenEingabe eingabe, CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.StammdatenVerwalten);
        ValidationException.WerfenWennUngueltig(validator.Validieren(eingabe));
        await EntscheidungsspielePruefenAsync(eingabe.RankingRegelSetId, eingabe.EntscheidungsVerfahrenReihenfolge.Count, ct);

        var regelwerk = new Regelwerk
        {
            Name          = eingabe.Name.Trim(),
            Beschreibung  = eingabe.Beschreibung.Trim(),
            GueltigVon    = eingabe.GueltigVon,
            GueltigBis    = eingabe.GueltigBis,
            RankingRegelSetId = eingabe.RankingRegelSetId
        };

        regelwerk.PunkteRegeln.Add(new PunkteRegel
        {
            PunkteFuerSieg          = eingabe.PunkteFuerSieg,
            PunkteFuerUnentschieden = eingabe.PunkteFuerUnentschieden,
            PunkteFuerNiederlage    = eingabe.PunkteFuerNiederlage
        });

        for (int i = 0; i < eingabe.EntscheidungsVerfahrenReihenfolge.Count; i++)
        {
            regelwerk.Entscheidungsverfahren.Add(new EntscheidungsVerfahren
            {
                Reihenfolge  = i + 1,
                VerfahrenArt = eingabe.EntscheidungsVerfahrenReihenfolge[i]
            });
        }

        await repository.HinzufuegenAsync(regelwerk, ct);
        logger.LogInformation("Regelwerk '{Name}' angelegt (ID {Id}).", regelwerk.Name, regelwerk.Id);
        return regelwerk;
    }

    public async Task AktualisierenAsync(int id, RegelwerkAktualisierenEingabe eingabe, CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.StammdatenVerwalten);
        var regelwerk = await repository.FindenNachIdMitAllenRegelnAsync(id, ct)
            ?? throw new FachlicheException($"Regelwerk mit ID {id} nicht gefunden.");

        ValidationException.WerfenWennUngueltig(validator.Validieren(eingabe));
        await koRegelwerkPruefung.RegelwerkAenderungPruefenAsync(id, eingabe.EntscheidungsVerfahrenReihenfolge.Count, ct);
        await EntscheidungsspielePruefenAsync(eingabe.RankingRegelSetId, eingabe.EntscheidungsVerfahrenReihenfolge.Count, ct);

        regelwerk.Name            = eingabe.Name.Trim();
        regelwerk.Beschreibung    = eingabe.Beschreibung.Trim();
        regelwerk.GueltigVon      = eingabe.GueltigVon;
        regelwerk.GueltigBis      = eingabe.GueltigBis;
        regelwerk.RankingRegelSetId = eingabe.RankingRegelSetId;

        PunkteSetzen(regelwerk, eingabe);
        VerfahrenSetzen(regelwerk, eingabe.EntscheidungsVerfahrenReihenfolge);

        await repository.SpeichernAenderungenAsync(ct);
        logger.LogInformation("Regelwerk '{Name}' (ID {Id}) aktualisiert.", regelwerk.Name, regelwerk.Id);
    }

    private async Task EntscheidungsspielePruefenAsync(int? rankingRegelSetId, int verfahrenAnzahl, CancellationToken ct)
    {
        if (rankingRegelSetId is not { } regelsetId || verfahrenAnzahl > 0) return;

        var regelset = await rankingRegelSetRepository.FindenNachIdMitEintraegenAsync(regelsetId, ct);
        if (KoRegelwerk.EntscheidungsspielFehler(regelset, verfahrenAnzahl) is { } fehler)
            throw new ValidationException(ValidationErgebnis.MitFehlern([fehler]));
    }

    // Unveränderte Teile bleiben stehen: Neu angelegt gälte jedes Speichern als Änderung des Regelwerks (#660).
    private static void PunkteSetzen(Regelwerk regelwerk, RegelwerkAktualisierenEingabe eingabe)
    {
        var punkte = regelwerk.PunkteRegeln.FirstOrDefault() ?? new PunkteRegel();
        if (!regelwerk.PunkteRegeln.Contains(punkte)) regelwerk.PunkteRegeln.Add(punkte);
        punkte.PunkteFuerSieg          = eingabe.PunkteFuerSieg;
        punkte.PunkteFuerUnentschieden = eingabe.PunkteFuerUnentschieden;
        punkte.PunkteFuerNiederlage    = eingabe.PunkteFuerNiederlage;
    }

    private static void VerfahrenSetzen(Regelwerk regelwerk, IReadOnlyList<VerfahrenArt> reihenfolge)
    {
        var bisher = regelwerk.Entscheidungsverfahren.OrderBy(v => v.Reihenfolge).Select(v => v.VerfahrenArt);
        if (bisher.SequenceEqual(reihenfolge)) return;

        regelwerk.Entscheidungsverfahren.Clear();
        for (int i = 0; i < reihenfolge.Count; i++)
            regelwerk.Entscheidungsverfahren.Add(new EntscheidungsVerfahren { Reihenfolge = i + 1, VerfahrenArt = reihenfolge[i] });
    }

    public async Task LoeschenAsync(int id, CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.StammdatenVerwalten);
        var regelwerk = await repository.FindenNachIdAsync(id, ct)
            ?? throw new FachlicheException($"Regelwerk mit ID {id} nicht gefunden.");
        await repository.LoeschenAsync(regelwerk, ct);
        logger.LogInformation("Regelwerk '{Name}' (ID {Id}) gelöscht.", regelwerk.Name, regelwerk.Id);
    }
}
