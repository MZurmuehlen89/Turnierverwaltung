using FluentAssertions;
using Fussballturnierverwaltung.Application.Spiele;
using Fussballturnierverwaltung.Application.Spiele.Eingaben;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Tests.Simulation;
using Fussballturnierverwaltung.Tests.Spielplan;
using Fussballturnierverwaltung.Tests.Zufall;
using static Fussballturnierverwaltung.Tests.Spielplan.EntscheidungsspielLiga;

namespace Fussballturnierverwaltung.Tests.Spiele;

/// <summary>#484: Ergebnisse eines Entscheidungsspiels – Sieger, Hin- und Rückspiel, Remis und Simulation.</summary>
public class EntscheidungsspielErgebnisTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Einzelspiel_RemisOhneVerfahrenseingabe_WirdAbgelehnt_MitElfmeternHatEsEinenSieger()
    {
        using var ctx = await MitSpielenAsync(EntscheidungsspielFormat.Einzelspiel, verfahren: VerfahrenArt.Elfmeterschiessen);
        var spiel = Entscheidungsspiele(ctx)[0];
        var service = SimulationsDienste.ErgebnisService(ctx);

        var ohne = () => service.ErgebnisErfassenAsync(spiel.Id, Regulaer(1, 1), Ct);
        await ohne.Should().ThrowAsync<ValidationException>();

        await service.ErgebnisErfassenAsync(spiel.Id,
            new ErgebnisErfassenEingabe(1, 1, EntscheidungArt.Elfmeterschiessen, HeimElfmetertore: 3, AuswaertsElfmetertore: 4), Ct);

        Entscheidungsspiele(ctx)[0].Ergebnis!.SiegerMannschaftId.Should().Be(spiel.AuswaertsMannschaftId);
    }

    [Fact]
    public async Task HinUndRueckspiel_HinspielDarfRemisEnden_GesamtgleichstandOhneAuswaertstorregel()
    {
        using var ctx = await MitSpielenAsync(EntscheidungsspielFormat.HinUndRueckspiel, verfahren: VerfahrenArt.Elfmeterschiessen);
        // Auch wenn die Runde die Regel hat, gilt sie für Entscheidungsspiele nicht
        ctx.TurnierRunden.Single().AuswaertstorRegelAktiv = true;
        ctx.SaveChanges();
        var (hin, rueck) = (Entscheidungsspiele(ctx)[0].Id, Entscheidungsspiele(ctx)[1].Id);
        var service = SimulationsDienste.ErgebnisService(ctx);

        await service.ErgebnisErfassenAsync(hin, Regulaer(2, 1), Ct);
        // 2:2 gesamt; nach Auswärtstorregel wäre das Heimteam des Rückspiels weiter
        var remis = () => service.ErgebnisErfassenAsync(rueck, Regulaer(1, 0), Ct);
        await remis.Should().ThrowAsync<ValidationException>();

        await service.ErgebnisErfassenAsync(rueck,
            new ErgebnisErfassenEingabe(1, 0, EntscheidungArt.Elfmeterschiessen, HeimElfmetertore: 2, AuswaertsElfmetertore: 4), Ct);

        var spiel = Entscheidungsspiele(ctx)[1];
        spiel.Ergebnis!.SiegerMannschaftId.Should().Be(spiel.AuswaertsMannschaftId);
    }

    [Fact]
    public async Task HinspielUeberschrieben_SetztDasRueckspielZurueck()
    {
        using var ctx = await MitSpielenAsync(EntscheidungsspielFormat.HinUndRueckspiel, verfahren: VerfahrenArt.Elfmeterschiessen);
        var (hin, rueck) = (Entscheidungsspiele(ctx)[0].Id, Entscheidungsspiele(ctx)[1].Id);
        var service = SimulationsDienste.ErgebnisService(ctx);
        await service.ErgebnisErfassenAsync(hin, Regulaer(0, 0), Ct);
        await service.ErgebnisErfassenAsync(rueck, Regulaer(1, 0), Ct);

        await service.ErgebnisErfassenAsync(hin, Regulaer(3, 0), Ct);

        var spiele = Entscheidungsspiele(ctx);
        spiele.Should().HaveCount(2);
        spiele[1].Ergebnis.Should().BeNull();
    }

    [Fact]
    public async Task RemisErlaubt_NachVerlaengerungBleibtDasSpielOhneSieger_UndErhalten()
    {
        using var ctx = await MitSpielenAsync(
            EntscheidungsspielFormat.Einzelspiel, remisErlaubt: true, verfahren: VerfahrenArt.VerlaengerungKlassisch);
        var spiel = Entscheidungsspiele(ctx)[0];
        spiel.EntscheidungsRemisErlaubt.Should().BeTrue();

        await SimulationsDienste.ErgebnisService(ctx).ErgebnisErfassenAsync(spiel.Id,
            new ErgebnisErfassenEingabe(1, 1, EntscheidungArt.Verlaengerung, 0, 0), Ct);

        var danach = Entscheidungsspiele(ctx).Should().ContainSingle().Subject;
        danach.Ergebnis!.SiegerMannschaftId.Should().BeNull();
    }

    [Fact]
    public async Task Simulation_Einzelspiel_HatImmerEinenSieger()
    {
        using var ctx = await MitSpielenAsync(EntscheidungsspielFormat.Einzelspiel, verfahren: VerfahrenArt.Elfmeterschiessen);

        var ergebnisse = await VierzigMalSimulierenAsync(ctx);

        ergebnisse.Should().OnlyContain(e => e.SiegerMannschaftId != null);
        ergebnisse.Should().Contain(e => e.EntscheidungArt == EntscheidungArt.Elfmeterschiessen);
    }

    [Fact]
    public async Task Simulation_RemisErlaubt_KeinElfmeterschiessen()
    {
        using var ctx = await MitSpielenAsync(
            EntscheidungsspielFormat.Einzelspiel, remisErlaubt: true,
            VerfahrenArt.VerlaengerungKlassisch, VerfahrenArt.Elfmeterschiessen);

        var ergebnisse = await VierzigMalSimulierenAsync(ctx);

        ergebnisse.Should().NotContain(e => e.EntscheidungArt == EntscheidungArt.Elfmeterschiessen);
        ergebnisse.Should().Contain(e => e.SiegerMannschaftId == null);
    }

    [Fact]
    public async Task RundeSimulieren_SpieltDasEntstandeneEntscheidungsspielMit()
    {
        using var ctx = await MitOffenemLetztenSpielAsync();

        int simuliert = await SimulationsDienste.Service(ctx, TestZufall.Folge()).RundeSimulierenAsync(RUNDE, ct: Ct);

        var spiele = Entscheidungsspiele(ctx);
        spiele.Should().OnlyContain(s => s.Ergebnis != null);
        simuliert.Should().Be(1 + spiele.Count);
    }

    [Fact]
    public async Task EinzelnesSpielSimulieren_LegtDasEntscheidungsspielNurAn()
    {
        using var ctx = await MitOffenemLetztenSpielAsync();

        await SimulationsDienste.Service(ctx, TestZufall.Folge()).SpielSimulierenAsync(6, ct: Ct);

        Entscheidungsspiele(ctx).Should().OnlyContain(s => s.Ergebnis == null);
    }

    [Fact]
    public void RegelwerkOhneVerfahren_IstNurZulaessig_WennDasSpielRemisEndenDarf()
    {
        var regelset = new RankingRegelSet
        {
            Name = "Serie A",
            Eintraege = [new() { RankingRegel = new RankingRegel { Regelart = RankingRegelArt.Entscheidungsspiel } }],
            Entscheidungsspielregeln = [new Entscheidungsspielregel()]
        };

        KoRegelwerk.EntscheidungsspielFehler(regelset, verfahrenAnzahl: 0).Should().Contain("Serie A");
        KoRegelwerk.EntscheidungsspielFehler(regelset, verfahrenAnzahl: 1).Should().BeNull();
        regelset.Entscheidungsspielregeln.Single().RemisErlaubt = true;
        KoRegelwerk.EntscheidungsspielFehler(regelset, verfahrenAnzahl: 0).Should().BeNull();
    }

    // ── Aufbau ─────────────────────────────────────────────────────────────

    private static async Task<TurnierverwaltungDbContext> MitSpielenAsync(
        EntscheidungsspielFormat format, bool remisErlaubt = false, params VerfahrenArt[] verfahren)
    {
        var ctx = Aufbauen(format, remisErlaubt: remisErlaubt, verfahren: verfahren);
        await new SpielplanDienste(ctx).Entscheidungsspiele.AbgleichenAsync(INSTANZ, Ct);
        return ctx;
    }

    /// <summary>Das letzte Spiel (3 gegen 4) offen: erst sein Ergebnis macht den Gleichstand oben amtlich.</summary>
    private static async Task<TurnierverwaltungDbContext> MitOffenemLetztenSpielAsync()
    {
        var ctx = Aufbauen(EntscheidungsspielFormat.Einzelspiel, verfahren: VerfahrenArt.Elfmeterschiessen);
        var letztes = ctx.Spiele.Single(s => s.Id == 6);
        letztes.Status = SpielStatus.Geplant;
        ctx.SpielErgebnisse.Remove(ctx.SpielErgebnisse.Single(e => e.SpielId == 6));
        await ctx.SaveChangesAsync(Ct);
        return ctx;
    }

    private static ErgebnisErfassenEingabe Regulaer(int heim, int auswaerts) =>
        new(heim, auswaerts, EntscheidungArt.RegulaereSpielzeit);

    private static async Task<List<SpielErgebnis>> VierzigMalSimulierenAsync(TurnierverwaltungDbContext ctx)
    {
        var service = SimulationsDienste.Service(ctx, TestZufall.Folge());
        var spielId = Entscheidungsspiele(ctx)[0].Id;
        var ergebnisse = new List<SpielErgebnis>();
        for (int i = 0; i < 40; i++)
        {
            await service.SpielSimulierenAsync(spielId, ct: Ct, ueberschreiben: true);
            var e = Entscheidungsspiele(ctx)[0].Ergebnis!;
            ergebnisse.Add(new SpielErgebnis { SiegerMannschaftId = e.SiegerMannschaftId, EntscheidungArt = e.EntscheidungArt });
        }
        return ergebnisse;
    }
}
