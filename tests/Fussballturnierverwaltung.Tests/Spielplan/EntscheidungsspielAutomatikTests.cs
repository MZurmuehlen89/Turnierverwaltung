using FluentAssertions;
using Fussballturnierverwaltung.Application.Spiele;
using Fussballturnierverwaltung.Application.Spiele.Eingaben;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Fussballturnierverwaltung.Tests.Zugaenge;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fussballturnierverwaltung.Tests.Spielplan;

/// <summary>#484: Entscheidungsspiele entstehen und entfallen mit dem Tabellenstand. Liga mit vier Teams, deren
/// Teams 1 und 2 punkt- und torgleich vorn liegen.</summary>
public class EntscheidungsspielAutomatikTests
{
    private const int INSTANZ = 1;
    private const int RUNDE = 1;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task GleichstandAnDerTitelgrenze_LegtEinSpielHintenAn_UndNurEinmal()
    {
        using var ctx = Aufbauen(EntscheidungsspielFormat.Einzelspiel);
        var automatik = new SpielplanDienste(ctx).Entscheidungsspiele;

        await automatik.AbgleichenAsync(INSTANZ, Ct);
        await automatik.AbgleichenAsync(INSTANZ, Ct);

        var spiel = Entscheidungsspiele(ctx).Should().ContainSingle().Subject;
        spiel.EntscheidetPlatz.Should().Be(1);
        spiel.Spielnummer.Should().Be(7);
        spiel.Spieltag.Should().BeNull();
        spiel.NeutralerSpielort.Should().BeTrue();
        new[] { spiel.HeimMannschaftId, spiel.AuswaertsMannschaftId }.Should().BeEquivalentTo(new int?[] { 1, 2 });
    }

    [Fact]
    public async Task HinUndRueckspiel_ErstBeimSchlechterenDannBeimBesserPlatzierten()
    {
        using var ctx = Aufbauen(EntscheidungsspielFormat.HinUndRueckspiel, EntscheidungsspielOrt.BesserPlatzierter);

        await new SpielplanDienste(ctx).Entscheidungsspiele.AbgleichenAsync(INSTANZ, Ct);

        var spiele = Entscheidungsspiele(ctx);
        spiele.Should().HaveCount(2);
        var (hin, rueck) = (spiele[0], spiele[1]);
        hin.IstEntscheidungsHinspiel.Should().BeTrue();
        hin.NeutralerSpielort.Should().BeFalse();
        rueck.IstRueckspiel.Should().BeTrue();
        rueck.HinspielId.Should().Be(hin.Id);
        rueck.HeimMannschaftId.Should().Be(hin.AuswaertsMannschaftId);
    }

    [Fact]
    public async Task NichtAllesGespielt_LegtNichtsAn()
    {
        using var ctx = Aufbauen(EntscheidungsspielFormat.Einzelspiel);
        ctx.SpielErgebnisse.Remove(ctx.SpielErgebnisse.Single(e => e.SpielId == 6));
        ctx.SaveChanges();

        await new SpielplanDienste(ctx).Entscheidungsspiele.AbgleichenAsync(INSTANZ, Ct);

        Entscheidungsspiele(ctx).Should().BeEmpty();
    }

    [Fact]
    public async Task RegelsetOhneKriterium_LegtNichtsAn()
    {
        using var ctx = Aufbauen(EntscheidungsspielFormat.Einzelspiel, mitKriterium: false);

        await new SpielplanDienste(ctx).Entscheidungsspiele.AbgleichenAsync(INSTANZ, Ct);

        Entscheidungsspiele(ctx).Should().BeEmpty();
    }

    [Fact]
    public async Task ErgebnisGeaendert_KeinGleichstandMehr_EntferntDasSpielSamtErgebnis()
    {
        using var ctx = Aufbauen(EntscheidungsspielFormat.Einzelspiel);
        var automatik = new SpielplanDienste(ctx).Entscheidungsspiele;
        await automatik.AbgleichenAsync(INSTANZ, Ct);
        ErgebnisSetzen(ctx, Entscheidungsspiele(ctx)[0].Id, 2, 0);

        ToreAendern(ctx, spielId: 2, heimTore: 3, auswaertsTore: 0);
        await automatik.AbgleichenAsync(INSTANZ, Ct);

        Entscheidungsspiele(ctx).Should().BeEmpty();
        ctx.SpielErgebnisse.Should().HaveCount(6);
    }

    [Fact]
    public async Task GleichePaarungNachAenderung_BehaeltDasErgebnis()
    {
        using var ctx = Aufbauen(EntscheidungsspielFormat.Einzelspiel);
        var automatik = new SpielplanDienste(ctx).Entscheidungsspiele;
        await automatik.AbgleichenAsync(INSTANZ, Ct);
        var spielId = Entscheidungsspiele(ctx)[0].Id;
        ErgebnisSetzen(ctx, spielId, 2, 0);

        ToreAendern(ctx, spielId: 6, heimTore: 1, auswaertsTore: 1);
        await automatik.AbgleichenAsync(INSTANZ, Ct);

        var spiel = Entscheidungsspiele(ctx).Should().ContainSingle().Subject;
        spiel.Id.Should().Be(spielId);
        spiel.Ergebnis.Should().NotBeNull();
    }

    [Fact]
    public async Task KaskadeNachGeloeschtemErgebnis_EntferntDasSpiel()
    {
        using var ctx = Aufbauen(EntscheidungsspielFormat.HinUndRueckspiel);
        var dienste = new SpielplanDienste(ctx);
        await dienste.Kaskade.KaskadeAusloesenAsync(INSTANZ, Ct);
        Entscheidungsspiele(ctx).Should().HaveCount(2);

        ctx.SpielErgebnisse.Remove(ctx.SpielErgebnisse.Single(e => e.SpielId == 6));
        ctx.SaveChanges();
        await dienste.Kaskade.KaskadeAusloesenAsync(INSTANZ, Ct);

        Entscheidungsspiele(ctx).Should().BeEmpty();
    }

    [Fact]
    public async Task LetztesErgebnisErfasst_LegtDasSpielAn()
    {
        using var ctx = Aufbauen(EntscheidungsspielFormat.Einzelspiel);
        ctx.SpielErgebnisse.Remove(ctx.SpielErgebnisse.Single(e => e.SpielId == 6));
        ctx.SaveChanges();
        var dienste = new SpielplanDienste(ctx);
        var service = new SpielErgebnisService(
            new SpielRepository(ctx), new SpielErgebnisValidator(), dienste.Aufloesung, dienste.Kaskade,
            TestRechte.Host(), new Ablaufsperre(ctx), dienste.Entscheidungsspiele,
            NullLogger<SpielErgebnisService>.Instance);

        await service.ErgebnisErfassenAsync(6, new ErgebnisErfassenEingabe(0, 0, EntscheidungArt.RegulaereSpielzeit), Ct);

        Entscheidungsspiele(ctx).Should().ContainSingle();
    }

    [Fact]
    public async Task Vorschau_NenntDasEntfallendeSpiel()
    {
        using var ctx = Aufbauen(EntscheidungsspielFormat.Einzelspiel);
        var dienste = new SpielplanDienste(ctx);
        await dienste.Entscheidungsspiele.AbgleichenAsync(INSTANZ, Ct);
        ErgebnisSetzen(ctx, Entscheidungsspiele(ctx)[0].Id, 2, 0);

        var plan = await dienste.Kaskade.PlanenAsync(INSTANZ, new HashSet<int> { 6 }, Ct);

        plan.Schritte.Should().ContainSingle().Which.Should().BeOfType<KaskadenEntscheidungsspielSchritt>()
            .Which.HatteErgebnis.Should().BeTrue();
        plan.Hinweis().Should().Be("\n\nDas Entscheidungsspiel um Platz 1 (Liga) entfällt samt Ergebnis.");
        Entscheidungsspiele(ctx).Should().ContainSingle("die Vorschau ändert nichts");
    }

    [Fact]
    public async Task Vorschau_NurDasEntscheidungsErgebnisGeloescht_DasSpielBleibt()
    {
        using var ctx = Aufbauen(EntscheidungsspielFormat.Einzelspiel);
        var dienste = new SpielplanDienste(ctx);
        await dienste.Entscheidungsspiele.AbgleichenAsync(INSTANZ, Ct);
        var spielId = Entscheidungsspiele(ctx)[0].Id;
        ErgebnisSetzen(ctx, spielId, 2, 0);

        var plan = await dienste.Kaskade.PlanenAsync(INSTANZ, new HashSet<int> { spielId }, Ct);

        plan.HatAuswirkungen.Should().BeFalse();
        plan.Hinweis().Should().BeEmpty();
    }

    // ── Aufbau ─────────────────────────────────────────────────────────────

    private static TurnierverwaltungDbContext Aufbauen(
        EntscheidungsspielFormat format, EntscheidungsspielOrt ort = EntscheidungsspielOrt.Neutral, bool mitKriterium = true)
    {
        var ctx = new TurnierverwaltungDbContext(new DbContextOptionsBuilder<TurnierverwaltungDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);
        ctx.Regelwerke.Add(new Regelwerk
        {
            Id = 1, Name = "Liga", RankingRegelSet = Regelset(format, ort, mitKriterium),
            PunkteRegeln = { new PunkteRegel { PunkteFuerSieg = 3, PunkteFuerUnentschieden = 1 } }
        });
        ctx.TurnierInstanzen.Add(new TurnierInstanz { Id = INSTANZ, Name = "Test", StandardRegelwerkId = 1 });
        ctx.TurnierRunden.Add(new TurnierRunde
        {
            Id = RUNDE, TurnierInstanzId = INSTANZ, Name = "Liga", Rundenart = Rundenart.Liga, Reihenfolge = 1
        });
        ctx.Laender.Add(new Land { Id = 1, Name = "Land", FifaCode = "LND" });
        ctx.Mannschaften.AddRange(Enumerable.Range(1, 4)
            .Select(id => new Mannschaft { Id = id, Name = $"Team {id}", Kurzname = $"T{id}", LandId = 1 }));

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
        ctx.SaveChanges();
        return ctx;
    }

    private static RankingRegelSet Regelset(EntscheidungsspielFormat format, EntscheidungsspielOrt ort, bool mitKriterium)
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
                { new Entscheidungsspielregel { Anlass = EntscheidungsspielAnlass.Titel, Format = format, Spielort = ort } }
        };
    }

    private static List<Spiel> Entscheidungsspiele(TurnierverwaltungDbContext ctx) =>
        [.. ctx.Spiele.Include(s => s.Ergebnis).Where(s => s.EntscheidetPlatz != null).OrderBy(s => s.Spielnummer)];

    private static void ErgebnisSetzen(TurnierverwaltungDbContext ctx, int spielId, int heimTore, int auswaertsTore)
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

    private static void ToreAendern(TurnierverwaltungDbContext ctx, int spielId, int heimTore, int auswaertsTore)
    {
        var spiel = ctx.Spiele.Include(s => s.Ergebnis).Single(s => s.Id == spielId);
        spiel.Ergebnis!.HeimToreRegulaer = heimTore;
        spiel.Ergebnis.AuswaertsToreRegulaer = auswaertsTore;
        spiel.Ergebnis.SiegerMannschaftId = heimTore > auswaertsTore ? spiel.HeimMannschaftId
            : auswaertsTore > heimTore ? spiel.AuswaertsMannschaftId : null;
        ctx.SaveChanges();
    }
}
