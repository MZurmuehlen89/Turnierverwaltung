using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Tests.Spielplan;

/// <summary>#484: Liga mit vier Teams, alles gespielt, deren Teams 1 und 2 punkt- und torgleich vorn liegen.</summary>
internal static class EntscheidungsspielLiga
{
    public const int INSTANZ = 1;
    public const int RUNDE = 1;

    public static TurnierverwaltungDbContext Aufbauen(
        EntscheidungsspielFormat format, EntscheidungsspielOrt ort = EntscheidungsspielOrt.Neutral, bool mitKriterium = true,
        bool remisErlaubt = false, params VerfahrenArt[] verfahren)
    {
        var ctx = new TurnierverwaltungDbContext(new DbContextOptionsBuilder<TurnierverwaltungDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);
        Anlegen(ctx, format, ort, mitKriterium, remisErlaubt, verfahren);
        ctx.SaveChanges();
        return ctx;
    }

#pragma warning disable S107 // Testdaten-Helfer: Aufrufer setzen nur einzelne der benannten optionalen Parameter
    public static void Anlegen(
        TurnierverwaltungDbContext ctx, EntscheidungsspielFormat format,
        EntscheidungsspielOrt ort = EntscheidungsspielOrt.Neutral, bool mitKriterium = true, bool remisErlaubt = false,
        params VerfahrenArt[] verfahren)
#pragma warning restore S107
    {
        ctx.Regelwerke.Add(new Regelwerk
        {
            Id = 1, Name = "Liga", RankingRegelSet = Regelset(format, ort, mitKriterium, remisErlaubt),
            Entscheidungsverfahren = [.. verfahren.Select((art, i) => new EntscheidungsVerfahren { Reihenfolge = i + 1, VerfahrenArt = art })],
            PunkteRegeln = { new PunkteRegel { PunkteFuerSieg = 3, PunkteFuerUnentschieden = 1 } }
        });
        ctx.TurnierInstanzen.Add(new TurnierInstanz { Id = INSTANZ, Name = "Test", StandardRegelwerkId = 1 });
        ctx.TurnierRunden.Add(new TurnierRunde
        {
            Id = RUNDE, TurnierInstanzId = INSTANZ, Name = "Liga", Rundenart = Rundenart.Liga, Reihenfolge = 1
        });
        ctx.Laender.Add(new Land { Id = 1, Name = "Land", FifaCode = "LND" });
        ctx.Mannschaften.AddRange(Enumerable.Range(1, 4)
            .Select(id => new Mannschaft
            {
                Id = id, Name = $"Team {id}", Kurzname = $"T{id}", LandId = 1,
                OffensivRating = 70, MittelfeldRating = 70, DefensivRating = 70
            }));

        // Alle Paarungen einmal: 1 und 2 je 7 Punkte und 2:0 Tore, 3 und 4 je 1 Punkt
        (int Heim, int Auswaerts, int HeimTore)[] ergebnisse =
            [(1, 2, 0), (1, 3, 1), (1, 4, 1), (2, 3, 1), (2, 4, 1), (3, 4, 0)];
        for (int i = 0; i < ergebnisse.Length; i++)
        {
            var (heim, auswaerts, heimTore) = ergebnisse[i];
            ctx.Spiele.Add(new Spiel
            {
                Id = i + 1, TurnierInstanzId = INSTANZ, TurnierRundeId = RUNDE, Spielnummer = i + 1, Spieltag = 1,
                HeimMannschaftId = heim, AuswaertsMannschaftId = auswaerts, Status = SpielStatus.Abgeschlossen,
                Ergebnis = new SpielErgebnis
                {
                    HeimToreRegulaer = heimTore,
                    EntscheidungArt = EntscheidungArt.RegulaereSpielzeit,
                    SiegerMannschaftId = heimTore > 0 ? heim : null
                }
            });
        }
    }

    private static RankingRegelSet Regelset(
        EntscheidungsspielFormat format, EntscheidungsspielOrt ort, bool mitKriterium, bool remisErlaubt)
    {
        RankingRegelArt[] arten = mitKriterium
            ? [RankingRegelArt.Punkte, RankingRegelArt.Tordifferenz, RankingRegelArt.Entscheidungsspiel, RankingRegelArt.Losentscheid]
            : [RankingRegelArt.Punkte, RankingRegelArt.Tordifferenz, RankingRegelArt.Losentscheid];
        return new RankingRegelSet
        {
            Name = "Test",
            Eintraege = [.. arten.Select((art, i) => new RankingRegelSetEintrag
            {
                Reihenfolge = i + 1,
                RankingRegel = new RankingRegel
                {
                    Regelart = art,
                    Sortierrichtung = art == RankingRegelArt.Losentscheid ? Sortierrichtung.Aufsteigend : Sortierrichtung.Absteigend
                }
            })],
            Entscheidungsspielregeln =
                {
                new Entscheidungsspielregel
                    { Anlass = EntscheidungsspielAnlass.Titel, Format = format, Spielort = ort, RemisErlaubt = remisErlaubt }
            }
        };
    }

    public static List<Spiel> Entscheidungsspiele(TurnierverwaltungDbContext ctx) =>
        [.. ctx.Spiele.Include(s => s.Ergebnis).Where(s => s.EntscheidetPlatz != null).OrderBy(s => s.Spielnummer)];

    public static void ErgebnisSetzen(TurnierverwaltungDbContext ctx, int spielId, int heimTore, int auswaertsTore)
    {
        var spiel = ctx.Spiele.Single(s => s.Id == spielId);
        spiel.Status = SpielStatus.Abgeschlossen;
        spiel.Ergebnis = new SpielErgebnis
        {
            HeimToreRegulaer = heimTore, AuswaertsToreRegulaer = auswaertsTore,
            EntscheidungArt = EntscheidungArt.RegulaereSpielzeit,
            SiegerMannschaftId = heimTore > auswaertsTore ? spiel.HeimMannschaftId : spiel.AuswaertsMannschaftId
        };
        ctx.SaveChanges();
    }

    public static void ToreAendern(TurnierverwaltungDbContext ctx, int spielId, int heimTore, int auswaertsTore)
    {
        var spiel = ctx.Spiele.Include(s => s.Ergebnis).Single(s => s.Id == spielId);
        spiel.Ergebnis!.HeimToreRegulaer = heimTore;
        spiel.Ergebnis.AuswaertsToreRegulaer = auswaertsTore;
        spiel.Ergebnis.SiegerMannschaftId = heimTore > auswaertsTore ? spiel.HeimMannschaftId
            : auswaertsTore > heimTore ? spiel.AuswaertsMannschaftId : null;
        ctx.SaveChanges();
    }
}
