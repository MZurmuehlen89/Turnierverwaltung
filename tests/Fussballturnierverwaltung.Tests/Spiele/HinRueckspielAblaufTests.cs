using FluentAssertions;
using Fussballturnierverwaltung.Application.Spiele.Eingaben;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Tests.Simulation;
using Fussballturnierverwaltung.Tests.Spielplan;
using Microsoft.EntityFrameworkCore;
using static Fussballturnierverwaltung.Tests.Spielplan.SpielplanTestdaten;

namespace Fussballturnierverwaltung.Tests.Spiele;

/// <summary>Halbfinale mit Hin- und Rückspiel und Auswärtstorregel bis ins Finale (#775, Hebel 4 aus #732) — der
/// Fachteil des GUI-Tests <c>AuswaertstorUndElfmeterTests</c>: Ergebnisse von Hand über den Ergebnis-Dienst
/// eingetragen (eine Simulation träfe die beiden Grenzfälle nur zufällig). Paarung 1 steht insgesamt gleich, ein Team
/// hat mehr Auswärtstore; in Paarung 2 sind auch die Auswärtstore gleich, nach torloser Verlängerung entscheidet das
/// Elfmeterschießen.</summary>
public class HinRueckspielAblaufTests
{
    private const int HALBFINALE = 1, FINALE = 2;

    private static void HalbfinaleMitRueckspielAnlegen(TurnierverwaltungDbContext ctx)
    {
        GrundSetupAnlegen(ctx, out _, out _, hfMitRueckspiel: true);
        ctx.TurnierRunden.Single(r => r.Id == HALBFINALE).AuswaertstorRegelAktiv = true;
        // Paarung 1: Team A – Team B (Spiele 1, 2), Paarung 2: Team C – Team D (Spiele 3, 4)
        PaarungAnlegen(ctx, hinId: 1, heim: 1, gast: 2);
        PaarungAnlegen(ctx, hinId: 3, heim: 3, gast: 4);
        // Das Finale steht auf den Platzhaltern der beiden Halbfinal-Paarungen
        ctx.Spiele.Add(new Spiel
        {
            Id = 10, TurnierInstanzId = 1, TurnierRundeId = FINALE, Spielnummer = 1,
            HeimPlatzhalterName = "Sieger Halbfinale 1", AuswaertsPlatzhalterName = "Sieger Halbfinale 2",
            Status = SpielStatus.Geplant
        });
        ctx.SaveChanges();
    }

    private static void PaarungAnlegen(TurnierverwaltungDbContext ctx, int hinId, int heim, int gast)
    {
        ctx.Spiele.Add(new Spiel
        {
            Id = hinId, TurnierInstanzId = 1, TurnierRundeId = HALBFINALE, Spielnummer = hinId, Spieltag = 1,
            HeimMannschaftId = heim, AuswaertsMannschaftId = gast, Status = SpielStatus.Geplant
        });
        ctx.Spiele.Add(new Spiel
        {
            Id = hinId + 1, TurnierInstanzId = 1, TurnierRundeId = HALBFINALE, Spielnummer = hinId + 1, Spieltag = 2,
            HeimMannschaftId = gast, AuswaertsMannschaftId = heim, Status = SpielStatus.Geplant,
            IstRueckspiel = true, HinspielId = hinId
        });
    }

    [Fact]
    public async Task HinUndRueckspiel_AuswaertstoreUndElfmeterschiessenEntscheiden_UndBestimmenDasFinale()
    {
        await using var ctx = SimulationsDienste.NeuerContext();
        HalbfinaleMitRueckspielAnlegen(ctx);
        var ergebnisse = SimulationsDienste.ErgebnisService(ctx);
        var regulaer = EntscheidungArt.RegulaereSpielzeit;

        // Paarung 1: gesamt 2:2, auswärts erzielt: Hinspiel-Gast B 1, Rückspiel-Gast A 0 → B kommt weiter
        await ergebnisse.ErgebnisErfassenAsync(1, new ErgebnisErfassenEingabe(2, 1, regulaer));
        await ergebnisse.ErgebnisErfassenAsync(2, new ErgebnisErfassenEingabe(1, 0, regulaer));
        // Paarung 2: gesamt 1:1, auswärts je 0 → Verlängerung ohne Tor, Elfmeterschießen 3:4 aus Sicht des
        // Rückspiel-Gastgebers D: C (Rückspiel-Gast) kommt weiter
        await ergebnisse.ErgebnisErfassenAsync(3, new ErgebnisErfassenEingabe(1, 0, regulaer));
        await ergebnisse.ErgebnisErfassenAsync(4, new ErgebnisErfassenEingabe(
            1, 0, EntscheidungArt.Elfmeterschiessen, HeimToreVerlaengerung: 0, AuswaertsToreVerlaengerung: 0,
            HeimElfmetertore: 3, AuswaertsElfmetertore: 4));

        var rueckspiel1 = await ctx.SpielErgebnisse.AsNoTracking().SingleAsync(e => e.SpielId == 2);
        rueckspiel1.EntscheidungArt.Should().Be(EntscheidungArt.Auswaertstorregel);
        rueckspiel1.SiegerMannschaftId.Should().Be(2, "Team B hat im Hinspiel auswärts getroffen, Team A im Rückspiel nicht");
        var rueckspiel2 = await ctx.SpielErgebnisse.AsNoTracking().SingleAsync(e => e.SpielId == 4);
        rueckspiel2.EntscheidungArt.Should().Be(EntscheidungArt.Elfmeterschiessen);
        (rueckspiel2.HeimElfmetertore, rueckspiel2.AuswaertsElfmetertore).Should().Be((3, 4));
        rueckspiel2.SiegerMannschaftId.Should().Be(3, "Team C gewinnt das Elfmeterschießen 4:3");

        var finale = ctx.Spiele.AsNoTracking().Single(s => s.TurnierRundeId == FINALE);
        new[] { finale.HeimMannschaftId, finale.AuswaertsMannschaftId }.Should().BeEquivalentTo(new int?[] { 2, 3 },
            "ins Finale kommen der Sieger nach Auswärtstoren und der Sieger im Elfmeterschießen");
    }
}
