using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Ranglisten;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Kleine Datenbausteine für die ViewModel-Tests (#782): jeder Test setzt sich daraus zusammen, was er braucht,
/// statt auf einem Seed aufzubauen. Wiederverwendet wird, was <c>Spielplan/SpielplanTestdaten</c> schon kann, nur dort,
/// wo es ohne Umbau passt — die Bausteine hier legen über <see cref="ViewModelUmgebung.Vorbereiten"/> an.</summary>
internal static class ViewModelTestdaten
{
    public const string TURNIERNAME = "Testturnier";

    // ── Stammdaten ────────────────────────────────────────────────────────────

    /// <summary>Regelwerk mit einem Entscheidungsverfahren – tauglich für K.-o.-Runden (#624).</summary>
    public static Regelwerk RegelwerkMitVerfahren(TurnierverwaltungDbContext ctx, string name)
    {
        var regelwerk = new Regelwerk { Name = name };
        regelwerk.Entscheidungsverfahren.Add(new EntscheidungsVerfahren
            { Reihenfolge = 1, VerfahrenArt = VerfahrenArt.Elfmeterschiessen });
        ctx.Regelwerke.Add(regelwerk);
        return regelwerk;
    }

    /// <summary>Regelwerk ohne Entscheidungsverfahren – wie ein frisch angelegtes.</summary>
    public static Regelwerk RegelwerkOhneVerfahren(TurnierverwaltungDbContext ctx, string name)
    {
        var regelwerk = new Regelwerk { Name = name };
        ctx.Regelwerke.Add(regelwerk);
        return regelwerk;
    }

    /// <summary>Rangliste ohne Einträge; die Auswahl im Rundenformular lädt nur Kopf und Art.</summary>
    public static Rangliste RanglisteAnlegen(TurnierverwaltungDbContext ctx, string name, RanglistenArt art)
    {
        var rangliste = new Rangliste { Name = name, Datum = new DateOnly(2026, 1, 1), Art = art };
        ctx.Ranglisten.Add(rangliste);
        return rangliste;
    }

    /// <summary>Turnier ohne Runden, bearbeitbar (Status Geplant), mit Standardregelwerk.</summary>
    public static TurnierInstanz Turnier(TurnierverwaltungDbContext ctx, Regelwerk? standardRegelwerk = null, string name = TURNIERNAME)
    {
        var turnier = new TurnierInstanz
        {
            Name = name, SaisonOderJahr = "2027", Status = TurnierStatus.Geplant, StandardRegelwerk = standardRegelwerk
        };
        ctx.TurnierInstanzen.Add(turnier);
        return turnier;
    }

    /// <summary>Eine Turniervorlage mit zwei Runden und einer Regel von der ersten in die zweite (Quelle A des
    /// Übergangsvorschlags, #167).</summary>
    public static void Vorlage(
        TurnierverwaltungDbContext ctx, string name, (Rundenart Art, int Eingang, int Ausgang) erste,
        (Rundenart Art, int Eingang, int Ausgang) zweite, (int Von, int Bis) plaetze)
    {
        var vorlage = new TurnierInstanz { Name = name, SaisonOderJahr = "2027", Status = TurnierStatus.Vorlage };
        var quelle = Runde(vorlage, 1, name: "Erste", erste);
        var ziel = Runde(vorlage, 2, name: "Zweite", zweite);
        ctx.TurnierInstanzen.Add(vorlage);
        ctx.Uebergangsregeln.Add(new Uebergangsregel
            { QuellRunde = quelle, ZielRunde = ziel, PlatzierungVon = plaetze.Von, PlatzierungBis = plaetze.Bis });
    }

    private static TurnierRunde Runde(TurnierInstanz turnier, int reihenfolge, string name, (Rundenart Art, int Eingang, int Ausgang) form)
    {
        var runde = new TurnierRunde
        {
            Name = name, Reihenfolge = reihenfolge, Rundenart = form.Art,
            EingangsMannschaftsanzahl = form.Eingang, AusgangsMannschaftsanzahl = form.Ausgang
        };
        turnier.Runden.Add(runde);
        return runde;
    }

    // ── Vorbelegtes Turnier (Gruppenphase → Halbfinale) ───────────────────────

    public const string GRUPPENPHASE = "Gruppenphase";
    public const string HALBFINALE = "Halbfinale";

    /// <summary>Die Halbfinal-Paarungen über Kreuz (Heim, Auswärts, Heim, Auswärts), wie im GUI-HandTurnier.</summary>
    public static IReadOnlyList<string> KreuzPaarungen { get; } = ["1. Gruppe A", "2. Gruppe B", "1. Gruppe B", "2. Gruppe A"];

    /// <summary>Turnier aus zwei Vierergruppen und Halbfinale mit fest vorgegebener Paarung. Die Gruppen sind von Hand
    /// ausgelost (Spielplan steht), die Vorbelegung des Halbfinales ist offen.</summary>
    public static async Task<TurnierInstanz> VorbelegbaresTurnierAsync(ViewModelUmgebung umgebung)
    {
        umgebung.Vorbereiten(VorbelegbaresTurnierAnlegen);

        var instanz = umgebung.Kontext.TurnierInstanzen.Single(i => i.Name == TURNIERNAME);
        await GruppenAuslosenAsync(umgebung.Kontext, umgebung.Erzeugen<AuslosungService>(), instanz);
        return instanz;
    }

    /// <summary>Die Daten von <see cref="VorbelegbaresTurnierAsync"/> ohne Auslosung; auch die Komponententests nutzen sie.</summary>
    public static void VorbelegbaresTurnierAnlegen(TurnierverwaltungDbContext ctx)
    {
        var verband = new Verband { Name = "Verband", Kurzname = "V" };
        var land = new Land { Name = "Land", Kurzname = "L", FifaCode = "LAN", Verband = verband };
        var mannschaften = Enumerable.Range(1, 8).Select(i => new Mannschaft { Name = $"Team {i}", Land = land }).ToList();
        ctx.Mannschaften.AddRange(mannschaften);

        var turnier = Turnier(ctx, RegelwerkMitVerfahren(ctx, "Standard"));
        var gruppen = Runde(turnier, 1, GRUPPENPHASE, (Rundenart.Gruppenphase, 8, 4));
        gruppen.GruppenAnzahl = 2;
        var halbfinale = Runde(turnier, 2, HALBFINALE, (Rundenart.KoRunde, 4, 2));
        halbfinale.PaarungFestVorgegeben = true;
        halbfinale.EingangUeberUebergangsregeln = true;
        ctx.Uebergangsregeln.AddRange(Enumerable.Range(1, 2).Select(g => new Uebergangsregel
            { QuellRunde = gruppen, ZielRunde = halbfinale, GruppeIndex = g, PlatzierungVon = 1, PlatzierungBis = 2 }));
    }

    /// <summary>Lost die Gruppen von Hand aus: danach steht der Spielplan der Gruppenphase.</summary>
    public static Task GruppenAuslosenAsync(TurnierverwaltungDbContext ctx, AuslosungService service, TurnierInstanz instanz)
    {
        var teams = ctx.Mannschaften.OrderBy(m => m.Id).ToList();
        return ManuellAuslosenAsync(ctx, service, instanz, GRUPPENPHASE,
            [.. teams.Select((m, i) => ManuellePaarungEingabe.FuerGruppenplatz(i / 4 + 1, m.Id, m.Name))]);
    }

    /// <summary>Schließt die Vorbelegung des Halbfinales von <see cref="VorbelegbaresTurnierAsync"/> über Kreuz ab.</summary>
    public static Task VorbelegungAbschliessenAsync(ViewModelUmgebung umgebung, TurnierInstanz instanz) =>
        VorbelegungAbschliessenAsync(umgebung.Kontext, umgebung.Erzeugen<AuslosungService>(), instanz);

    public static Task VorbelegungAbschliessenAsync(TurnierverwaltungDbContext ctx, AuslosungService service, TurnierInstanz instanz) =>
        ManuellAuslosenAsync(ctx, service, instanz, HALBFINALE,
        [
            ManuellePaarungEingabe.FuerPaarung(1, (null, KreuzPaarungen[0]), (null, KreuzPaarungen[1])),
            ManuellePaarungEingabe.FuerPaarung(2, (null, KreuzPaarungen[2]), (null, KreuzPaarungen[3]))
        ]);

    private static async Task ManuellAuslosenAsync(
        TurnierverwaltungDbContext ctx, AuslosungService service, TurnierInstanz instanz, string rundenname,
        List<ManuellePaarungEingabe> paarungen)
    {
        var runde = ctx.TurnierRunden.Single(r => r.Name == rundenname);
        var auslosung = await service.ErstellenAsync(new AuslosungErstellenEingabe(
            instanz.Id, runde.Id, runde.Name, Auslosungsart.Manuell, IstAutomatisch: false));
        await service.ManuelleErgebnisseAbschliessenAsync(auslosung.Id, paarungen);
    }

    // ── Rundenseite ───────────────────────────────────────────────────────────

    /// <summary>Legt ein Turnier an (<paramref name="vorbereiten"/> darf vorher weitere Daten anlegen, es bekommt den
    /// Kontext und liefert das Standardregelwerk) und öffnet dafür das <see cref="RundenViewModel"/>.</summary>
    public static async Task<RundenViewModel> RundenOeffnenAsync(
        ViewModelUmgebung umgebung, Func<TurnierverwaltungDbContext, Regelwerk?>? vorbereiten = null)
    {
        umgebung.Vorbereiten(ctx => Turnier(ctx, vorbereiten?.Invoke(ctx) ?? RegelwerkMitVerfahren(ctx, "Standard")));
        var viewModel = umgebung.Erzeugen<RundenViewModel>();
        await viewModel.InstanzSetzenAsync(umgebung.Kontext.TurnierInstanzen.Single(i => i.Name == TURNIERNAME));
        return viewModel;
    }

    /// <summary>Wie „Neue Runde“ und das Ausfüllen des Formulars an der Oberfläche; die neue Runde bleibt gewählt.</summary>
#pragma warning disable S107 // Testbaustein: die Parameter sind die Felder des Rundenformulars, Aufrufe benennen sie
    public static RundeZeile RundeAnlegen(
        RundenViewModel viewModel, string name, Rundenart art, int eingang, int ausgang, int? gruppen = null)
#pragma warning restore S107
    {
        viewModel.NeueRundeCommand.Execute(null);
        var formular = viewModel.Formular;
        formular.Name = name;
        formular.Rundenart = art;
        formular.EingangsMannschaftsanzahl = eingang;
        formular.AusgangsMannschaftsanzahl = ausgang;
        formular.GruppenAnzahl = gruppen;
        return viewModel.AusgewaehlteRunde!;
    }

    /// <summary>Eine eingehende Regel mit den Zeilen „je Gruppe (ab 1) die Plätze von–bis“ (<paramref name="gruppen"/> = 0: eine
    /// Zeile ohne Gruppe, wie bei einer Liga als Quelle).</summary>
#pragma warning disable S107 // Testbaustein: Quelle, Ziel und die Felder der Regelzeile, Aufrufe benennen sie
    public static UebergangsregelBlock RegelAnlegen(
        RundenViewModel viewModel, RundeZeile quelle, RundeZeile ziel, int gruppen, int platzVon, int platzBis)
#pragma warning restore S107
    {
        var zeilen = gruppen == 0
            ? [new UebergangsregelZeile { PlatzierungVon = platzVon, PlatzierungBis = platzBis }]
            : Enumerable.Range(0, gruppen)
                .Select(g => new UebergangsregelZeile { GruppeIndex = g + 1, PlatzierungVon = platzVon, PlatzierungBis = platzBis })
                .ToList();
        var block = UebergangsregelBlock.AusBestehendenZeilenErstellen(quelle, ziel, zeilen);
        viewModel.UebergangHinzufuegen(block);
        return block;
    }
}
