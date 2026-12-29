using Fussballturnierverwaltung.Application.Ranglisten.Eingaben;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Ranglisten;
using Fussballturnierverwaltung.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Fussballturnierverwaltung.Application.Ranglisten;

public class RanglisteService(
    IRanglisteRepository repository,
    RanglisteValidator validator,
    IAktuellerBenutzer benutzer,
    ILogger<RanglisteService> logger)
{
    // Ganze Ranglisten bekommt nur, wer sie verwaltet oder danach auslost (#865). Alles andere hier ist ohne Recht
    // lesbar, weil es auch Ansichten ohne Bearbeitung brauchen – und liefert nur Namen, Plätze oder Abgeleitetes.

    /// <summary>Alle Ranglisten mit Einträgen — für die Ranglistenpflege.</summary>
    public async Task<IReadOnlyList<Rangliste>> AlleAbrufenAsync(CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.StammdatenVerwalten);
        return await repository.AlleFindenMitEintraegenAsync(ct);
    }

    /// <summary>Nur die Mannschafts-Ranglisten, ohne Einträge — für Auswahllisten (Standard-Rangliste einer Runde,
    /// #393; Land- und Verband-Editor; Lostöpfe, #729). Länder-Ranglisten sind dort nicht wählbar (#729).</summary>
    public async Task<IReadOnlyList<Rangliste>> MannschaftsRanglistenOhneEintraegeAbrufenAsync(CancellationToken ct = default)
        => (await repository.AlleFindenAsync(ct)).Where(r => r.Art == RanglistenArt.Mannschaften).ToList();

    /// <summary>Nur die Länder-Ranglisten, ohne Einträge — für die Topfregel „Meister der Top-Länder“ einer Runde (#577).</summary>
    public async Task<IReadOnlyList<Rangliste>> LaenderRanglistenOhneEintraegeAbrufenAsync(CancellationToken ct = default)
        => (await repository.AlleFindenAsync(ct)).Where(r => r.Art == RanglistenArt.Laender).ToList();

    /// <summary>Liga je Verein aus den Ligapyramiden — Untertitel im Spielkopf bei nationalen Vereinsduellen (#384).</summary>
    public async Task<Ligazugehoerigkeit> LigazugehoerigkeitAbrufenAsync(CancellationToken ct = default)
        => Ligazugehoerigkeit.Aus(await repository.LigapyramidenDerLaenderAsync(ct));

    /// <summary>Meister je Land in Reihenfolge der Länder-Rangliste (#577), siehe <see cref="IRanglisteRepository.MeisterJeLandAsync"/>.</summary>
    public Task<IReadOnlyList<int?>> MeisterJeLandAbrufenAsync(int laenderRanglisteId, CancellationToken ct = default)
        => repository.MeisterJeLandAsync(laenderRanglisteId, ct);

    /// <summary>Platz je Mannschaft — für den Vorschlag des Teilnehmerpools, den auch Zuschauer sehen (#865).</summary>
    public Task<IReadOnlyDictionary<int, int>> PlaetzeAbrufenAsync(int id, CancellationToken ct = default)
        => repository.PlaetzeAsync(id, ct);

    /// <summary>Eine Rangliste mit Einträgen — zum Befüllen der Lostöpfe.</summary>
    public async Task<Rangliste?> FindenNachIdAsync(int id, CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.AuslosungDurchfuehren);
        return await repository.FindenNachIdMitEintraegenAsync(id, ct);
    }

    public async Task<Rangliste> ErstellenAsync(RanglisteErstellenEingabe eingabe, CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.StammdatenVerwalten);
        ValidationException.WerfenWennUngueltig(validator.Validieren(eingabe));

        var rangliste = new Rangliste
        {
            Name   = eingabe.Name.Trim(),
            Datum  = eingabe.Datum,
            Quelle = eingabe.Quelle.Trim(),
            ProfigrenzeSpielklasse = eingabe.ProfigrenzeSpielklasse,
            PokalsiegerId = eingabe.PokalsiegerId,
            Art = eingabe.Art
        };

        EintraegeAbgleichen(rangliste, eingabe.Eintraege, eingabe.LandEintraege ?? []);
        AbschnitteAbgleichen(rangliste, eingabe.Abschnitte ?? []);

        await repository.HinzufuegenAsync(rangliste, ct);
        logger.LogInformation("Rangliste '{Name}' angelegt (ID {Id}).", rangliste.Name, rangliste.Id);
        return rangliste;
    }

    public async Task AktualisierenAsync(int id, RanglisteAktualisierenEingabe eingabe, CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.StammdatenVerwalten);
        var rangliste = await repository.FindenNachIdMitEintraegenAsync(id, ct)
            ?? throw new InvalidOperationException($"Rangliste mit ID {id} nicht gefunden.");

        ValidationException.WerfenWennUngueltig(validator.Validieren(eingabe, rangliste.Art));

        rangliste.Name   = eingabe.Name.Trim();
        rangliste.Datum  = eingabe.Datum;
        rangliste.Quelle = eingabe.Quelle.Trim();
        // Der Editor gibt Profigrenze und Pokalsieger immer mit (#393, #583).
        rangliste.ProfigrenzeSpielklasse = eingabe.ProfigrenzeSpielklasse;
        rangliste.PokalsiegerId = eingabe.PokalsiegerId;

        EintraegeAbgleichen(rangliste, eingabe.Eintraege, eingabe.LandEintraege ?? []);

        // Wie beim Erstellen: ohne Abschnitte hat die Rangliste keine (#596, vorher blieben sie für den Import stehen).
        AbschnitteAbgleichen(rangliste, eingabe.Abschnitte ?? []);

        await repository.SpeichernAenderungenAsync(ct);
        logger.LogInformation("Rangliste '{Name}' (ID {Id}) aktualisiert.", rangliste.Name, rangliste.Id);
    }

    // Je Art wird nur die passende Liste gepflegt, die andere bleibt leer (#729). Schlüssel-Abgleich, damit die
    // Ids der verbleibenden Einträge erhalten bleiben.
    private static void EintraegeAbgleichen(
        Rangliste rangliste,
        IReadOnlyList<RanglistenEintragEingabe> mannschaften,
        IReadOnlyList<LandRanglistenEintragEingabe> laender)
    {
        if (rangliste.Art == RanglistenArt.Laender)
        {
            EintragsAbgleich.Abgleichen(rangliste.LandEintraege, laender,
                e => e.LandId, e => e.LandId,
                e => new LandRanglistenEintrag { LandId = e.LandId },
                (eintrag, e) =>
                {
                    eintrag.Rang   = e.Rang;
                    eintrag.Punkte = e.Punkte;
                });
            return;
        }

        EintragsAbgleich.Abgleichen(rangliste.Eintraege, mannschaften,
            e => e.MannschaftId, e => e.MannschaftId,
            e => new RanglistenEintrag { MannschaftId = e.MannschaftId },
            (eintrag, e) =>
            {
                eintrag.Rang   = e.Rang;
                eintrag.Punkte = e.Punkte;
            });
    }

    // Schlüssel-Abgleich statt Löschen und Neuanlegen: bestehende Abschnitte werden geändert, fehlende entfernt,
    // neue (ohne Id) angelegt.
    private static void AbschnitteAbgleichen(Rangliste rangliste, IReadOnlyList<RanglistenAbschnittEingabe> eingaben)
    {
        var behalten = eingaben.Where(e => e.Id is not null).Select(e => e.Id!.Value).ToHashSet();
        foreach (var entfernt in rangliste.Abschnitte.Where(a => !behalten.Contains(a.Id)).ToList())
            rangliste.Abschnitte.Remove(entfernt);

        foreach (var eingabe in eingaben)
        {
            var abschnitt = eingabe.Id is int id ? rangliste.Abschnitte.FirstOrDefault(a => a.Id == id) : null;
            if (abschnitt is null)
            {
                abschnitt = new RanglistenAbschnitt();
                rangliste.Abschnitte.Add(abschnitt);
            }
            abschnitt.Name = eingabe.Name.Trim();
            abschnitt.Spielklasse = eingabe.Spielklasse;
            abschnitt.BisPlatz = eingabe.BisPlatz;
        }
    }

    public async Task LoeschenAsync(int id, CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.StammdatenVerwalten);
        var rangliste = await repository.FindenNachIdAsync(id, ct)
            ?? throw new InvalidOperationException($"Rangliste mit ID {id} nicht gefunden.");
        await repository.LoeschenAsync(rangliste, ct);
        logger.LogInformation("Rangliste '{Name}' (ID {Id}) gelöscht.", rangliste.Name, rangliste.Id);
    }
}
