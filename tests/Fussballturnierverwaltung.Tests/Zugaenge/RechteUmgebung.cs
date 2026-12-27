using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Tests.Praesentation;
using Fussballturnierverwaltung.Web.Sitzung;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fussballturnierverwaltung.Tests.Zugaenge;

/// <summary>Zwei gleiche Turniere mit Gruppenphase, Halbfinale und Finale (#659), die Gruppenspiele schon erzeugt. Alle
/// Dienste arbeiten wie in der App, der Benutzer lässt sich wechseln.</summary>
internal sealed class RechteUmgebung : IDisposable
{
    public const int TURNIER = 1;
    public const int FREMDES_TURNIER = 2;

    private const int TEAMS = 8;
    private readonly SitzungsBenutzer _benutzer = ZugangsUmgebung.Als(Benutzer.Administrator);

    public ViewModelUmgebung Dienste { get; }

    private RechteUmgebung(bool zweitesNetz) => Dienste = new(d =>
    {
        d.AddSingleton<IAktuellerBenutzer>(_benutzer);
        if (zweitesNetz)
            d.ConfigureDbContext<TurnierverwaltungDbContext>(o =>
                o.AddInterceptors(new Turniersperre(_benutzer, NullLogger<Turniersperre>.Instance)));
    });

    /// <param name="zweitesNetz">Ohne zeigt ein Test, was die Dienste selbst abweisen.</param>
    public static async Task<RechteUmgebung> ErstellenAsync(bool zweitesNetz = false)
    {
        var umgebung = new RechteUmgebung(zweitesNetz);
        umgebung.Dienste.Vorbereiten(context => Anlegen(context, TURNIER, FREMDES_TURNIER));
        await SpielplaeneErzeugenAsync(umgebung.Dienste.Erzeugen<SpielplanService>(), TURNIER, FREMDES_TURNIER);
        umgebung.Dienste.Kontext.ChangeTracker.Clear();
        return umgebung;
    }

    public static void Anlegen(TurnierverwaltungDbContext context, params int[] turniere)
    {
        StammdatenAnlegen(context);
        foreach (int turnier in turniere) TurnierAnlegen(context, turnier);
    }

    public static async Task SpielplaeneErzeugenAsync(SpielplanService spielplan, params int[] turniere)
    {
        foreach (int turnier in turniere)
            await spielplan.GenerierenAusAuslosungAsync(Gruppenphase(turnier), Gruppeneinteilung());
    }

    public void AnmeldenAls(Benutzer benutzer) => _benutzer.Setzen(benutzer);

    public static int Gruppenphase(int turnier) => turnier * 10 + 1;
    public static int Halbfinale(int turnier) => turnier * 10 + 2;
    public static int Finale(int turnier) => turnier * 10 + 3;

    public Ziel Ziel(int turnier)
    {
        int gruppenphase = Gruppenphase(turnier);
        int spiel = Dienste.Kontext.Spiele.Where(s => s.TurnierRundeId == gruppenphase).Min(s => s.Id);
        return new(turnier, gruppenphase, spiel, turnier * 10, turnier * 10);
    }

    public void Dispose() => Dienste.Dispose();

    /// <summary>Je Gruppe (Paarungsnummer) ihre Teams, wie die App ein Auslosungsergebnis speichert.</summary>
    public static List<AuslosungsErgebnis> Gruppeneinteilung() =>
        [.. Enumerable.Range(1, TEAMS).Select(id => new AuslosungsErgebnis { PaarungsNummer = id % 2 + 1, HeimMannschaftId = id })];

    private static void StammdatenAnlegen(TurnierverwaltungDbContext context)
    {
        context.Add(new Verband { Id = 1, Name = "Verband", Kurzname = "V" });
        context.Add(new Land { Id = 1, Name = "Land", Kurzname = "L", FifaCode = "LAN", VerbandId = 1 });
        context.Add(new Regelwerk { Id = 1, Name = "Standard" });
        context.Add(new EntscheidungsVerfahren { RegelwerkId = 1, Reihenfolge = 1, VerfahrenArt = VerfahrenArt.Elfmeterschiessen });
        context.AddRange(Enumerable.Range(1, TEAMS).Select(id => new Mannschaft
        {
            Id = id, Name = $"Team {id}", Kurzname = $"T{id}", LandId = 1,
            OffensivRating = 60 + id, MittelfeldRating = 60 + id, DefensivRating = 60 + id, Heimstaerke = 75, Auswaertsstaerke = 65
        }));
    }

    private static void TurnierAnlegen(TurnierverwaltungDbContext context, int turnier)
    {
        context.Add(new TurnierInstanz { Id = turnier, Name = $"Turnier {turnier}", SaisonOderJahr = "2027", StandardRegelwerkId = 1 });
        context.AddRange(
            Runde(turnier, Gruppenphase(turnier), Rundenart.Gruppenphase, TEAMS, 4),
            Runde(turnier, Halbfinale(turnier), Rundenart.KoRunde, 4, 2),
            Runde(turnier, Finale(turnier), Rundenart.Finale, 2, 1));
        // Eine offene Auslosung mit einem Topf und eine abgeschlossene für das Halbfinale über Kreuz
        context.Add(new Auslosung
        {
            Id = turnier * 10, TurnierInstanzId = turnier, TurnierRundeId = Gruppenphase(turnier), Name = "Gruppen",
            Auslosungsart = Auslosungsart.NachToepfen, Lostoepfe = [new Lostopf { Id = turnier * 10, Name = "Topf 1", Reihenfolge = 1 }]
        });
        context.Add(new Auslosung
        {
            Id = turnier * 10 + 1, TurnierInstanzId = turnier, TurnierRundeId = Halbfinale(turnier), Name = "Halbfinale",
            Auslosungsart = Auslosungsart.Manuell, Status = AuslosungsStatus.Abgeschlossen,
            Ergebnisse =
            [
                new AuslosungsErgebnis { PaarungsNummer = 1, HeimPlatzhalterName = "1. Gruppe A", AuswaertsPlatzhalterName = "2. Gruppe B" },
                new AuslosungsErgebnis { PaarungsNummer = 2, HeimPlatzhalterName = "1. Gruppe B", AuswaertsPlatzhalterName = "2. Gruppe A" },
            ]
        });
    }

    private static TurnierRunde Runde(int turnier, int id, Rundenart art, int eingang, int ausgang) => new()
    {
        Id = id, TurnierInstanzId = turnier, Name = art.ToString(), Reihenfolge = id % 10, Rundenart = art,
        EingangsMannschaftsanzahl = eingang, AusgangsMannschaftsanzahl = ausgang, RegelwerkId = 1,
        GruppenAnzahl = art == Rundenart.Gruppenphase ? 2 : null
    };
}
