using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Ranglisten;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turnierbaum;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>Ein kleines Turnier, in dem jede Beziehung vorkommt, die beim Zurücknehmen und Löschen zählt — für die
/// Rücknahme-Tests mit InMemory (#739) und die Lösch-Tests mit PostgreSQL (#740).</summary>
internal static class RuecknahmeTestdaten
{
    public const int INSTANZ = 1;
    public const int AUSLOSUNG = 1;
    public const int REGELWERK = 1;
    public const int RANGLISTE = 1;
    public const int BAUM = 1;

    public static async Task AnlegenAsync(TurnierverwaltungDbContext context)
    {
        StammdatenAnlegen(context);
        TurnierAnlegen(context);
        await context.SaveChangesAsync();
        await TurnierbaumAnlegenAsync(context);
    }

    private static void StammdatenAnlegen(TurnierverwaltungDbContext context)
    {
        for (int i = 1; i <= 3; i++)
            context.Add(new Mannschaft
            {
                Id = i, Name = $"FC {i}", Kurzname = $"FC{i}",
                Land = new Land
                {
                    Id = i, Name = $"Land {i}", Kurzname = $"L{i}", FifaCode = $"L{i}",
                    Verband = new Verband { Id = i, Name = $"Verband {i}", Kurzname = $"V{i}" },
                },
            });
        context.Add(new Regelwerk
        {
            Id = REGELWERK, Name = "Standard", PunkteRegeln = [new PunkteRegel { PunkteFuerSieg = 3 }],
            Entscheidungsverfahren = [new EntscheidungsVerfahren { Reihenfolge = 1, VerfahrenArt = VerfahrenArt.Elfmeterschiessen }],
        });
        context.Add(new Rangliste
        {
            Id = RANGLISTE, Name = "Rangliste",
            Eintraege = [new RanglistenEintrag { MannschaftId = 1, Rang = 1 }, new RanglistenEintrag { MannschaftId = 2, Rang = 2 }],
        });
        // Ein Verweis, den das Löschen der Rangliste löst.
        context.ChangeTracker.Entries<Verband>().Single(e => e.Entity.Id == 1).Entity.VereinsRanglisteId = RANGLISTE;
    }

    private static void TurnierAnlegen(TurnierverwaltungDbContext context)
    {
        context.Add(new TurnierInstanz
        {
            Id = INSTANZ, Name = "Test", SaisonOderJahr = "2026", StandardRegelwerkId = REGELWERK,
            VerbandsQuoten = [new VerbandsQuote { VerbandId = 1, Anzahl = 1 }, new VerbandsQuote { VerbandId = 2, Anzahl = 2 }],
            LandesQuoten = [new LandesQuote { LandId = 1, Anzahl = 1 }, new LandesQuote { LandId = 2, Anzahl = 2 }],
            Gastgeber = [new TurnierGastgeber { MannschaftId = 1 }],
            Titelverteidiger = [new TurnierTitelverteidiger { MannschaftId = 1 }],
        });
        context.Add(new Benutzerkonto { Id = 1, Name = "Anna" });
        context.Add(new Turnierzuordnung { BenutzerkontoId = 1, TurnierInstanzId = INSTANZ });
        for (int i = 1; i <= 3; i++)
            context.Add(new TurnierRunde
            {
                Id = i, TurnierInstanzId = INSTANZ, Name = $"Runde {i}", Reihenfolge = i, Rundenart = Rundenart.KoRunde, RegelwerkId = REGELWERK,
                StandardRanglisteId = RANGLISTE,
                TabellenBereiche = [new TabellenBereich { PlatzVon = 1, PlatzBis = 1 }, new TabellenBereich { PlatzVon = 2, PlatzBis = 2 }],
            });
        context.AddRange(
            new Uebergangsregel { QuellRundeId = 1, ZielRundeId = 2, PlatzierungVon = 1, PlatzierungBis = 1 },
            new Uebergangsregel { QuellRundeId = 2, ZielRundeId = 3, PlatzierungVon = 2, PlatzierungBis = 2 });
        context.AddRange(
            new Spiel
            {
                Id = 1, TurnierInstanzId = INSTANZ, TurnierRundeId = 1, Spielnummer = 1, HeimMannschaftId = 1, AuswaertsMannschaftId = 2,
                Status = SpielStatus.Abgeschlossen, Ergebnis = new SpielErgebnis { HeimToreRegulaer = 1, SiegerMannschaftId = 1 },
                Ereignisse = [new SpielEreignis { Minute = 10, MannschaftId = 1 }, new SpielEreignis { Minute = 20, MannschaftId = 2 }],
            },
            new Spiel { Id = 2, TurnierInstanzId = INSTANZ, TurnierRundeId = 2, Spielnummer = 2, HeimMannschaftId = 1, HeimQuellSpielId = 1 });
        context.Add(new Auslosung
        {
            Id = AUSLOSUNG, Name = "Auslosung", TurnierInstanzId = INSTANZ, TurnierRundeId = 1, Status = AuslosungsStatus.Abgeschlossen,
            Ergebnisse = [new AuslosungsErgebnis { PaarungsNummer = 1, HeimMannschaftId = 1, AuswaertsMannschaftId = 2 }],
        });
    }

    /// <summary>Zweistufig wie in der App, weil die Fremdschlüssel zwischen Eltern- und Kindknoten in beide Richtungen zeigen.</summary>
    private static async Task TurnierbaumAnlegenAsync(TurnierverwaltungDbContext context)
    {
        var baum = new TurnierBaum { Id = BAUM, TurnierInstanzId = INSTANZ };
        var wurzel = new TurnierBaumKnoten { TurnierBaum = baum, Runde = 2, SpielId = 2 };
        var kind = new TurnierBaumKnoten { TurnierBaum = baum, Runde = 1, SpielId = 1 };
        context.AddRange(baum, wurzel, kind);
        await context.SaveChangesAsync();
        baum.WurzelKnotenId = wurzel.Id;
        wurzel.LinkerKindKnotenId = kind.Id;
        kind.ElternKnotenId = wurzel.Id;
        await context.SaveChangesAsync();
    }
}
