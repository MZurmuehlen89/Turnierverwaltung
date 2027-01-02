using FluentAssertions;
using Fussballturnierverwaltung.Application.Spiele;
using Fussballturnierverwaltung.Application.Spiele.Eingaben;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Fussballturnierverwaltung.Tests.Zugaenge;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using static Fussballturnierverwaltung.Tests.Spielplan.EntscheidungsspielLiga;

namespace Fussballturnierverwaltung.Tests.Spielplan;

/// <summary>#484: Entscheidungsspiele entstehen und entfallen mit dem Tabellenstand. Liga mit vier Teams, deren
/// Teams 1 und 2 punkt- und torgleich vorn liegen.</summary>
public class EntscheidungsspielAutomatikTests
{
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
    public async Task SpielortGeaendert_SetztDasOffeneSpielNeuAn()
    {
        using var ctx = Aufbauen(EntscheidungsspielFormat.Einzelspiel);
        var automatik = new SpielplanDienste(ctx).Entscheidungsspiele;
        await automatik.AbgleichenAsync(INSTANZ, Ct);

        ctx.Set<Entscheidungsspielregel>().Single().Spielort = EntscheidungsspielOrt.BesserPlatzierter;
        ctx.SaveChanges();
        await automatik.AbgleichenAsync(INSTANZ, Ct);

        Entscheidungsspiele(ctx).Should().ContainSingle().Which.NeutralerSpielort.Should().BeFalse();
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
}
