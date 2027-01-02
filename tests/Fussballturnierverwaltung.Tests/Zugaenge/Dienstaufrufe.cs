using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Application.ImportExport;
using Fussballturnierverwaltung.Application.Ranglisten;
using Fussballturnierverwaltung.Application.Ranglisten.Eingaben;
using Fussballturnierverwaltung.Application.Simulation;
using Fussballturnierverwaltung.Application.Spiele;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Application.Stammdaten;
using Fussballturnierverwaltung.Application.Stammdaten.Eingaben;
using Fussballturnierverwaltung.Application.Statistiken;
using Fussballturnierverwaltung.Application.Tabelle;
using Fussballturnierverwaltung.Application.Turnierbaum;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Application.Turniere.Eingaben;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Tests.Praesentation;

namespace Fussballturnierverwaltung.Tests.Zugaenge;

/// <summary>Womit ein Aufruf arbeitet: die Ids eines der beiden Turniere aus <see cref="RechteUmgebung"/>.</summary>
internal sealed record Ziel(int TurnierId, int RundeId, int SpielId, int AuslosungId, int TopfId);

/// <summary>Ein Aufruf einer Dienstmethode, die ein Recht verlangt.</summary>
internal sealed record Dienstaufruf(
    Type Dienst, string Methode, Berechtigung Berechtigung, bool OhneTurnier, Func<ViewModelUmgebung, Ziel, Task> Ausfuehren)
{
    public string Name => $"{Dienst.Name}.{Methode}";
}

/// <summary>Jede öffentliche Dienstmethode (#659 K2): entweder mit dem Recht, das sie verlangt, oder als lesend. Eine neue
/// Methode gehört in eine der beiden Listen, sonst schlägt <see cref="DienstrechteTests"/> an.</summary>
internal static class Dienstaufrufe
{
    // ── Mit Recht ──────────────────────────────────

    private static readonly Mannschaft _heim = Team("Heim"), _gast = Team("Gast");

    public static IReadOnlyList<Dienstaufruf> MitRecht { get; } =
    [
        // Stammdaten
        .. Verwaltung<LandService>(Berechtigung.StammdatenVerwalten,
            s => s.ErstellenAsync(new("Neuland", "NEU", "NEU", Kontinent.Europa, 1)),
            s => s.AktualisierenAsync(1, new("Neuland", "NEU", "NEU", Kontinent.Europa, 1)),
            s => s.LoeschenAsync(1)),
        .. Verwaltung<VerbandService>(Berechtigung.StammdatenVerwalten,
            s => s.ErstellenAsync(new("Neu", "N")), s => s.AktualisierenAsync(1, new("Neu", "N")), s => s.LoeschenAsync(1)),
        .. Verwaltung<MannschaftService>(Berechtigung.StammdatenVerwalten,
            s => s.ErstellenAsync(new("Neu", "N", Mannschaftsart.Verein, 1, 70, 70, 70, 75, 65)),
            s => s.AktualisierenAsync(1, new("Neu", "N", 1, 70, 70, 70, 75, 65)),
            s => s.LoeschenAsync(1)),
        .. Verwaltung<RegelwerkService>(Berechtigung.StammdatenVerwalten,
            s => s.ErstellenAsync(new("Neu", "", null, null, null, 3, 1, 0, [])),
            s => s.AktualisierenAsync(1, new("Neu", "", null, null, null, 3, 1, 0, [])),
            s => s.LoeschenAsync(1)),
        .. Verwaltung<RanglisteService>(Berechtigung.StammdatenVerwalten,
            s => s.ErstellenAsync(new RanglisteErstellenEingabe("Neu", new(2027, 1, 1), "", [])),
            s => s.AktualisierenAsync(1, new("Neu", new(2027, 1, 1), "", [])),
            s => s.LoeschenAsync(1)),
        OhneTurnier<RanglisteService>(nameof(RanglisteService.AlleAbrufenAsync), Berechtigung.StammdatenVerwalten,
            s => s.AlleAbrufenAsync()),
        OhneTurnier<RanglisteService>(nameof(RanglisteService.FindenNachIdAsync), Berechtigung.AuslosungDurchfuehren,
            s => s.FindenNachIdAsync(1)),
        OhneTurnier<MannschaftenCsvService>(nameof(MannschaftenCsvService.MannschaftenImportierenAsync), Berechtigung.StammdatenVerwalten,
            s => s.MannschaftenImportierenAsync(new MemoryStream())),
        OhneTurnier<MannschaftenCsvService>(nameof(MannschaftenCsvService.MannschaftenExportierenCsvAsync), Berechtigung.StammdatenVerwalten,
            s => s.MannschaftenExportierenCsvAsync(new MemoryStream())),

        OhneTurnier<AnmeldeprotokollService>(nameof(AnmeldeprotokollService.SeiteAbrufenAsync), Berechtigung.ProtokollAnsehen,
            s => s.SeiteAbrufenAsync()),

        // Turniere
        Im<TurnierInstanzService>(nameof(TurnierInstanzService.ErstellenAsync), Berechtigung.TurniereVerwalten,
            (s, _) => s.ErstellenAsync(new("Neu", "", "2027", TurnierKategorie.Weltmeisterschaft, null, null, null))),
        Im<TurnierInstanzService>(nameof(TurnierInstanzService.LoeschenAsync), Berechtigung.TurniereVerwalten,
            (s, z) => s.LoeschenAsync(z.TurnierId)),
        Im<TurnierKlonService>(nameof(TurnierKlonService.KlonenAsync), Berechtigung.TurniereVerwalten,
            (s, z) => s.KlonenAsync(z.TurnierId, "Klon", "2028", TurnierStatus.Geplant)),
        Im<TurnierInstanzService>(nameof(TurnierInstanzService.VollAktualisierenAsync), Berechtigung.TurniereBearbeiten,
            (s, z) => s.VollAktualisierenAsync(z.TurnierId, Turnierkopf(TurnierStatus.Geplant))),
        Im<TurnierInstanzService>(nameof(TurnierInstanzService.RundenUndUebergaengeErsetzenAsync), Berechtigung.TurniereBearbeiten,
            (s, z) => s.RundenUndUebergaengeErsetzenAsync(z.TurnierId, [], [])),
        Im<TurnierkopfSpeicherung>(nameof(TurnierkopfSpeicherung.SpeichernAsync), Berechtigung.TurniereBearbeiten,
            (s, z) => s.SpeichernAsync(z.TurnierId, Turnierkopf(TurnierStatus.Geplant), new([], [], null))),
        Im<LandesQuoteService>(nameof(LandesQuoteService.QuotenErsetzenAsync), Berechtigung.TurniereBearbeiten,
            (s, z) => s.QuotenErsetzenAsync(z.TurnierId, [])),
        Im<VerbandsQuoteService>(nameof(VerbandsQuoteService.QuotenErsetzenAsync), Berechtigung.TurniereBearbeiten,
            (s, z) => s.QuotenErsetzenAsync(z.TurnierId, [])),
        Im<TurnierExportService>(nameof(TurnierExportService.SpielplanExportierenCsvAsync), Berechtigung.TurniereExportieren,
            (s, z) => s.SpielplanExportierenCsvAsync(z.TurnierId, new MemoryStream())),
        Im<TurnierExportService>(nameof(TurnierExportService.TurnierExportierenJsonAsync), Berechtigung.TurniereExportieren,
            (s, z) => s.TurnierExportierenJsonAsync(z.TurnierId, new MemoryStream())),

        // Auslosung
        Im<AuslosungService>(nameof(AuslosungService.ErstellenAsync), Berechtigung.AuslosungDurchfuehren,
            (s, z) => s.ErstellenAsync(new(z.TurnierId, z.RundeId, "Neu", Auslosungsart.NachToepfen, false))),
        Im<AuslosungService>(nameof(AuslosungService.MannschaftZuLostopfHinzufuegenAsync), Berechtigung.AuslosungDurchfuehren,
            (s, z) => s.MannschaftZuLostopfHinzufuegenAsync(z.AuslosungId, z.TopfId, 1)),
        Im<AuslosungService>(nameof(AuslosungService.PlatzhalterZuLostopfHinzufuegenAsync), Berechtigung.AuslosungDurchfuehren,
            (s, z) => s.PlatzhalterZuLostopfHinzufuegenAsync(z.AuslosungId, z.TopfId, "1. Gruppe A")),
        Im<AuslosungService>(nameof(AuslosungService.EintragAusLostopfEntfernenAsync), Berechtigung.AuslosungDurchfuehren,
            (s, z) => s.EintragAusLostopfEntfernenAsync(z.AuslosungId, z.TopfId, 1)),
        Im<AuslosungService>(nameof(AuslosungService.LostopfLeerenAsync), Berechtigung.AuslosungDurchfuehren,
            (s, z) => s.LostopfLeerenAsync(z.AuslosungId, z.TopfId)),
        Im<AuslosungService>(nameof(AuslosungService.AlleToepfeZuruecksetzenAsync), Berechtigung.AuslosungDurchfuehren,
            (s, z) => s.AlleToepfeZuruecksetzenAsync(z.AuslosungId)),
        Im<AuslosungService>(nameof(AuslosungService.RegelHinzufuegenOderAktivierenAsync), Berechtigung.AuslosungDurchfuehren,
            (s, z) => s.RegelHinzufuegenOderAktivierenAsync(z.AuslosungId, Enum.GetValues<AuslosungsRegelArt>()[0], "")),
        Im<AuslosungService>(nameof(AuslosungService.RegelDeaktivierenAsync), Berechtigung.AuslosungDurchfuehren,
            (s, z) => s.RegelDeaktivierenAsync(z.AuslosungId, Enum.GetValues<AuslosungsRegelArt>()[0])),
        Im<AuslosungService>(nameof(AuslosungService.AusfuehrenAsync), Berechtigung.AuslosungDurchfuehren,
            (s, z) => s.AusfuehrenAsync(z.AuslosungId)),
        Im<AuslosungService>(nameof(AuslosungService.ZiehungStartenAsync), Berechtigung.AuslosungDurchfuehren,
            (s, z) => s.ZiehungStartenAsync(z.AuslosungId)),
        Im<AuslosungService>(nameof(AuslosungService.LostoepfeSynchronisierenAsync), Berechtigung.AuslosungDurchfuehren,
            (s, z) => s.LostoepfeSynchronisierenAsync(z.AuslosungId, 3)),
        Im<AuslosungService>(nameof(AuslosungService.BearbeitenAsync), Berechtigung.AuslosungDurchfuehren,
            (s, z) => s.BearbeitenAsync(z.AuslosungId, "Neu", Auslosungsart.NachToepfen, Gruppenposition.NachTopf)),
        Im<AuslosungService>(nameof(AuslosungService.ZuruecksetzenAsync), Berechtigung.AuslosungDurchfuehren,
            (s, z) => s.ZuruecksetzenAsync(z.AuslosungId)),
        Im<AuslosungService>(nameof(AuslosungService.LoeschenAsync), Berechtigung.AuslosungDurchfuehren,
            (s, z) => s.LoeschenAsync(z.AuslosungId)),
        Im<AuslosungService>(nameof(AuslosungService.ManuelleErgebnisseAbschliessenAsync), Berechtigung.AuslosungDurchfuehren,
            (s, z) => s.ManuelleErgebnisseAbschliessenAsync(z.AuslosungId, [new(1, null, 2, null)])),

        // Spielplan
        Im<SchweizerRundenfolge>(nameof(SchweizerRundenfolge.NaechsteRundeGenerierenAsync), Berechtigung.SpielplanErzeugen,
            (s, z) => s.NaechsteRundeGenerierenAsync(z.RundeId)),
        Im<PlatzhalterKaskadeService>(nameof(PlatzhalterKaskadeService.RundenSpielplanAusAuslosungErsetzenAsync), Berechtigung.SpielplanErzeugen,
            (s, z) => s.RundenSpielplanAusAuslosungErsetzenAsync(z.RundeId, [])),
        Im<PlatzhalterKaskadeService>(nameof(PlatzhalterKaskadeService.RundenSpielplanOhneKaskadeLoeschenAsync), Berechtigung.SpielplanErzeugen,
            (s, z) => s.RundenSpielplanOhneKaskadeLoeschenAsync(z.RundeId)),

        // Ergebnisse und was danach nachzieht
        Im<SpielErgebnisService>(nameof(SpielErgebnisService.ErgebnisErfassenAsync), Berechtigung.ErgebnisseEintragen,
            (s, z) => s.ErgebnisErfassenAsync(z.SpielId, new(2, 1, EntscheidungArt.RegulaereSpielzeit))),
        Im<PlatzhalterKaskadeService>(nameof(PlatzhalterKaskadeService.KaskadeAusloesenAsync), Berechtigung.ErgebnisseEintragen,
            (s, z) => s.KaskadeAusloesenAsync(z.TurnierId)),
        Im<FinaleAutomatik>(nameof(FinaleAutomatik.AbgleichenAsync), Berechtigung.ErgebnisseEintragen,
            (s, z) => s.AbgleichenAsync(z.TurnierId)),
        Im<EntscheidungsspielAutomatik>(nameof(EntscheidungsspielAutomatik.AbgleichenAsync), Berechtigung.ErgebnisseEintragen,
            (s, z) => s.AbgleichenAsync(z.TurnierId)),
        Im<SpielErgebnisService>(nameof(SpielErgebnisService.ErgebnisLoeschenAsync), Berechtigung.ErgebnisseLoeschen,
            (s, z) => s.ErgebnisLoeschenAsync(z.SpielId)),
        Im<SpielErgebnisService>(nameof(SpielErgebnisService.MehrereErgebnisseLoeschenAsync), Berechtigung.ErgebnisseLoeschen,
            (s, z) => s.MehrereErgebnisseLoeschenAsync([z.SpielId])),

        // Simulation
        Im<SimulationsService>(nameof(SimulationsService.SpielSimulierenAsync), Berechtigung.SimulationAusfuehren,
            (s, z) => s.SpielSimulierenAsync(z.SpielId)),
        Im<SimulationsService>(nameof(SimulationsService.SpieleSimulierenAsync), Berechtigung.SimulationAusfuehren,
            (s, z) => s.SpieleSimulierenAsync([z.SpielId])),
        Im<SimulationsService>(nameof(SimulationsService.SpieltageSimulierenAsync), Berechtigung.SimulationAusfuehren,
            (s, z) => s.SpieltageSimulierenAsync(z.RundeId, 1)),
        Im<SimulationsService>(nameof(SimulationsService.GruppeSimulierenAsync), Berechtigung.SimulationAusfuehren,
            (s, z) => s.GruppeSimulierenAsync(z.RundeId, [1])),
        Im<SimulationsService>(nameof(SimulationsService.SpieltagInGruppeSimulierenAsync), Berechtigung.SimulationAusfuehren,
            (s, z) => s.SpieltagInGruppeSimulierenAsync(z.RundeId, 1, [1])),
        Im<SimulationsService>(nameof(SimulationsService.RundenHaelfteSimulierenAsync), Berechtigung.SimulationAusfuehren,
            (s, z) => s.RundenHaelfteSimulierenAsync(z.RundeId, false)),
        Im<SimulationsService>(nameof(SimulationsService.RundeSimulierenAsync), Berechtigung.SimulationAusfuehren,
            (s, z) => s.RundeSimulierenAsync(z.RundeId)),
        Im<SimulationsService>(nameof(SimulationsService.TurnierSimulierenAsync), Berechtigung.SimulationAusfuehren,
            (s, z) => s.TurnierSimulierenAsync(z.TurnierId, SimulationsModus.AusfuehrlicheSimulation)),
        OhneTurnier<SimulationsService>(nameof(SimulationsService.EinzelspielSimulieren), Berechtigung.SimulationAusfuehren,
            s => Sofort(() => s.EinzelspielSimulieren(_heim, _gast, [], SimulationsModus.AusfuehrlicheSimulation))),
        OhneTurnier<SimulationsService>(nameof(SimulationsService.EinzelspielBisWiederholungSimulieren), Berechtigung.SimulationAusfuehren,
            s => Sofort(() => s.EinzelspielBisWiederholungSimulieren(_heim, _gast, [], SimulationsModus.AusfuehrlicheSimulation))),
        OhneTurnier<SimulationsService>(nameof(SimulationsService.RueckspielSimulieren), Berechtigung.SimulationAusfuehren,
            s => Sofort(() => s.RueckspielSimulieren(_heim, _gast, Hinspiel(), [], new Random(1)))),
        OhneTurnier<SimulationsService>(nameof(SimulationsService.RueckspielBisWiederholungSimulieren), Berechtigung.SimulationAusfuehren,
            s => Sofort(() => s.RueckspielBisWiederholungSimulieren(_heim, _gast, Hinspiel(), [], new Random(1)))),
    ];

    // ── Lesend ─────────────────────────────────────

    /// <summary>Lesen begrenzt der DbContext: Ein fremdes Turnier gilt dort als nicht vorhanden.</summary>
    public static IReadOnlyDictionary<Type, string[]> Lesend { get; } = new Dictionary<Type, string[]>
    {
        [typeof(LandService)] = ["AlleAbrufenAsync", "AlleAbrufenMitVerbandAsync", "FindenNachIdAsync", "LoeschSperreAsync"],
        [typeof(VerbandService)] = ["AlleAbrufenAsync", "LoeschSperreAsync"],
        [typeof(MannschaftService)] =
        [
            "AlleAbrufenAsync", "AlleAbrufenMitLandAsync", "AlleAlsAuswahlAbrufenAsync", "SuchenAsync", "AlleNachArtAbrufenAsync",
            "AlleNachTurnierfilterAsync", "FindenNachIdAsync"
        ],
        [typeof(ProtokollService)] = ["NamenAbrufenAsync"],
        [typeof(RegelwerkService)] = ["AlleAbrufenAsync", "FindenNachIdAsync", "AlleRankingRegelSetsAbrufenAsync"],
        [typeof(RanglisteService)] =
        [
            "MannschaftsRanglistenOhneEintraegeAbrufenAsync", "LaenderRanglistenOhneEintraegeAbrufenAsync",
            "LigazugehoerigkeitAbrufenAsync", "MeisterJeLandAbrufenAsync", "PlaetzeAbrufenAsync"
        ],
        [typeof(KoRegelwerkPruefung)] =
        [
            "RundenPruefenAsync", "RundePruefenAsync", "StandardPruefenAsync", "RegelwerkAenderungPruefenAsync", "SimulationPruefenAsync"
        ],
        [typeof(TurnierInstanzService)] = ["AlleAbrufenAsync", "FindenNachIdMitRundenAsync", "AuffrischenAsync", "VorlagenMusterAbrufenAsync"],
        [typeof(TurnierFortschrittService)] = ["FortschrittAbrufenAsync"],
        [typeof(TurnierausgangService)] = ["ErmittelnAsync"],
        [typeof(LandesQuoteService)] = ["AlleNachTurnierInstanzIdAsync"],
        [typeof(VerbandsQuoteService)] = ["AlleNachTurnierInstanzIdAsync"],
        [typeof(UebergangsregelService)] =
            ["AlleNachQuellRundeIdAsync", "AlleNachZielRundeIdAsync", "AlleNachTurnierInstanzIdAsync", "QualifikantenErmittelnAsync"],
        [typeof(KontingentvorgabeService)] = ["LadenAsync"],
        [typeof(AuslosungService)] = ["AlleNachInstanzAbrufenAsync", "FindenNachIdAsync", "FindenAbgeschlosseneNachRundeAsync"],
        [typeof(AuslosungsPruefung)] = ["PruefenAsync"],
        [typeof(QualifikantenAufloesung)] = ["AufloesenAsync"],
        [typeof(PlatzhalterAufloesung)] =
            ["VorschauAsync", "NameAufloesenAsync", "UebergangsregelPlatzAufloesenAsync", "UebergangsregelQualifikantenAsync"],
        [typeof(PlatzhalterKaskadeService)] = ["PlanenAsync"],
        [typeof(SpielplanVerlustVorschau)] = ["ErmittelnAsync"],
        [typeof(SpielplanService)] = ["SpielplanAbrufenAsync"],
        [typeof(TabellenZwischenspeicher)] =
        [
            "DurchlaufAsync", "Verwerfen", "RundenSpieleAsync", "LigaTabelleAsync", "GruppenTabellenAsync", "EnthaeltIgnoriertesSpielAsync"
        ],
        [typeof(TabellenService)] =
        [
            "ZonenErmittelnAsync", "TabelleBerechnenAsync", "LigaTabelleMitSicherheitBerechnenAsync", "GruppenTabellenBerechnenAsync",
            "UebergreifendeRangfolgeBerechnenAsync", "VerlaeufeBerechnenAsync", "PunktevortragLadenAsync",
            "EntscheidungsspielStaendeAsync", "EntscheidungsspielHinweiseAsync"
        ],
        [typeof(TabellenbedarfQuelle)] = ["AnlegenAsync"],
        [typeof(StatistikService)] = ["MannschaftsSpieleLadenAsync", "DirektvergleichAsync"],
        [typeof(SpielErgebnisService)] =
        [
            "AlleNachRundeAsync", "AlleNachMannschaftAsync", "MannschaftenNachInstanzAsync", "FindenNachIdAsync",
            "FindenNachIdMitEreignissenAsync"
        ],
        [typeof(BracketLeser)] = ["BracketLadenAsync"],
        [typeof(SimulationsService)] = ["LaeufeAbrufenAsync"],
        // Beim bloßen Öffnen einer Seite aufgerufen: tut ohne Recht nichts, statt es zu verlangen (eigener Test)
        [typeof(TurnierBaumService)] = ["AbrufenAsync", "NachSpielplanAenderungAktualisierenAsync"],
    };

    /// <summary>Dienste, deren eigene Tests jede Methode je Recht aufrufen, die Anmeldung selbst und ihr Protokoll, das ohne
    /// Recht schreibt (#846).</summary>
    public static IReadOnlyList<Type> EigeneTests { get; } =
        [typeof(BenutzerkontoService), typeof(TurnierzuordnungService), typeof(ZugangsAnmeldung), typeof(Rechtepruefung), typeof(AnmeldeProtokoll)];

    // ── Bausteine ──────────────────────────────────

    private static Mannschaft Team(string name) => new()
    {
        Name = name, OffensivRating = 70, MittelfeldRating = 70, DefensivRating = 70, Heimstaerke = 75, Auswaertsstaerke = 65
    };

    private static SimulationsErgebnis Hinspiel() =>
        SimulationsEngine.Simulieren(_heim, _gast, [], ausfuehrlich: true, new Random(1));

    public static TurnierInstanzVollAktualisierenEingabe Turnierkopf(TurnierStatus status) =>
        new("Geändert", "", "2027", TurnierKategorie.Weltmeisterschaft, null, null, null, status);

    private static Dienstaufruf Im<T>(string methode, Berechtigung berechtigung, Func<T, Ziel, Task> aufruf) where T : notnull =>
        new(typeof(T), methode, berechtigung, false, (umgebung, ziel) => aufruf(umgebung.Erzeugen<T>(), ziel));

    private static Dienstaufruf OhneTurnier<T>(string methode, Berechtigung berechtigung, Func<T, Task> aufruf) where T : notnull =>
        new(typeof(T), methode, berechtigung, true, (umgebung, _) => aufruf(umgebung.Erzeugen<T>()));

    private static Dienstaufruf[] Verwaltung<T>(
        Berechtigung berechtigung, Func<T, Task> erstellen, Func<T, Task> aktualisieren, Func<T, Task> loeschen) where T : notnull =>
    [
        OhneTurnier("ErstellenAsync", berechtigung, erstellen),
        OhneTurnier("AktualisierenAsync", berechtigung, aktualisieren),
        OhneTurnier("LoeschenAsync", berechtigung, loeschen),
    ];

    private static Task Sofort(Action aktion)
    {
        aktion();
        return Task.CompletedTask;
    }
}
