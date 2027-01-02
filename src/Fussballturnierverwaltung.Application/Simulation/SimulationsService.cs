using Fussballturnierverwaltung.Application.Abstraktionen;
using Fussballturnierverwaltung.Application.Konflikte;
using Fussballturnierverwaltung.Application.Spiele;
using Fussballturnierverwaltung.Application.Spiele.Eingaben;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Zufall;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Entitaeten.Simulation;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Fussballturnierverwaltung.Application.Simulation;

#pragma warning disable S107 // zehn Abhängigkeiten, eine Verantwortung (Spiele würfeln und speichern); Zufallsquelle und Logger sind Querschnitt (#503), ebenso Rechte (#659) und Ablaufsperre (#656), die Tabellenquelle liefert den Bedarf (#176), die K.-o.-Prüfung bricht vor dem ersten Spiel ab (#708)
public class SimulationsService(
    ISpielRepository spielRepository,
    ITurnierInstanzRepository instanzRepository,
    SpielErgebnisService ergebnisService,
    ISimulationsLaufRepository laufRepository,
    TabellenbedarfQuelle tabellenbedarfQuelle,
    KoRegelwerkPruefung koRegelwerkPruefung,
    Zufallsquelle zufallsquelle,
    Rechtepruefung rechte,
    IAblaufsperre ablaufsperre,
    ILogger<SimulationsService> logger)
#pragma warning restore S107
{
    public Task<IReadOnlyList<SimulationsLauf>> LaeufeAbrufenAsync(
        int turnierInstanzId, CancellationToken ct = default)
        => laufRepository.AlleNachInstanzAsync(turnierInstanzId, ct);

    // ── Freie Einzelspiel-Simulation (kein DB-Bezug) ─────────────────────

    public SimulationsErgebnis EinzelspielSimulieren(
        Mannschaft heim,
        Mannschaft auswaerts,
        IReadOnlyList<EntscheidungsVerfahren> verfahren,
        SimulationsModus modus,
        Random? rng = null)
    {
        var schritt = EinzelspielBisWiederholungSimulieren(heim, auswaerts, verfahren, modus, rng);
        return schritt.Ausstehend?.Austragen() ?? schritt.Ergebnis;
    }

    /// <summary>#691: wie <see cref="EinzelspielSimulieren"/>, hält aber vor einem Wiederholungsspiel an; das Ergebnis steht
    /// dann ohne Wiederholungsspiel da und <see cref="SimulationsSchritt.Ausstehend"/> trägt es auf demselben Zufallsstrom aus.</summary>
    public SimulationsSchritt EinzelspielBisWiederholungSimulieren(
        Mannschaft heim,
        Mannschaft auswaerts,
        IReadOnlyList<EntscheidungsVerfahren> verfahren,
        SimulationsModus modus,
        Random? rng = null)
    {
        rechte.Verlangen(Berechtigung.SimulationAusfuehren);
        rng ??= zufallsquelle.Erzeugen();
        bool ausfuehrlich = modus == SimulationsModus.AusfuehrlicheSimulation;
        var schritt = SimulationsEngine.SimulierenBisWiederholung(heim, auswaerts, verfahren, ausfuehrlich, rng);
        logger.LogDebug("Einzelspiel: {Heim} {H}:{G} {Gast}",
            heim.Name, schritt.Ergebnis.HeimToreRegulaer, schritt.Ergebnis.AuswaertsToreRegulaer, auswaerts.Name);
        return schritt;
    }

    /// <summary>Rückspiel der freien Hin-/Rückspiel-Simulation (#248), ausführlich; <paramref name="heim"/> ist das
    /// Rückspiel-Heimteam, also das Hinspiel-Auswärtsteam. Ist der Gesamtstand nach 180 Minuten ausgeglichen, läuft das
    /// Rückspiel gemäß <paramref name="verfahren"/> in die Verlängerung (und ggf. das Elfmeterschießen) – die im Stadion
    /// des Rückspiels gespielt würde. Die Risikostufe richtet sich nach dem Gesamtstand (#671). Bei aktiver
    /// <paramref name="auswaertstorRegelAktiv"/> entscheiden bei ausgeglichenem Gesamtstand nach 180 Minuten erst die
    /// Auswärtstore der regulären Spielzeit (<see cref="EntscheidungArt.Auswaertstorregel"/>, wie AD-001 im Turnier);
    /// nur bei auch gleich vielen läuft das Verfahren.</summary>
#pragma warning disable S107 // Mannschaften, Hinspiel, Verfahren, Zufall, Regel – ein Parameterobjekt wäre nur Bulk (KISS)
    public SimulationsErgebnis RueckspielSimulieren(
        Mannschaft heim, Mannschaft auswaerts, SimulationsErgebnis hinspiel,
        IReadOnlyList<EntscheidungsVerfahren> verfahren, Random rng, bool auswaertstorRegelAktiv = false)
    {
        var schritt = RueckspielBisWiederholungSimulieren(heim, auswaerts, hinspiel, verfahren, rng, auswaertstorRegelAktiv);
        return schritt.Ausstehend?.Austragen() ?? schritt.Ergebnis;
    }

    /// <summary>#691: wie <see cref="RueckspielSimulieren"/>, hält aber vor einem Wiederholungsspiel an (Ergebnis ohne
    /// Wiederholungsspiel, <see cref="SimulationsSchritt.Ausstehend"/> trägt es auf demselben <paramref name="rng"/> aus).</summary>
    public SimulationsSchritt RueckspielBisWiederholungSimulieren(
        Mannschaft heim, Mannschaft auswaerts, SimulationsErgebnis hinspiel,
        IReadOnlyList<EntscheidungsVerfahren> verfahren, Random rng, bool auswaertstorRegelAktiv = false)
#pragma warning restore S107
    {
        rechte.Verlangen(Berechtigung.SimulationAusfuehren);
        var ergebnis = SimulationsEngine.Simulieren(heim, auswaerts, [], ausfuehrlich: true, rng,
            hinspielstand: Hinspielstand.AusHinspiel(hinspiel.HeimToreRegulaer, hinspiel.AuswaertsToreRegulaer, auswaertstorRegelAktiv));
        logger.LogDebug("Rückspiel: {Heim} {H}:{G} {Gast}",
            heim.Name, ergebnis.HeimToreRegulaer, ergebnis.AuswaertsToreRegulaer, auswaerts.Name);

        // Das Rückspiel-Heimteam war im Hinspiel der Gast.
        bool gesamtstandGleich = HinRueckspielWertung.EntscheidungsverfahrenNoetig(
            hinspiel.HeimToreRegulaer, hinspiel.AuswaertsToreRegulaer,
            ergebnis.HeimToreRegulaer, ergebnis.AuswaertsToreRegulaer,
            auswaertstorRegelAktiv: false);
        bool noetig = HinRueckspielWertung.EntscheidungsverfahrenNoetig(
            hinspiel.HeimToreRegulaer, hinspiel.AuswaertsToreRegulaer,
            ergebnis.HeimToreRegulaer, ergebnis.AuswaertsToreRegulaer,
            auswaertstorRegelAktiv);
        if (gesamtstandGleich && !noetig)
            return new SimulationsSchritt(ergebnis with { EntscheidungArt = EntscheidungArt.Auswaertstorregel }, null);
        if (!noetig || verfahren.Count == 0)
            return new SimulationsSchritt(ergebnis, null);

        return SimulationsEngine.EntscheidungsverfahrenBisWiederholung(
            ergebnis, heim, auswaerts, verfahren, rng, platzverweise: Platzverweise.AusEreignissen(ergebnis.Ereignisse));
    }

    // ── Ein einzelnes Spiel ───────────────────────────────────────────────

    /// <summary>Simuliert ein einzelnes Spiel und speichert das Ergebnis.</summary>
    /// <param name="gesehen">Der Stand, den der Nutzer beim Auslösen vor sich hatte (#656).</param>
    /// <exception cref="KonfliktException">Das Spiel entspricht nicht mehr <paramref name="gesehen"/>.</exception>
    public async Task<SimulationsErgebnis> SpielSimulierenAsync(
        int spielId,
        Random? rng = null,
        CancellationToken ct = default,
        bool ueberschreiben = false,
        Spielstand? gesehen = null)
    {
        await rechte.VerlangenAsync(Berechtigung.SimulationAusfuehren, Turnierteil.Spiel, spielId, ct);
        var turniere = await spielRepository.TurnierInstanzIdsAsync([spielId], ct);
        await using var sperre = await ablaufsperre.HaltenAsync(turniere.FirstOrDefault(), ct);
        var spiel = await SpielFuerSimulationLadenAsync(spielId, ct);
        gesehen?.Verlangen(spiel);
        if (spiel.Status == SpielStatus.Abgeschlossen && !ueberschreiben)
            throw new FachlicheException($"Spiel #{spiel.Spielnummer} ist bereits abgeschlossen.");
        var ergebnis = await SimulierenUndSpeichernAsync(spiel, rng ?? zufallsquelle.Erzeugen(), [], ct);

        // Issue #90: Vorwärts-Auflösung der Folgerunden-Platzhalter — hier für das eine Spiel, bei
        // Massensimulationen einmal je Block (siehe MehrereSimulierenAsync).
        await ergebnisService.PlatzhalterAutomatischAufloesenAsync(spielId, ct);

        return ergebnis;
    }

    /// <summary>Würfelt und speichert ein Spiel, ohne die Platzhalter der Folgerunden aufzulösen — die
    /// Auflösung ist mit Abstand der teuerste Schritt (Issue #386: ~99 % der Laufzeit einer Massensimulation)
    /// und übernimmt der Aufrufer, der auch die Sperre des Turniers hält (#656).</summary>
    private async Task<SimulationsErgebnis> SimulierenUndSpeichernAsync(
        Spiel spiel, Random rng, Dictionary<int, TurnierVorgang> vorgaenge, CancellationToken ct)
    {
        var runde = spiel.TurnierRunde!;
        var verfahren = VerfahrenFuer(spiel, runde);

        // Issue #346: in Paarungen mit Hin- und Rückspiel entscheidet erst das Gesamtergebnis, ob
        // überhaupt ein Entscheidungsverfahren fällig ist — das Hinspiel läuft nie in die Verlängerung,
        // das Rückspiel nur bei ausgeglichenem Gesamtstand (analog zur freien Simulation aus #237).
        bool istRueckspiel = HinRueckspielWertung.IstRueckspiel(spiel, runde);
        var hinspielErgebnis = spiel.Hinspiel?.Ergebnis;
        if (istRueckspiel && hinspielErgebnis is null)
            throw new FachlicheException(
                $"Spiel #{spiel.Spielnummer} ist ein Rückspiel, dessen Hinspiel noch kein Ergebnis hat.");

        // Ein Entscheidungsspiel kann abweichend von der Runde auf neutralem Platz stattfinden (#484)
        bool neutralerSpielort = spiel.NeutralerSpielort ?? runde.NeutralerSpielort;
        var spielortvorteil = await SpielortvorteilErmittelnAsync(spiel, neutralerSpielort, ct);
        var hinspielstand = istRueckspiel
            ? Hinspielstand.AusHinspiel(
                HinRueckspielWertung.HinspielTore(hinspielErgebnis!, heim: true),
                HinRueckspielWertung.HinspielTore(hinspielErgebnis!, heim: false),
                HinRueckspielWertung.AuswaertstorRegel(spiel, runde))
            : default;

        // Issue #171: Ereignisse werden unabhängig vom gewählten Modus immer berechnet und
        // gespeichert (In-Memory-Berechnung ist vernachlässigbar teuer) — sonst bleibt der
        // Spielverlauf leer, wenn ein schnellsimuliertes Spiel später im Detail betrachtet wird.
        // #679: die verborgene Turnierstärke beider Teams, für das ganze Turnier gleich.
        // #359: bei eingeschalteter dynamischer Teamstärke zusätzlich der Stand aus den Ergebnissen davor.
        var vorgang = await VorgangAsync(spiel, vorgaenge, ct);
        var turnierform = vorgang.Form(spiel);
        // #176: in Liga und Gruppenphase braucht jedes Team nach der Tabellenlage vor dem Spieltag etwas anderes.
        var tabellenbedarf = await TabellenbedarfAsync(spiel, runde, vorgang, ct);
        // SpielFuerSimulationLadenAsync schließt Spiele ohne Mannschaft schon aus (#516)
        var heim = spiel.HeimMannschaft!;
        var gast = spiel.AuswaertsMannschaft!;
        var ergebnis = SimulationsEngine.Simulieren(
            heim, gast,
            istRueckspiel ? [] : verfahren, ausfuehrlich: true, rng, spielortvorteil,
            runde.Ueberraschungsfaktor, hinspielstand, runde.Spielbedeutung, neutralerSpielort, turnierform, tabellenbedarf);

        if (istRueckspiel && verfahren.Count > 0)
            ergebnis = RueckspielEntscheiden(ergebnis, spiel, verfahren, rng, spielortvorteil, turnierform);

        await SpeichernAsync(spiel, ergebnis, ct);
        vorgang.Verlauf?.Setzen(spiel, ergebnis);
        vorgang.Tabellenbedarf?.Setzen(spiel, ergebnis);

        // Debug statt Information: je Spiel eine Zeile würde das Ablaufprotokoll (#413) bei einer
        // Massensimulation fluten — dort genügt die Zusammenfassung je Block.
        logger.LogDebug(
            "Spiel #{Nr} simuliert: {Heim} {H}:{G} {Gast} ({Art})",
            spiel.Spielnummer, heim.Name,
            ergebnis.HeimToreRegulaer, ergebnis.AuswaertsToreRegulaer,
            gast.Name, ergebnis.EntscheidungArt);

        return ergebnis;
    }

    /// <summary>Was ein Vorgang je Turnier nur einmal holt und dann merkt (Massensimulation, #386): den Stärke-Seed (#679) und bei
    /// eingeschalteter dynamischer Teamstärke den Verlauf der Wertungen (#359). Der Kandidat für den Seed kommt aus
    /// <see cref="Zufallsquelle.SeedZiehen"/>, nicht aus dem <see cref="Random"/> des Spiels: dessen Strom bleibt unberührt.</summary>
    private async Task<TurnierVorgang> VorgangAsync(Spiel spiel, Dictionary<int, TurnierVorgang> vorgaenge, CancellationToken ct)
    {
        if (vorgaenge.TryGetValue(spiel.TurnierInstanzId, out var vorgang))
            return vorgang;

        int seed = await instanzRepository.StaerkeSeedSichernAsync(spiel.TurnierInstanzId, zufallsquelle.SeedZiehen(), ct);
        var instanz = await instanzRepository.FindenNachIdAsync(spiel.TurnierInstanzId, ct);
        DynamischeTeamstaerkeVerlauf? verlauf = null;
        if (instanz is { DynamischeTeamstaerkeAktiv: true })
        {
            var gastgeberIds = await instanzRepository.GastgeberIdsAsync(instanz.Id, ct);
            var spiele = await spielRepository.AlleNachInstanzAsync(instanz.Id, ct);
            verlauf = new DynamischeTeamstaerkeVerlauf(instanz.Kategorie, gastgeberIds, spiele);
        }
        return vorgaenge[spiel.TurnierInstanzId] = new TurnierVorgang(seed, verlauf);
    }

    /// <summary>Der Bedarf des Spiels (#176) aus dem Stand vor seinem Spieltag; nur für Runden mit Tabelle (Liga, Gruppenphase, Topf-Liga),
    /// sonst <c>null</c>. Der Stand des Turniers wird je Vorgang einmal geladen, beim ersten solchen Spiel.</summary>
    private async Task<TabellenbedarfJeTeam?> TabellenbedarfAsync(Spiel spiel, TurnierRunde runde, TurnierVorgang vorgang, CancellationToken ct)
    {
        // Ein Entscheidungsspiel braucht schlicht den Sieg, keine Tabellenlage (#484)
        if (spiel.IstEntscheidungsspiel || !TabellenbedarfQuelle.KenntBedarf(runde.Rundenart)) return null;

        vorgang.Tabellenbedarf ??= await tabellenbedarfQuelle.AnlegenAsync(
            await spielRepository.AlleNachInstanzAsync(spiel.TurnierInstanzId, ct), ct);
        return vorgang.Tabellenbedarf.BedarfFuer(spiel);
    }

    private sealed class TurnierVorgang(int staerkeSeed, DynamischeTeamstaerkeVerlauf? verlauf)
    {
        public int StaerkeSeed { get; } = staerkeSeed;
        public DynamischeTeamstaerkeVerlauf? Verlauf { get; } = verlauf;

        /// <summary>#176 der Tabellenstand des Turniers, beim ersten Spiel einer Runde mit Tabelle geladen.</summary>
        public TabellenbedarfVerlauf? Tabellenbedarf { get; set; }

        /// <summary>#679 die verborgene Turnierstärke beider Teams, bei aktivem Verlauf um die dynamische Teamstärke ergänzt.</summary>
        public Turnierform Form(Spiel spiel)
        {
            var form = Turnierstaerke.Form(StaerkeSeed, spiel.HeimMannschaft!.Id, spiel.AuswaertsMannschaft!.Id);
            return Verlauf is null ? form : Verlauf.Anwenden(form, spiel);
        }
    }

    private async Task<Spiel> SpielFuerSimulationLadenAsync(int spielId, CancellationToken ct)
    {
        var spiel = await spielRepository.FindenNachIdFuerSimulationAsync(spielId, ct)
            ?? throw new FachlicheException($"Spiel {spielId} nicht gefunden.");

        if (spiel.HeimMannschaft is null || spiel.AuswaertsMannschaft is null)
            throw new FachlicheException(
                $"Spiel #{spiel.Spielnummer} enthält Platzhalter und kann nicht simuliert werden.");

        return spiel;
    }

    private async Task<Spielortvorteil> SpielortvorteilErmittelnAsync(Spiel spiel, bool neutralerSpielort, CancellationToken ct)
    {
        // Issue #352: auf neutralem Platz behält nur ein Gastgeber des Turniers seinen Heimvorteil.
        IReadOnlyCollection<int> gastgeberIds = neutralerSpielort
            ? await instanzRepository.GastgeberIdsAsync(spiel.TurnierInstanzId, ct)
            : [];
        return SimulationsEngine.SpielortvorteilErmitteln(
            neutralerSpielort, spiel.HeimMannschaftId, spiel.AuswaertsMannschaftId, gastgeberIds);
    }

    /// <summary>Die Verfahren, die bei einem Gleichstand in diesem Spiel greifen: keine in Liga, Gruppe und Hinspiel;
    /// darf ein Entscheidungsspiel remis enden, nur die Verlängerung (#484).</summary>
    private static List<EntscheidungsVerfahren> VerfahrenFuer(Spiel spiel, TurnierRunde runde)
    {
        if (!HinRueckspielWertung.BrauchtEntscheidung(spiel, runde)) return [];

        var verfahren = EntscheidungsverfahrenDerRunde(runde);
        return spiel.EntscheidungsRemisErlaubt
            ? [.. verfahren.Where(v => v.VerfahrenArt is VerfahrenArt.VerlaengerungKlassisch
                or VerfahrenArt.GoldenGoal or VerfahrenArt.SilverGoal)]
            : verfahren;
    }

    /// <summary>Die Entscheidungsverfahren der Runde in ihrer Reihenfolge — aus dem Regelwerk der Runde, sonst dem
    /// Standard-Regelwerk des Turniers (AD-026).</summary>
    private static List<EntscheidungsVerfahren> EntscheidungsverfahrenDerRunde(TurnierRunde runde)
        => (runde.Regelwerk ?? runde.TurnierInstanz?.StandardRegelwerk)?.Entscheidungsverfahren
               .OrderBy(v => v.Reihenfolge).ToList() ?? [];

    /// <summary>Wendet die Entscheidungsverfahren auf ein K.-o.-Rückspiel an, wenn der Gesamtstand aus Hin- und
    /// Rückspiel ausgeglichen ist (#346); sonst bleibt das Ergebnis der regulären Spielzeit.</summary>
    private static SimulationsErgebnis RueckspielEntscheiden(
        SimulationsErgebnis ergebnis, Spiel spiel, IReadOnlyList<EntscheidungsVerfahren> verfahren, Random rng,
        Spielortvorteil spielortvorteil, Turnierform turnierform)
    {
        var runde = spiel.TurnierRunde;
        bool neutralerSpielort = spiel.NeutralerSpielort ?? runde.NeutralerSpielort;
        var hinspiel = spiel.Hinspiel!.Ergebnis!;
        bool noetig = HinRueckspielWertung.EntscheidungsverfahrenNoetig(
            HinRueckspielWertung.HinspielTore(hinspiel, heim: true),
            HinRueckspielWertung.HinspielTore(hinspiel, heim: false),
            ergebnis.HeimToreRegulaer, ergebnis.AuswaertsToreRegulaer,
            HinRueckspielWertung.AuswaertstorRegel(spiel, runde));
        if (!noetig)
            return ergebnis;

        // #361: die Verlängerung setzt das Rückspiel fort – mit dessen Platzverweisen, nicht denen des Hinspiels.
        return ergebnis.MitEntscheidung(SimulationsEngine.EntscheidungsverfahrenAnwenden(
            spiel.HeimMannschaft!, spiel.AuswaertsMannschaft!, verfahren, ausfuehrlich: true, rng, spielortvorteil,
            runde.Ueberraschungsfaktor, Platzverweise.AusEreignissen(ergebnis.Ereignisse), runde.Spielbedeutung,
            neutralerSpielort, turnierform));
    }

    /// <summary>Simuliert die übergebenen Spiele in dieser Reihenfolge und löst danach einmal die Platzhalter
    /// der Folgerunden auf (Issue #386) statt nach jedem Spiel. Unbedenklich, weil Spiele innerhalb eines
    /// Blocks nicht über Platzhalter voneinander abhängen (ein K.-o.-Rückspiel hängt über
    /// <see cref="Spiel.HinspielId"/> am Hinspiel, nicht über einen Platzhalter) und die Oberfläche erst nach
    /// dem Block neu lädt. Die Reihenfolge der Zufallszüge und damit die Reproduzierbarkeit per Seed bleibt
    /// unverändert. Bricht ein Spiel ab, werden die bis dahin gespeicherten Ergebnisse trotzdem aufgelöst.
    /// <para>Spiele, die inzwischen ein anderes Gerät eingetragen hat, bleiben unberührt (#656). Gesperrt wird je Spiel,
    /// damit andere während einer langen Simulation weiter eintragen können.</para></summary>
    private async Task<int> MehrereSimulierenAsync(IEnumerable<(int Id, int TurnierInstanzId)> spiele, Random rng, CancellationToken ct)
    {
        int? letzteSpielId = null;
        int simuliert = 0;
        var vorgaenge = new Dictionary<int, TurnierVorgang>();
        try
        {
            foreach (var (spielId, turnierId) in spiele)
            {
                await using var sperre = await ablaufsperre.HaltenAsync(turnierId, ct);
                var spiel = await SpielFuerSimulationLadenAsync(spielId, ct);
                if (spiel.Status == SpielStatus.Abgeschlossen) continue;
                await SimulierenUndSpeichernAsync(spiel, rng, vorgaenge, ct);
                letzteSpielId = spielId;
                simuliert++;
            }
        }
        finally
        {
            if (letzteSpielId is int id)
                await ergebnisService.PlatzhalterAutomatischAufloesenAsync(id, ct);
        }
        return simuliert;
    }

    /// <summary>Gemeinsamer Ablauf der Massensimulationen: ist nichts offen, bleibt es bei 0 (ohne Seed zu ziehen);
    /// sonst ein <see cref="Random"/> für den ganzen Vorgang und ein Block über alle Spiele.</summary>
    /// <param name="ausspielenRundeId">Die Runde, deren dabei entstehende Entscheidungsspiele mitgespielt werden (#484);
    /// ohne Angabe werden sie nur angelegt.</param>
    private async Task<int> OffeneSimulierenAsync(
        IReadOnlyCollection<Spiel> offene, int? seed, CancellationToken ct, int? ausspielenRundeId = null)
    {
        if (offene.Count == 0) return 0;

        await koRegelwerkPruefung.SimulationPruefenAsync(offene.Select(s => s.TurnierRundeId), ct);
        var rng = new Random(seed ?? zufallsquelle.SeedZiehen());
        int simuliert = await MehrereSimulierenAsync(offene.Select(s => (s.Id, s.TurnierInstanzId)), rng, ct);
        if (ausspielenRundeId is { } rundeId)
            simuliert += await EntscheidungsspieleSimulierenAsync(rundeId, rng, ct);
        return simuliert;
    }

    /// <summary>Spielt die offenen Entscheidungsspiele der Runde, bis keine mehr entstehen (#484): Nach dem ersten kann an
    /// der nächsten Platzgrenze das nächste anstehen. Ohne Entscheidungsspiel wird kein Zufall gezogen.</summary>
    private async Task<int> EntscheidungsspieleSimulierenAsync(int turnierRundeId, Random rng, CancellationToken ct)
    {
        int gesamt = 0, simuliert;
        do
        {
            var offene = (await spielRepository.AlleNachRundeAsync(turnierRundeId, ct))
                .Where(s => s.IstEntscheidungsspiel && s.Status != SpielStatus.Abgeschlossen)
                .OrderBy(s => s.IstRueckspiel).ThenBy(s => s.Spielnummer)
                .Select(s => (s.Id, s.TurnierInstanzId))
                .ToList();
            simuliert = offene.Count == 0 ? 0 : await MehrereSimulierenAsync(offene, rng, ct);
            gesamt += simuliert;
        }
        while (simuliert > 0);
        return gesamt;
    }

    // ── Eine freie Auswahl ────────────────────────────────────────────────

    /// <summary>
    /// Simuliert genau die übergebenen, noch nicht abgeschlossenen Spiele — für eine frei
    /// getroffene Mehrfachauswahl in der WPF-Spielliste (Issue #207), unabhängig von
    /// Runde/Gruppe/Spieltag. Bereits abgeschlossene oder nicht gefundene Spiele werden
    /// übersprungen statt die restliche Auswahl abzubrechen. Gibt die Anzahl simulierter Spiele zurück.
    /// </summary>
    public async Task<int> SpieleSimulierenAsync(
        IReadOnlyCollection<int> spielIds,
        int? seed = null,
        CancellationToken ct = default)
    {
        await rechte.VerlangenAsync(Berechtigung.SimulationAusfuehren, Turnierteil.Spiel, spielIds, ct);
        // Issue #346: Hinspiele vor Rückspielen — ein K.-o.-Rückspiel braucht das Hinspiel-Ergebnis.
        var offene = new List<Spiel>();
        foreach (var spielId in spielIds)
        {
            var spiel = await spielRepository.FindenNachIdFuerSimulationAsync(spielId, ct);
            if (spiel is null || spiel.Status == SpielStatus.Abgeschlossen) continue;
            offene.Add(spiel);
        }

        int simuliert = await OffeneSimulierenAsync(
            // #479: frühere Runden zuerst — die Auswahl der Mannschaftsansicht reicht über mehrere Runden.
            [.. offene.OrderBy(s => s.TurnierRunde.Reihenfolge).ThenBy(s => s.IstRueckspiel).ThenBy(s => s.Spielnummer)],
            seed, ct);

        logger.LogInformation("Auswahl: {Anz} Spiel(e) simuliert.", simuliert);
        return simuliert;
    }

    // ── Ein Spieltag ──────────────────────────────────────────────────────

    /// <summary>
    /// Simuliert alle noch nicht abgeschlossenen Spiele eines Spieltags einer Runde.
    /// Gibt die Anzahl simulierter Spiele zurück.
    /// </summary>
    public async Task<int> SpieltageSimulierenAsync(
        int turnierRundeId,
        int spieltag,
        int? seed = null,
        CancellationToken ct = default)
    {
        await rechte.VerlangenAsync(Berechtigung.SimulationAusfuehren, Turnierteil.Runde, turnierRundeId, ct);
        var spiele = await spielRepository.AlleNachRundeAsync(turnierRundeId, ct);
        var offene = spiele
            .Where(s => s.Spieltag == spieltag && s.Status != SpielStatus.Abgeschlossen)
            .ToList();

        int simuliert = await OffeneSimulierenAsync(offene, seed, ct);
        if (simuliert == 0) return 0;

        logger.LogInformation("Spieltag {Tag} (Runde {Id}): {Anz} Spiel(e) simuliert.",
            spieltag, turnierRundeId, simuliert);
        return simuliert;
    }

    // ── Eine Gruppe ───────────────────────────────────────────────────────

    /// <summary>
    /// Simuliert alle noch nicht abgeschlossenen Spiele einer Gruppe innerhalb einer Runde.
    /// <paramref name="gruppenTeamIds"/> enthält die MannschaftIds der Gruppe (bestimmt via HeimMannschaftId).
    /// </summary>
    public async Task<int> GruppeSimulierenAsync(
        int turnierRundeId,
        IReadOnlyCollection<int> gruppenTeamIds,
        int? seed = null,
        CancellationToken ct = default)
    {
        await rechte.VerlangenAsync(Berechtigung.SimulationAusfuehren, Turnierteil.Runde, turnierRundeId, ct);
        var spiele = await spielRepository.AlleNachRundeAsync(turnierRundeId, ct);
        var offene = spiele
            .Where(s => s.Status != SpielStatus.Abgeschlossen
                     && s.HeimMannschaftId.HasValue
                     && gruppenTeamIds.Contains(s.HeimMannschaftId.Value))
            .ToList();

        int simuliert = await OffeneSimulierenAsync(offene, seed, ct);
        if (simuliert == 0) return 0;

        logger.LogInformation("Gruppe (Runde {Id}): {Anz} Spiel(e) simuliert.", turnierRundeId, simuliert);
        return simuliert;
    }

    // ── Spieltag innerhalb einer Gruppe ───────────────────────────────────

    /// <summary>
    /// Simuliert alle noch nicht abgeschlossenen Spiele eines Spieltags innerhalb einer Gruppe.
    /// </summary>
    public async Task<int> SpieltagInGruppeSimulierenAsync(
        int turnierRundeId,
        int spieltag,
        IReadOnlyCollection<int> gruppenTeamIds,
        int? seed = null,
        CancellationToken ct = default)
    {
        await rechte.VerlangenAsync(Berechtigung.SimulationAusfuehren, Turnierteil.Runde, turnierRundeId, ct);
        var spiele = await spielRepository.AlleNachRundeAsync(turnierRundeId, ct);
        var offene = spiele
            .Where(s => s.Spieltag == spieltag
                     && s.Status != SpielStatus.Abgeschlossen
                     && s.HeimMannschaftId.HasValue
                     && gruppenTeamIds.Contains(s.HeimMannschaftId.Value))
            .ToList();

        int simuliert = await OffeneSimulierenAsync(offene, seed, ct);
        if (simuliert == 0) return 0;

        logger.LogInformation("Spieltag {Tag} (Gruppe, Runde {Id}): {Anz} Spiel(e) simuliert.",
            spieltag, turnierRundeId, simuliert);
        return simuliert;
    }

    // ── Hin-/Rückrunde ────────────────────────────────────────────────────

    /// <summary>
    /// Simuliert alle noch nicht abgeschlossenen Spiele einer Rundenhälfte (Hin- oder Rückrunde,
    /// nach <see cref="Spiel.IstRueckspiel"/> unterschieden) — für Liga-Runden mit Rückspiel
    /// (Issue #100) und K.-o.-Runden mit Hin- und Rückspiel (Issue #387), analog zu
    /// <see cref="RundeSimulierenAsync"/> für die gesamte Runde. Ein K.-o.-Rückspiel braucht das
    /// Hinspiel-Ergebnis — Rückspiele mit offenem Hinspiel werden dort übersprungen.
    /// Gibt die Anzahl simulierter Spiele zurück.
    /// </summary>
    public async Task<int> RundenHaelfteSimulierenAsync(
        int turnierRundeId,
        bool istRueckrunde,
        int? seed = null,
        CancellationToken ct = default)
    {
        await rechte.VerlangenAsync(Berechtigung.SimulationAusfuehren, Turnierteil.Runde, turnierRundeId, ct);
        var spiele = await spielRepository.AlleNachRundeAsync(turnierRundeId, ct);
        var offene = spiele
            .Where(s => s.IstRueckspiel == istRueckrunde && s.Status != SpielStatus.Abgeschlossen)
            .ToList();

        if (istRueckrunde && offene.Count > 0)
            offene = await KoRueckspieleOhneHinspielErgebnisEntfernenAsync(offene, spiele, ct);

        int simuliert = await OffeneSimulierenAsync(offene, seed, ct);
        if (simuliert == 0) return 0;

        logger.LogInformation("{Haelfte} (Runde {Id}): {Anz} Spiel(e) simuliert.",
            istRueckrunde ? "Rückrunde" : "Hinrunde", turnierRundeId, simuliert);
        return simuliert;
    }

    /// <summary>In einer K.-o.-Runde braucht ein Rückspiel das Hinspiel-Ergebnis — Rückspiele mit offenem Hinspiel
    /// fallen heraus. In einer Liga-Rückrunde bleibt die Auswahl unverändert.</summary>
    private async Task<List<Spiel>> KoRueckspieleOhneHinspielErgebnisEntfernenAsync(
        List<Spiel> offeneRueckspiele, IReadOnlyCollection<Spiel> spieleDerRunde, CancellationToken ct)
    {
        var runde = (await spielRepository.FindenNachIdFuerSimulationAsync(offeneRueckspiele[0].Id, ct))?.TurnierRunde;
        if (runde is null || !runde.Rundenart.IstKoRunde())
            return offeneRueckspiele;

        var hinspielMitErgebnis = spieleDerRunde.Where(s => s.Ergebnis is not null).Select(s => s.Id).ToHashSet();
        return offeneRueckspiele.Where(s => s.HinspielId is int h && hinspielMitErgebnis.Contains(h)).ToList();
    }

    // ── Eine Runde ────────────────────────────────────────────────────────

    /// <summary>
    /// Simuliert alle noch nicht abgeschlossenen Spiele einer Runde.
    /// Gibt die Anzahl simulierter Spiele zurück.
    /// </summary>
    public async Task<int> RundeSimulierenAsync(
        int turnierRundeId,
        int? seed = null,
        CancellationToken ct = default)
    {
        await rechte.VerlangenAsync(Berechtigung.SimulationAusfuehren, Turnierteil.Runde, turnierRundeId, ct);
        var spiele = await spielRepository.AlleNachRundeAsync(turnierRundeId, ct);
        // Issue #346: Hinspiele vor Rückspielen — ein K.-o.-Rückspiel braucht das Hinspiel-Ergebnis.
        var offene = spiele.Where(s => s.Status != SpielStatus.Abgeschlossen)
            .OrderBy(s => s.IstRueckspiel).ThenBy(s => s.Spielnummer)
            .ToList();

        int simuliert = await OffeneSimulierenAsync(offene, seed, ct, ausspielenRundeId: turnierRundeId);
        if (simuliert == 0) return 0;

        logger.LogInformation("Runde {Id}: {Anz} Spiel(e) simuliert.", turnierRundeId, simuliert);
        return simuliert;
    }

    // ── Ganzes Turnier ────────────────────────────────────────────────────

    /// <summary>
    /// Simuliert alle offenen Spiele des Turniers (Runde für Runde).
    /// Nach jeder K.-o.-Runde werden Sieger fortgeschrieben.
    /// Gibt einen SimulationsLauf zurück.
    /// </summary>
    public async Task<SimulationsLauf> TurnierSimulierenAsync(
        int turnierInstanzId,
        SimulationsModus modus,
        int? seed = null,
        CancellationToken ct = default)
    {
        rechte.Verlangen(Berechtigung.SimulationAusfuehren, turnierInstanzId);
        // #708: vor Seed, Lauf und erstem Spiel – ein Abbruch mitten im Turnier ließe halbe Ergebnisse zurück.
        await KoRundenMitOffenenSpielenPruefenAsync(turnierInstanzId, ct);

        int tatsaecklicherSeed = seed ?? zufallsquelle.SeedZiehen();
        var rng = new Random(tatsaecklicherSeed);

        var lauf = new SimulationsLauf
        {
            TurnierInstanzId = turnierInstanzId,
            StartZeitpunkt   = DateTime.UtcNow,
            ZufallsSeed      = tatsaecklicherSeed,
            Beschreibung     = $"{modus} (Seed: {tatsaecklicherSeed})"
        };
        await laufRepository.HinzufuegenAsync(lauf, ct);

        var instanz = await instanzRepository.FindenNachIdMitRundenAsync(turnierInstanzId, ct)
            ?? throw new FachlicheException($"TurnierInstanz {turnierInstanzId} nicht gefunden.");

        int gesamtSimuliert = 0;
        var runden = instanz.Runden.OrderBy(r => r.Reihenfolge).ToList();

        foreach (var runde in runden)
        {
            var spiele = await spielRepository.AlleNachRundeAsync(runde.Id, ct);
            // Issue #346: Hinspiele vor Rückspielen — ein K.-o.-Rückspiel braucht das Hinspiel-Ergebnis. Sonst die
            // Reihenfolge des Repositorys (Spieltag, Spielnummer).
            var offene = spiele.Where(s => s.Status != SpielStatus.Abgeschlossen).OrderBy(s => s.IstRueckspiel);

            // Je Runde ein Block: MehrereSimulierenAsync löst danach die Platzhalter aller Runden auf, die
            // Folgerunde ist beim nächsten Durchlauf besetzt. Bis #629 schrieb hier zusätzlich
            // TurnierBaumService.SiegerFortsteiernAsync die Sieger fort — dieselbe Auflösung ein zweites Mal, und
            // ohne Turnierbaum mit einer Ausnahme, die ein leeres catch samt jedem anderen Fehler verschluckte.
            gesamtSimuliert += await MehrereSimulierenAsync(offene.Select(s => (s.Id, s.TurnierInstanzId)), rng, ct);
            // Vor der Folgerunde: Erst die Entscheidungsspiele legen ihre Teilnehmer fest (#484)
            gesamtSimuliert += await EntscheidungsspieleSimulierenAsync(runde.Id, rng, ct);
        }

        lauf.EndZeitpunkt = DateTime.UtcNow;
        await laufRepository.AktualisierenAsync(lauf, ct);

        logger.LogInformation(
            "Turnier {Id} simuliert: {Anz} Spiel(e), Seed {Seed}.",
            turnierInstanzId, gesamtSimuliert, tatsaecklicherSeed);

        return lauf;
    }

    private async Task KoRundenMitOffenenSpielenPruefenAsync(int turnierInstanzId, CancellationToken ct)
    {
        var rundenIds = new List<int>();
        var instanz = await instanzRepository.FindenNachIdMitRundenAsync(turnierInstanzId, ct)
            ?? throw new FachlicheException($"TurnierInstanz {turnierInstanzId} nicht gefunden.");
        foreach (var runde in instanz.Runden.Where(r => r.Rundenart.IstKoRunde()))
        {
            var spiele = await spielRepository.AlleNachRundeAsync(runde.Id, ct);
            if (spiele.Any(s => s.Status != SpielStatus.Abgeschlossen)) rundenIds.Add(runde.Id);
        }
        await koRegelwerkPruefung.SimulationPruefenAsync(rundenIds, ct);
    }

    // ── Speichern ─────────────────────────────────────────────────────────

    private async Task SpeichernAsync(Spiel spiel, SimulationsErgebnis sim, CancellationToken ct)
    {
        var eingabe = new ErgebnisErfassenEingabe(
            sim.HeimToreRegulaer,
            sim.AuswaertsToreRegulaer,
            sim.EntscheidungArt,
            sim.HeimToreVerlaengerung,
            sim.AuswaertsToreVerlaengerung,
            sim.HeimElfmetertore,
            sim.AuswaertsElfmetertore,
            sim.HalbzeitHeimTore,
            sim.HalbzeitAuswaertsTore,
            sim.LosGewinnerHeim,
            MitChancendaten: true,
            Wiederholung: sim.Wiederholung);

        var dbEreignisse = sim.Ereignisse.Select(e => new SpielEreignis
        {
            SpielId      = spiel.Id,
            Minute          = e.Minute,
            Nachspielminute = e.Nachspielminute,
            EreignisArt  = e.Art,
            MannschaftId = e.IstHeim ? spiel.HeimMannschaftId : spiel.AuswaertsMannschaftId,
            Beschreibung = e.Beschreibung,
            Chancenart   = e.Chancenart,
            ImWiederholungsspiel = e.ImWiederholungsspiel
        }).ToList();

        await ergebnisService.ErgebnisSetzenAsync(
            spiel.Id, eingabe, ct, platzhalterAufloesen: false, ereignisse: dbEreignisse);
    }
}
