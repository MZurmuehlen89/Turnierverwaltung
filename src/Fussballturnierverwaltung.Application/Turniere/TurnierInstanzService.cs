using Fussballturnierverwaltung.Application.Abstraktionen;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Application.Spielplan.Eingaben;
using Fussballturnierverwaltung.Application.Turniere.Eingaben;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Fussballturnierverwaltung.Application.Turniere;

#pragma warning disable S107 // Turnier, Runden und Regeln werden gemeinsam geprüft und gespeichert; weiteres Teilen wäre eine Aufteilung nur für die Zahl (#511)
public class TurnierInstanzService(
    ITurnierInstanzRepository repository,
    ITurnierRundeRepository rundeRepository,
    TurnierValidator validator,
    UebergangsregelService uebergangsregelService,
    KoRegelwerkPruefung koRegelwerkPruefung, // #624: Konfigurationspruefung K.-o.-Runde ↔ Regelwerk
    IAktuellerBenutzer benutzer,
    ILogger<TurnierInstanzService> logger)
#pragma warning restore S107
{
    public Task<IReadOnlyList<TurnierInstanz>> AlleAbrufenAsync(CancellationToken ct = default)
        => repository.AlleFindenMitVorlageAsync(ct);

    public Task<TurnierInstanz?> FindenNachIdMitRundenAsync(int id, CancellationToken ct = default)
        => repository.FindenNachIdMitRundenAsync(id, ct);

    /// <summary>Vor dem Anzeigen eines Turniers: Eine Abfrage allein zeigte bereits geladene Werte, auch wenn ein anderes
    /// Gerät sie geändert hat (#656). <c>false</c>, wenn es das Turnier nicht mehr gibt.</summary>
    public Task<bool> AuffrischenAsync(int id, CancellationToken ct = default) => repository.AuffrischenAsync(id, ct);

    /// <summary>Alle Turniervorlagen als Muster für die Vorschläge zu Rundenübergängen (#167, Quelle A). Auch für die
    /// Turnierleitung, die von den Vorlagen sonst nichts sieht (#659); wer keine Runden bearbeiten darf, bekommt keine.</summary>
    public async Task<IReadOnlyList<VorlagenMuster>> VorlagenMusterAbrufenAsync(CancellationToken ct = default) =>
        benutzer.Aktuell.DarfIrgendwo(Berechtigung.TurniereBearbeiten)
            ? [.. (await repository.VorlagenMitUebergaengenAsync(ct)).Select(v => VorlagenMuster.Aus(v, v.Runden.SelectMany(r => r.Uebergangsregeln)))]
            : [];

    /// <summary>Legt eine TurnierInstanz ohne Runden an (Runden werden später im Runden-Editor gepflegt).</summary>
    public async Task<TurnierInstanz> ErstellenAsync(
        TurnierInstanzErstellenEingabe instanzEingabe,
        CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.TurniereVerwalten);
        ValidationException.WerfenWennUngueltig(validator.BasisdatenValidieren(
            instanzEingabe.Name, instanzEingabe.SaisonOderJahr, instanzEingabe.ZielMannschaftsanzahl,
            instanzEingabe.Startdatum, instanzEingabe.Enddatum, instanzEingabe.Logo));
        await VorlagenEindeutigkeitPruefenAsync(instanzEingabe.Name, instanzEingabe.Variante, instanzEingabe.Status, null, ct);

        var instanz = new TurnierInstanz
        {
            Name                  = instanzEingabe.Name.Trim(),
            Beschreibung          = instanzEingabe.Beschreibung.Trim(),
            Variante              = instanzEingabe.Variante.Trim(),
            SaisonOderJahr        = instanzEingabe.SaisonOderJahr.Trim(),
            Kategorie             = instanzEingabe.Kategorie,
            ZielMannschaftsanzahl = instanzEingabe.ZielMannschaftsanzahl,
            Logo                  = instanzEingabe.Logo,
            Startdatum            = instanzEingabe.Startdatum,
            Enddatum              = instanzEingabe.Enddatum,
            Status                = instanzEingabe.Status,
            VerbandId             = instanzEingabe.VerbandId,
            LandId                = instanzEingabe.LandId,
            MannschaftsartFilter  = instanzEingabe.MannschaftsartFilter,
            StandardRegelwerkId   = instanzEingabe.StandardRegelwerkId,
            DynamischeTeamstaerkeAktiv = instanzEingabe.DynamischeTeamstaerkeAktiv,
            FuerAlleSichtbar      = instanzEingabe.FuerAlleSichtbar
        };
        foreach (var gastgeberId in (instanzEingabe.GastgeberIds ?? []).Distinct())
            instanz.Gastgeber.Add(new TurnierGastgeber { MannschaftId = gastgeberId });
        foreach (var titelverteidigerId in (instanzEingabe.TitelverteidigerIds ?? []).Distinct())
            instanz.Titelverteidiger.Add(new TurnierTitelverteidiger { MannschaftId = titelverteidigerId });

        await repository.HinzufuegenAsync(instanz, ct);
        logger.LogInformation("TurnierInstanz '{Name}' ({Saison}) angelegt.", instanz.Name, instanz.SaisonOderJahr);
        return instanz;
    }

    /// <summary>Legt eine TurnierInstanz mit ihren Runden an. Validiert die Rundenübergänge.</summary>
    internal async Task<TurnierInstanz> ErstellenMitRundenAsync(
        TurnierInstanzErstellenEingabe instanzEingabe,
        IReadOnlyList<TurnierRundeEingabe> rundenEingaben,
        CancellationToken ct = default)
    {
        ValidationException.WerfenWennUngueltig(validator.BasisdatenValidieren(
            instanzEingabe.Name, instanzEingabe.SaisonOderJahr, instanzEingabe.ZielMannschaftsanzahl,
            instanzEingabe.Startdatum, instanzEingabe.Enddatum, instanzEingabe.Logo));
        await VorlagenEindeutigkeitPruefenAsync(instanzEingabe.Name, instanzEingabe.Variante, instanzEingabe.Status, null, ct);
        ValidationException.WerfenWennUngueltig(validator.RundenValidieren(rundenEingaben));
        await koRegelwerkPruefung.RundenPruefenAsync(rundenEingaben, instanzEingabe.StandardRegelwerkId, ct);

        var instanz = new TurnierInstanz
        {
            Name                  = instanzEingabe.Name.Trim(),
            Beschreibung          = instanzEingabe.Beschreibung.Trim(),
            Variante              = instanzEingabe.Variante.Trim(),
            SaisonOderJahr        = instanzEingabe.SaisonOderJahr.Trim(),
            Kategorie             = instanzEingabe.Kategorie,
            ZielMannschaftsanzahl = instanzEingabe.ZielMannschaftsanzahl,
            Logo                  = instanzEingabe.Logo,
            Startdatum            = instanzEingabe.Startdatum,
            Enddatum              = instanzEingabe.Enddatum,
            Status                = instanzEingabe.Status,
            VerbandId             = instanzEingabe.VerbandId,
            LandId                = instanzEingabe.LandId,
            MannschaftsartFilter  = instanzEingabe.MannschaftsartFilter,
            StandardRegelwerkId   = instanzEingabe.StandardRegelwerkId,
            DynamischeTeamstaerkeAktiv = instanzEingabe.DynamischeTeamstaerkeAktiv,
            FuerAlleSichtbar      = instanzEingabe.FuerAlleSichtbar
        };
        foreach (var gastgeberId in (instanzEingabe.GastgeberIds ?? []).Distinct())
            instanz.Gastgeber.Add(new TurnierGastgeber { MannschaftId = gastgeberId });
        foreach (var titelverteidigerId in (instanzEingabe.TitelverteidigerIds ?? []).Distinct())
            instanz.Titelverteidiger.Add(new TurnierTitelverteidiger { MannschaftId = titelverteidigerId });

        for (int i = 0; i < rundenEingaben.Count; i++)
            instanz.Runden.Add(RundeAusEingabe(rundenEingaben[i], i + 1));

        await repository.HinzufuegenAsync(instanz, ct);
        logger.LogInformation("TurnierInstanz '{Name}' ({Saison}) mit {Runden} Runde(n) angelegt.",
            instanz.Name, instanz.SaisonOderJahr, instanz.Runden.Count);
        return instanz;
    }

    public async Task VollAktualisierenAsync(int id, TurnierInstanzVollAktualisierenEingabe eingabe, CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.TurniereBearbeiten, id);
        await using var sperre = await repository.DefinitionSperrenAsync(id, ct);
        var instanz = await repository.FindenNachIdAsync(id, ct)
            ?? throw new FachlicheException($"TurnierInstanz mit ID {id} nicht gefunden.");
        VorlagenwechselVerlangen(instanz.Status, eingabe.Status);
        if (eingabe.Status != instanz.Status)
            await RegelwerkPflichtPruefenAsync(id, eingabe, ct);
        ValidationException.WerfenWennUngueltig(validator.BasisdatenValidieren(
            eingabe.Name, eingabe.SaisonOderJahr, eingabe.ZielMannschaftsanzahl,
            eingabe.Startdatum, eingabe.Enddatum, eingabe.Logo));
        await VorlagenEindeutigkeitPruefenAsync(eingabe.Name, eingabe.Variante, eingabe.Status, id, ct);
        if (eingabe.StandardRegelwerkId != instanz.StandardRegelwerkId)
            await koRegelwerkPruefung.StandardPruefenAsync(id, eingabe.StandardRegelwerkId, ct);

        instanz.Name                 = eingabe.Name.Trim();
        instanz.Beschreibung         = eingabe.Beschreibung.Trim();
        instanz.Variante             = eingabe.Variante.Trim();
        instanz.SaisonOderJahr       = eingabe.SaisonOderJahr.Trim();
        instanz.Kategorie            = eingabe.Kategorie;
        instanz.ZielMannschaftsanzahl = eingabe.ZielMannschaftsanzahl;
        instanz.Logo                 = eingabe.Logo;
        instanz.Startdatum           = eingabe.Startdatum;
        instanz.Enddatum             = eingabe.Enddatum;
        instanz.Status               = eingabe.Status;
        instanz.VerbandId            = eingabe.VerbandId;
        instanz.LandId               = eingabe.LandId;
        instanz.MannschaftsartFilter = eingabe.MannschaftsartFilter;
        instanz.StandardRegelwerkId  = eingabe.StandardRegelwerkId;
        instanz.DynamischeTeamstaerkeAktiv = eingabe.DynamischeTeamstaerkeAktiv;
        instanz.FuerAlleSichtbar     = eingabe.FuerAlleSichtbar;
        await repository.AktualisierenAsync(instanz, ct);
        if (eingabe.GastgeberIds is not null)
            await repository.GastgeberErsetzenAsync(id, eingabe.GastgeberIds, ct);
        if (eingabe.TitelverteidigerIds is not null)
            await repository.TitelverteidigerErsetzenAsync(id, eingabe.TitelverteidigerIds, ct);
        logger.LogInformation("TurnierInstanz '{Name}' (ID {Id}) aktualisiert.", instanz.Name, id);
    }

    internal async Task AktualisierenAsync(int id, TurnierAktualisierenEingabe eingabe, CancellationToken ct = default)
    {
        var instanz = await repository.FindenNachIdAsync(id, ct)
            ?? throw new FachlicheException($"TurnierInstanz mit ID {id} nicht gefunden.");
        instanz.Name           = eingabe.Name.Trim();
        instanz.SaisonOderJahr = eingabe.SaisonOderJahr.Trim();
        await repository.AktualisierenAsync(instanz, ct);
        logger.LogInformation("TurnierInstanz '{Name}' (ID {Id}) aktualisiert.", instanz.Name, id);
    }

    internal async Task RundeAktualisierenAsync(int rundeId, TurnierRundeAktualisierenEingabe eingabe, CancellationToken ct = default)
    {
        var runde = await rundeRepository.FindenNachIdAsync(rundeId, ct)
            ?? throw new FachlicheException($"TurnierRunde mit ID {rundeId} nicht gefunden.");
        await koRegelwerkPruefung.RundePruefenAsync(runde, eingabe.RegelwerkId, ct);
        runde.Name                   = eingabe.Name.Trim();
        runde.RegelwerkId            = eingabe.RegelwerkId;
        runde.AuswaertstorRegelAktiv = eingabe.AuswaertstorRegelAktiv;
        await rundeRepository.AktualisierenAsync(runde, ct);
        logger.LogInformation("TurnierRunde '{Name}' (ID {Id}) aktualisiert.", runde.Name, rundeId);
    }

    internal async Task<IReadOnlyList<TurnierRunde>> RundenErsetzenAsync(int id, IReadOnlyList<TurnierRundeEingabe> eingaben, CancellationToken ct = default)
    {
        ValidationException.WerfenWennUngueltig(validator.RundenValidieren(eingaben));
        await StandardRundenPruefenAsync(id, eingaben, ct);

        var neueRunden = eingaben.Select((e, i) => RundeAusEingabe(e, i + 1, id)).ToList();

        var ergebnis = await repository.RundenErsetzenAsync(id, neueRunden, ct);
        logger.LogInformation("TurnierInstanz {Id}: {Anzahl} Runde(n) ersetzt.", id, neueRunden.Count);
        return ergebnis;
    }

    /// <summary>Issue #294: ersetzt Runden UND ihre Übergangsregeln atomar in einem Zug — fachlicher
    /// Nachfolger von <c>TurnierVorlageService.RundenSynchronisierenAsync</c>. Ersetzt zuerst die Runden
    /// (bestehendes <see cref="ITurnierInstanzRepository.RundenErsetzenAsync"/>, Ids bleiben für unveränderte
    /// Runden erhalten), ruft danach mit den jetzt realen Runden-Ids <see cref="UebergangsregelService.AlleErsetzenAsync"/> auf.</summary>
    public async Task<IReadOnlyList<TurnierRunde>> RundenUndUebergaengeErsetzenAsync(
        int id,
        IReadOnlyList<TurnierRundeEingabe> rundenEingaben,
        IReadOnlyList<UebergangsregelPositionsEingabe> uebergangsregelEingaben,
        CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.TurniereBearbeiten, id);
        await using var sperre = await repository.DefinitionSperrenAsync(id, ct);
        ValidationException.WerfenWennUngueltig(validator.RundenValidieren(rundenEingaben));
        await StandardRundenPruefenAsync(id, rundenEingaben, ct);

        var neueRunden = rundenEingaben.Select((e, i) => RundeAusEingabe(e, i + 1, id)).ToList();

        var runden = await repository.RundenErsetzenAsync(id, neueRunden, ct);
        await uebergangsregelService.AlleErsetzenAsync(runden, uebergangsregelEingaben, ct);

        logger.LogInformation(
            "TurnierInstanz {Id}: {Anzahl} Runde(n), {AnzahlRegeln} Übergangsregel(n) vollständig ersetzt.",
            id, runden.Count, uebergangsregelEingaben.Count);
        return runden;
    }

    private async Task StandardRundenPruefenAsync(int id, IReadOnlyList<TurnierRundeEingabe> eingaben, CancellationToken ct)
    {
        var instanz = await repository.FindenNachIdAsync(id, ct);
        await koRegelwerkPruefung.RundenPruefenAsync(eingaben, instanz?.StandardRegelwerkId, ct);
    }

    // turnierInstanzId bleibt beim Anlegen einer neuen Instanz 0 — EF setzt ihn über die Navigation.
    private static TurnierRunde RundeAusEingabe(TurnierRundeEingabe e, int reihenfolge, int turnierInstanzId = 0) => new()
    {
        TurnierInstanzId             = turnierInstanzId,
        Name                         = e.Name.Trim(),
        Reihenfolge                  = reihenfolge,
        Rundenart                    = e.Rundenart,
        EingangsMannschaftsanzahl    = e.EingangsMannschaftsanzahl,
        AusgangsMannschaftsanzahl    = e.AusgangsMannschaftsanzahl,
        GruppenAnzahl                = e.GruppenAnzahl,
        RegelwerkId                  = e.RegelwerkId,
        MitRueckspiel                = e.MitRueckspiel,
        AuswaertstorRegelAktiv       = e.AuswaertstorRegelAktiv,
        NeutralerSpielort            = e.NeutralerSpielort,
        Ueberraschungsfaktor         = e.Ueberraschungsfaktor,
        Spielbedeutung               = e.Spielbedeutung,
        Punktevortrag                = e.Punktevortrag,
        KonfigurationJson            = e.KonfigurationJson,
        EingangUeberUebergangsregeln = e.EingangUeberUebergangsregeln,
        PaarungFestVorgegeben        = e.PaarungFestVorgegeben,
        VorgegebeneAuslosungsart     = e.VorgegebeneAuslosungsart,
        VorgegebeneAuslosungsregeln  = [.. e.VorgegebeneAuslosungsregeln ?? []],
        VorgegebeneGruppenposition   = e.VorgegebeneGruppenposition,
        GastgeberGruppen             = [.. e.GastgeberGruppen ?? []],
        TitelverteidigerGruppe       = e.TitelverteidigerGruppe,
        KombinationstabelleJson      = e.KombinationstabelleJson,
        TopfrasterJson               = e.TopfrasterJson,
        StandardRanglisteId   = e.StandardRanglisteId,
        Topfregel                    = e.Topfregel,
        MeisterTopLaenderAnzahl      = e.MeisterTopLaenderAnzahl,
        LaenderRanglisteId           = e.LaenderRanglisteId,
        GegnerJeTopf                 = e.GegnerJeTopf,
        TabellenBereiche             = [.. (e.TabellenBereiche ?? []).OrderBy(b => b.PlatzVon).Select(b => new TabellenBereich
        {
            PlatzVon    = b.PlatzVon,
            PlatzBis    = b.PlatzBis,
            Art         = b.Art,
            Bezeichnung = b.Bezeichnung.Trim()
        })]
    };

    /// <summary>Ab „Auslosung“ braucht jede Runde ein Regelwerk, eigenes oder den Standard.</summary>
    private async Task RegelwerkPflichtPruefenAsync(int id, TurnierInstanzVollAktualisierenEingabe eingabe, CancellationToken ct)
    {
        var mitRunden = await repository.FindenNachIdMitRundenAsync(id, ct)
            ?? throw new FachlicheException($"TurnierInstanz mit ID {id} nicht gefunden.");
        ValidationException.WerfenWennUngueltig(validator.RegelwerkPflichtValidieren(
            mitRunden.Runden.ToList(), eingabe.Status, eingabe.StandardRegelwerkId));
    }

    /// <summary>Ein Turnier zur Vorlage machen oder umgekehrt ist technisch ein Statuswechsel, gehört aber zum Verwalten
    /// der Vorlagen (#659).</summary>
    private void VorlagenwechselVerlangen(TurnierStatus bisher, TurnierStatus neu)
    {
        if ((bisher == TurnierStatus.Vorlage) != (neu == TurnierStatus.Vorlage))
            benutzer.Verlangen(Berechtigung.TurniereVerwalten);
    }

    private async Task VorlagenEindeutigkeitPruefenAsync(
        string name, string variante, TurnierStatus status, int? eigeneId, CancellationToken ct)
    {
        if (status != TurnierStatus.Vorlage) return;
        var vorlagen = await repository.AlleNachStatusFindenAsync(TurnierStatus.Vorlage, ct);
        ValidationException.WerfenWennUngueltig(
            TurnierValidator.VorlagenEindeutigkeitValidieren(name, variante, eigeneId, vorlagen));
    }

    public async Task LoeschenAsync(int id, CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.TurniereVerwalten);
        if (await repository.FindenNachIdAsync(id, ct) is null)
            throw new FachlicheException($"TurnierInstanz mit ID {id} nicht gefunden.");
        await repository.LoeschenMitSpielen(id, ct);
    }
}
