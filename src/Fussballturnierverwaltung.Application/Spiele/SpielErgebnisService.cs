using Fussballturnierverwaltung.Application.Abstraktionen;
using Fussballturnierverwaltung.Application.Konflikte;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Application.Spiele.Eingaben;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Fussballturnierverwaltung.Application.Spiele;

#pragma warning disable S107 // Rechte (#659), Ablaufsperre (#656) und Logger sind Querschnitt, fachlich bleiben vier Abhängigkeiten
public class SpielErgebnisService(
    ISpielRepository spielRepository,
    SpielErgebnisValidator validator,
    PlatzhalterAufloesung aufloesung,
    IPlatzhalterKaskadeService kaskade,
    Rechtepruefung rechte,
    IAblaufsperre ablaufsperre,
    EntscheidungsspielAutomatik entscheidungsspielAutomatik,
    ILogger<SpielErgebnisService> logger)
#pragma warning restore S107
{
    public Task<IReadOnlyList<Spiel>> AlleNachRundeAsync(int turnierRundeId, CancellationToken ct = default)
        => spielRepository.AlleNachRundeAsync(turnierRundeId, ct);

    public Task<IReadOnlyList<Spiel>> AlleNachMannschaftAsync(
        int turnierInstanzId, int mannschaftId, CancellationToken ct = default)
        => spielRepository.AlleNachMannschaftAsync(turnierInstanzId, mannschaftId, ct);

    public Task<IReadOnlyList<Mannschaft>> MannschaftenNachInstanzAsync(int turnierInstanzId, CancellationToken ct = default)
        => spielRepository.MannschaftenNachInstanzAsync(turnierInstanzId, ct);

    public Task<Spiel?> FindenNachIdAsync(int spielId, CancellationToken ct = default)
        => spielRepository.FindenNachIdMitErgebnisAsync(spielId, ct);

    public Task<Spiel?> FindenNachIdMitEreignissenAsync(int spielId, CancellationToken ct = default)
        => spielRepository.FindenNachIdMitEreignissenAsync(spielId, ct);

    /// <param name="gesehen">Der Stand, auf dem die Eingabe beruht (#656). Ohne Angabe wird überschrieben, was da ist.</param>
    /// <exception cref="KonfliktException">Das Spiel entspricht nicht mehr <paramref name="gesehen"/>; geschrieben wurde
    /// nichts.</exception>
    public async Task ErgebnisErfassenAsync(
        int spielId, ErgebnisErfassenEingabe eingabe, CancellationToken ct = default, Spielstand? gesehen = null)
    {
        await rechte.VerlangenAsync(Berechtigung.ErgebnisseEintragen, Turnierteil.Spiel, spielId, ct);
        await using var sperre = await TurnierHaltenAsync([spielId], ct);
        await StandVerlangenAsync(spielId, gesehen, ct);
        await ErgebnisSetzenAsync(spielId, eingabe, ct);
    }

    /// <summary>Hält das Turnier von der Prüfung bis zum Ende der Folgen (Kaskade, Platzhalter), sonst rechnete ein zweites
    /// Gerät dazwischen mit halbem Stand (#656). Alle <paramref name="spielIds"/> gehören zu einem Turnier.</summary>
    private async Task<IAsyncDisposable> TurnierHaltenAsync(IReadOnlyList<int> spielIds, CancellationToken ct)
    {
        var turniere = await spielRepository.TurnierInstanzIdsAsync(spielIds, ct);
        return await ablaufsperre.HaltenAsync(turniere.FirstOrDefault(), ct);
    }

    /// <summary>Nur unter der Sperre des Turniers aussagekräftig.</summary>
    private async Task StandVerlangenAsync(int spielId, Spielstand? gesehen, CancellationToken ct)
    {
        if (gesehen is null) return;
        var spiel = await spielRepository.FindenNachIdMitErgebnisAsync(spielId, ct)
            ?? throw new KonfliktException(new(Konfliktgegenstand.Spiel, Geloescht: true));
        gesehen.Verlangen(spiel);
    }

    /// <summary>Wie <see cref="ErgebnisErfassenAsync"/>, ohne Prüfung der Rechte: Die Simulation hat ihr eigenes Recht einmal
    /// für alle Spiele geprüft. Der Aufrufer hält die Sperre des Turniers (#656).</summary>
    /// <param name="platzhalterAufloesen">Issue #386: <c>false</c> nur für Massensimulationen, die die Vorwärts-Auflösung
    /// (<see cref="PlatzhalterAutomatischAufloesenAsync"/>) einmal je Block statt je Spiel selbst anstoßen.</param>
    /// <param name="ereignisse">Die Ereignisse des simulierten Spiels, im selben Speichervorgang wie das Ergebnis (#740).</param>
    internal async Task ErgebnisSetzenAsync(
        int spielId, ErgebnisErfassenEingabe eingabe, CancellationToken ct = default, bool platzhalterAufloesen = true,
        IReadOnlyCollection<SpielEreignis>? ereignisse = null)
    {
        var spiel = await spielRepository.FindenNachIdMitRundeUndHinspielAsync(spielId, ct)
            ?? throw new FachlicheException($"Spiel {spielId} nicht gefunden.");

        var ergebnis = GeprueftesErgebnis(spiel, eingabe);
        bool ueberschreibt = spiel.Ergebnis is not null;

        // Ein neues Hinspiel-Ergebnis entzieht einem bereits gespielten Rückspiel die Grundlage seiner
        // Gesamtwertung (Sieger, ggf. Verlängerung) — dessen Ergebnis wird daher zurückgesetzt,
        // im selben Speichervorgang: Sonst ginge es auch verloren, wenn das neue Ergebnis scheitert (#740).
        var rueckspielIds = HinRueckspielWertung.IstHinspiel(spiel, spiel.TurnierRunde)
            ? await RueckspieleMitErgebnisAsync([spiel], ct)
            : [];
        await spielRepository.ErgebnisSetzenAsync(spielId, ergebnis, ereignisse ?? [], rueckspielIds, ct);

        // Ohne Platzhalter-Auflösung ruft nur die Simulation auf — dort je Spiel eine Zeile würde das
        // Ablaufprotokoll (#413) bei einer Massensimulation fluten.
        logger.Log(platzhalterAufloesen ? LogLevel.Information : LogLevel.Debug,
            "Ergebnis für Spiel {Id} erfasst: {Heim}:{Auswaerts} ({Art}).",
            spielId, eingabe.HeimToreRegulaer, eingabe.AuswaertsToreRegulaer, ergebnis.EntscheidungArt);

        // Ein überschriebenes Ergebnis kann den Sieger ändern — bereits damit aufgelöste Folgepaarungen
        // korrigiert erst die Rückwärts-Kaskade (Issue #88); die Vorwärts-Auflösung unten füllt nur noch
        // offene Platzhalter (Issue #346-Folgefund: Rückspiel per Elfmeterschießen umentschieden, das
        // Halbfinale behielt den alten Sieger).
        if (ueberschreibt || rueckspielIds.Count > 0)
            await KaskadeAusloesenAsync([spielId, .. rueckspielIds], ct);

        if (platzhalterAufloesen)
            await PlatzhalterAutomatischAufloesenAsync(spielId, ct);
    }

    /// <summary>Wertet die Eingabe zum geprüften Ergebnis samt Sieger und Entscheidungsart. Wirft, solange das
    /// Spiel Platzhalter enthält oder einem K.-o.-Rückspiel das Hinspiel-Ergebnis fehlt.</summary>
    private SpielErgebnis GeprueftesErgebnis(Spiel spiel, ErgebnisErfassenEingabe eingabe)
    {
        if (spiel.HeimMannschaftId is not { } heimId || spiel.AuswaertsMannschaftId is not { } auswaertsId)
            throw new FachlicheException(
                "Das Spiel enthält Platzhalter, die noch nicht aufgelöst wurden.");

        // Issue #346: in K.-o.-Runden mit Hin-/Rückspiel entscheidet das Rückspiel über das Gesamtergebnis
        // beider Spiele (Auswärtstorregel nur bei aktivem Flag, AD-001) — nicht mehr nur bei aktiver
        // Auswärtstorregel wie zuvor, wodurch ohne Regel schlicht der Rückspielsieger weiterkam.
        var runde = spiel.TurnierRunde;
        bool istRueckspiel = HinRueckspielWertung.IstRueckspiel(spiel, runde);

        SpielErgebnis? hinspielErgebnis = istRueckspiel
            ? spiel.Hinspiel?.Ergebnis ?? throw new FachlicheException(
                "Das Hinspiel dieser Paarung hat noch kein Ergebnis. Bitte zuerst das Hinspiel erfassen.")
            : null;

        var (sieger, entscheidungArt) = SiegerErmittlung.Bestimmen(
            heimId, auswaertsId, eingabe, hinspielErgebnis, HinRueckspielWertung.AuswaertstorRegel(spiel, runde));

        ValidationException.WerfenWennUngueltig(validator.Validieren(new SpielErgebnisEingabe(
            heimId, auswaertsId,
            eingabe.HeimToreRegulaer, eingabe.AuswaertsToreRegulaer,
            eingabe.HeimToreVerlaengerung, eingabe.AuswaertsToreVerlaengerung,
            eingabe.HeimElfmetertore, eingabe.AuswaertsElfmetertore,
            entscheidungArt, sieger,
            eingabe.HalbzeitHeimTore, eingabe.HalbzeitAuswaertsTore,
            IstGesamtwertung: istRueckspiel,
            IstHinspiel: HinRueckspielWertung.IstHinspiel(spiel, runde),
            Wiederholung: eingabe.Wiederholung,
            SiegerErforderlich: HinRueckspielWertung.BrauchtSieger(spiel, runde),
            RemisNachVerlaengerungErlaubt: spiel.EntscheidungsRemisErlaubt)));

        return NeuesErgebnis(eingabe, sieger, entscheidungArt);
    }

    private static SpielErgebnis NeuesErgebnis(
        ErgebnisErfassenEingabe eingabe, int? sieger, EntscheidungArt entscheidungArt) => new()
    {
        HeimToreRegulaer           = eingabe.HeimToreRegulaer,
        AuswaertsToreRegulaer      = eingabe.AuswaertsToreRegulaer,
        HeimToreVerlaengerung      = eingabe.HeimToreVerlaengerung,
        AuswaertsToreVerlaengerung = eingabe.AuswaertsToreVerlaengerung,
        HeimElfmetertore           = eingabe.HeimElfmetertore,
        AuswaertsElfmetertore      = eingabe.AuswaertsElfmetertore,
        HeimToreWiederholung       = eingabe.Wiederholung?.HeimTore,
        AuswaertsToreWiederholung  = eingabe.Wiederholung?.AuswaertsTore,
        HeimToreWiederholungVerlaengerung      = eingabe.Wiederholung?.HeimToreVerlaengerung,
        AuswaertsToreWiederholungVerlaengerung = eingabe.Wiederholung?.AuswaertsToreVerlaengerung,
        HalbzeitHeimTore           = eingabe.HalbzeitHeimTore,
        HalbzeitAuswaertsTore      = eingabe.HalbzeitAuswaertsTore,
        SiegerMannschaftId         = sieger,
        EntscheidungArt            = entscheidungArt,
        MitChancendaten            = eingabe.MitChancendaten
    };

    /// <summary>Issue #346: Rückspiele (mit Ergebnis) der übergebenen K.-o.-Hinspiele — deren Gesamtwertung
    /// hängt am Hinspiel-Ergebnis und muss mit ihm zusammen zurückgesetzt werden.</summary>
    private async Task<IReadOnlyList<int>> RueckspieleMitErgebnisAsync(
        IReadOnlyList<Spiel> hinspiele, CancellationToken ct)
    {
        var ergebnis = new List<int>();
        foreach (var rundeId in hinspiele.Select(s => s.TurnierRundeId).Distinct())
        {
            var hinIds = hinspiele.Where(s => s.TurnierRundeId == rundeId).Select(s => s.Id).ToHashSet();
            ergebnis.AddRange((await spielRepository.AlleNachRundeAsync(rundeId, ct))
                .Where(s => s.IstRueckspiel && s.HinspielId is int h && hinIds.Contains(h) && s.Ergebnis is not null)
                .Select(s => s.Id));
        }
        return ergebnis;
    }

    /// <summary>
    /// Löst nach jedem gespeicherten Ergebnis automatisch die Platzhalter aller Runden der
    /// Turnierinstanz auf, die dadurch (ganz oder teilweise, Issue #206) ermittelbar geworden sind —
    /// Vorwärts-Gegenstück zur Rückwärts-Kaskade in <see cref="KaskadeAusloesenAsync"/> (Issue #88,
    /// hier #90). Läuft bewusst ohne Vorprüfung "ist die ganze Runde jetzt komplett": eine Runde kann
    /// mehrere unabhängige Gruppen enthalten (z.B. Gruppenphase mit GruppenAnzahl &gt; 1) — eine bereits
    /// fertige Gruppe soll sofort auflösen, auch wenn eine andere Gruppe derselben Runde noch offen ist.
    /// Eine frühere Version prüfte hier "ist die GESAMTE Runde abgeschlossen" und verpasste dadurch genau
    /// diesen Fall (Fund beim manuellen #206-Test). <see cref="PlatzhalterAufloesung.RundeAufloesenAsync"/>
    /// ist für Runden ohne offene Platzhalter-Spiele bereits günstig (früher Return), daher ist der
    /// Verzicht auf die Vorprüfung unkritisch. Auch von <see cref="Simulation.SimulationsService"/>
    /// genutzt, da simulierte Ergebnisse den Spielrepository-Zugriff direkt nutzen und nicht über
    /// <see cref="ErgebnisErfassenAsync"/> laufen.
    /// </summary>
    internal async Task PlatzhalterAutomatischAufloesenAsync(int spielId, CancellationToken ct = default)
    {
        var spiel = await spielRepository.FindenNachIdMitErgebnisAsync(spielId, ct);
        if (spiel is null) return;

        await using var sperre = await ablaufsperre.HaltenAsync(spiel.TurnierInstanzId, ct);
        // Vor dem Auflösen: Ein ausstehendes Entscheidungsspiel hält die betroffenen Plätze offen (#484)
        await entscheidungsspielAutomatik.AbgleichenAsync(spiel.TurnierInstanzId, ct);
        await aufloesung.AlleRundenAufloesenAsync(spiel.TurnierInstanzId, ct);
    }

    /// <param name="gesehen">Wie bei <see cref="ErgebnisErfassenAsync"/>.</param>
    /// <exception cref="KonfliktException">Das Spiel entspricht nicht mehr <paramref name="gesehen"/>.</exception>
    public async Task ErgebnisLoeschenAsync(int spielId, CancellationToken ct = default, Spielstand? gesehen = null)
    {
        await rechte.VerlangenAsync(Berechtigung.ErgebnisseLoeschen, Turnierteil.Spiel, spielId, ct);
        await using var sperre = await TurnierHaltenAsync([spielId], ct);
        await StandVerlangenAsync(spielId, gesehen, ct);
        var ids = await MitAbhaengigenRueckspielenAsync([spielId], ct);
        await spielRepository.ErgebnisseLoeschenAsync(ids, ct);
        logger.LogInformation("Ergebnis für Spiel {Id} gelöscht.", spielId);
        await KaskadeAusloesenAsync(ids, ct);
    }

    public async Task<int> MehrereErgebnisseLoeschenAsync(IReadOnlyList<int> spielIds, CancellationToken ct = default)
    {
        await rechte.VerlangenAsync(Berechtigung.ErgebnisseLoeschen, Turnierteil.Spiel, spielIds, ct);
        await using var sperre = await TurnierHaltenAsync(spielIds, ct);
        var ids = await MitAbhaengigenRueckspielenAsync(spielIds, ct);
        await spielRepository.ErgebnisseLoeschenAsync(ids, ct);
        logger.LogInformation("{Anzahl} Ergebnis(se) gelöscht.", ids.Count);
        await KaskadeAusloesenAsync(ids, ct);
        return spielIds.Count;
    }

    /// <summary>Ergänzt die übergebenen Spiel-IDs um die Rückspiele (mit Ergebnis) enthaltener
    /// K.-o.-Hinspiele — ohne Hinspiel-Ergebnis ist deren Gesamtwertung hinfällig (Issue #346).</summary>
    private async Task<IReadOnlyList<int>> MitAbhaengigenRueckspielenAsync(
        IReadOnlyList<int> spielIds, CancellationToken ct)
    {
        var hinspiele = new List<Spiel>();
        foreach (var id in spielIds)
        {
            var spiel = await spielRepository.FindenNachIdMitRundeUndHinspielAsync(id, ct);
            if (spiel is not null && HinRueckspielWertung.IstHinspiel(spiel, spiel.TurnierRunde))
                hinspiele.Add(spiel);
        }
        if (hinspiele.Count == 0) return spielIds;

        var rueckspiele = await RueckspieleMitErgebnisAsync(hinspiele, ct);
        return [.. spielIds.Concat(rueckspiele).Distinct()];
    }

    /// <summary>
    /// Prüft nach jedem Ergebnis-Reset (einzeln oder Batch, gleich über welchen Aufrufer — WPF oder
    /// Konsole), ob automatisch generierte Folgerunden-Inhalte zurückgenommen oder neu generiert werden
    /// müssen. Zentral hier statt an jeder Aufrufstelle (Issue #125) — betrifft dadurch automatisch auch
    /// die Konsole, die dieselben Methoden nutzt. Delegiert an <see cref="IPlatzhalterKaskadeService.KaskadeAusloesenAsync"/>,
    /// das denselben zentralen Trigger auch für <see cref="Auslosungen.AuslosungService"/> bereitstellt
    /// (Issue #306).
    /// </summary>
    private async Task KaskadeAusloesenAsync(IReadOnlyList<int> spielIds, CancellationToken ct)
    {
        var instanzIds = await spielRepository.TurnierInstanzIdsAsync(spielIds, ct);
        foreach (var instanzId in instanzIds)
            await kaskade.KaskadeAusloesenAsync(instanzId, ct);
    }
}
