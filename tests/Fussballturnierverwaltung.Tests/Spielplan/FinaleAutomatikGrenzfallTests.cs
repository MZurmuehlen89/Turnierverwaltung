using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Microsoft.EntityFrameworkCore;
using static Fussballturnierverwaltung.Tests.Spielplan.SpielplanTestdaten;

namespace Fussballturnierverwaltung.Tests.Spielplan;

/// <summary>Grenzfälle der <see cref="Fussballturnierverwaltung.Application.Spielplan.FinaleAutomatik"/>, die das
/// Mutation Testing (#541) als ungeprüft gezeigt hat (#616): genau zwei Teilnehmer, Vorrunde nach Reihenfolge,
/// noch nicht entschiedene Vorrunde, bereits passendes Spiel.</summary>
public class FinaleAutomatikGrenzfallTests
{
    private static (int? Heim, int? Auswaerts) Paarung(TurnierverwaltungDbContext ctx, int rundeId)
    {
        var spiel = ctx.Spiele.AsNoTracking().Single(s => s.TurnierRundeId == rundeId);
        return (spiel.HeimMannschaftId, spiel.AuswaertsMannschaftId);
    }

    // ── Bestehendes Spiel ──────────────────────────────────────────────────

    [Fact]
    public async Task Abgleichen_BestehendesSpielPasstSchon_BleibtUnveraendert()
    {
        await using var ctx = NeuerContext();
        GrundSetupAnlegen(ctx, out int hfRundeId, out int finaleRundeId);
        HalbfinalSpielAnlegen(ctx, 1, hfRundeId, heimId: 1, auswaertsId: 2, siegerMannschaftId: 1);
        HalbfinalSpielAnlegen(ctx, 2, hfRundeId, heimId: 3, auswaertsId: 4, siegerMannschaftId: 3);
        ctx.Spiele.Add(new Spiel
        {
            Id = 99, TurnierInstanzId = 1, TurnierRundeId = finaleRundeId, Spielnummer = 1,
            HeimMannschaftId = 3, AuswaertsMannschaftId = 1, Status = SpielStatus.Geplant
        });
        ctx.SaveChanges();

        await new SpielplanDienste(ctx).Finale.AbgleichenAsync(1);

        var spiele = ctx.Spiele.AsNoTracking().Where(s => s.TurnierRundeId == finaleRundeId).ToList();
        spiele.Should().ContainSingle().Which.Id.Should().Be(99, "ein passendes Spiel wird weder gelöscht noch neu angelegt");
    }

    // ── Teilnehmer aus Übergangsregeln: genau zwei, in der Reihenfolge der Plätze ─

    [Fact]
    public async Task Abgleichen_RegelMitSiegerUndVerlierer_SiegerIstHeim()
    {
        await using var ctx = NeuerContext();
        ZweiKoZweigeSetupAnlegen(ctx, out int zweig1Id, out _, out int zielRundeId);
        ctx.Uebergangsregeln.RemoveRange(ctx.Uebergangsregeln);
        ctx.Uebergangsregeln.Add(new Uebergangsregel
            { QuellRundeId = zweig1Id, ZielRundeId = zielRundeId, GruppeIndex = 1, PlatzierungVon = 1, PlatzierungBis = 2 });
        KoSpielAnlegen(ctx, 1, zweig1Id, heimId: 1, auswaertsId: 2, siegerMannschaftId: 2);

        await new SpielplanDienste(ctx).Finale.AbgleichenAsync(1);

        Paarung(ctx, zielRundeId).Should().Be((2, 1), "Platz 1 (Sieger Team B) vor Platz 2 (Verlierer Team A)");
    }

    [Fact]
    public async Task Abgleichen_RegelLiefertNurEinenQualifikanten_GeneriertNicht()
    {
        await using var ctx = NeuerContext();
        ZweiKoZweigeSetupAnlegen(ctx, out int zweig1Id, out int zweig2Id, out int zielRundeId);
        ctx.Uebergangsregeln.RemoveRange(ctx.Uebergangsregeln.Where(r => r.QuellRundeId == zweig2Id));
        KoSpielAnlegen(ctx, 1, zweig1Id, heimId: 1, auswaertsId: 2, siegerMannschaftId: 1);

        await new SpielplanDienste(ctx).Finale.AbgleichenAsync(1);

        ctx.Spiele.Where(s => s.TurnierRundeId == zielRundeId).Should().BeEmpty("zwei Teilnehmer sind Pflicht");
    }

    [Fact]
    public async Task Abgleichen_RegelLiefertDreiQualifikanten_GeneriertNicht()
    {
        await using var ctx = NeuerContext();
        ZweiKoZweigeSetupAnlegen(ctx, out int zweig1Id, out int zweig2Id, out int zielRundeId);
        // Zweig 1 liefert Sieger und Verlierer, Zweig 2 den Sieger: drei Teilnehmer für ein Spiel.
        ctx.Uebergangsregeln.First(r => r.QuellRundeId == zweig1Id).PlatzierungBis = 2;
        KoSpielAnlegen(ctx, 1, zweig1Id, heimId: 1, auswaertsId: 2, siegerMannschaftId: 1);
        KoSpielAnlegen(ctx, 2, zweig2Id, heimId: 3, auswaertsId: 4, siegerMannschaftId: 3);

        await new SpielplanDienste(ctx).Finale.AbgleichenAsync(1);

        ctx.Spiele.Where(s => s.TurnierRundeId == zielRundeId).Should().BeEmpty();
    }

    [Fact]
    public async Task Abgleichen_RegelPlatzNochOffen_GeneriertNichtUndWirftNicht()
    {
        // Gruppe A–B–C: A schlägt B und C, B–C ist noch offen → Platz 1 steht fest, Platz 2 nicht.
        await using var ctx = NeuerContext();
        ZweiKoZweigeSetupAnlegen(ctx, out _, out _, out int zielRundeId);
        ctx.Uebergangsregeln.RemoveRange(ctx.Uebergangsregeln);
        ctx.TurnierRunden.Add(new TurnierRunde
        {
            Id = 10, TurnierInstanzId = 1, Name = "Gruppenphase", Reihenfolge = 1, Rundenart = Rundenart.Gruppenphase,
            EingangsMannschaftsanzahl = 3, AusgangsMannschaftsanzahl = 2, RegelwerkId = 1, GruppenAnzahl = 1
        });
        ctx.PunkteRegeln.Add(new Domain.Entitaeten.Regelwerke.PunkteRegel
            { Id = 1, RegelwerkId = 1, PunkteFuerSieg = 3, PunkteFuerUnentschieden = 1, PunkteFuerNiederlage = 0 });
        ctx.Uebergangsregeln.Add(new Uebergangsregel
            { QuellRundeId = 10, ZielRundeId = zielRundeId, GruppeIndex = 1, PlatzierungVon = 1, PlatzierungBis = 2 });
        KoSpielAnlegen(ctx, 1, 10, heimId: 1, auswaertsId: 2, siegerMannschaftId: 1);
        ctx.Spiele.Single(s => s.Id == 1).GruppenNummer = 1;
        KoSpielAnlegen(ctx, 2, 10, heimId: 1, auswaertsId: 3, siegerMannschaftId: 1);
        ctx.Spiele.Single(s => s.Id == 2).GruppenNummer = 1;
        ctx.Spiele.Add(new Spiel
        {
            Id = 3, TurnierInstanzId = 1, TurnierRundeId = 10, Spielnummer = 3, GruppenNummer = 1,
            HeimMannschaftId = 2, AuswaertsMannschaftId = 3, Status = SpielStatus.Geplant
        });
        ctx.SaveChanges();

        var abgleichen = () => new SpielplanDienste(ctx).Finale.AbgleichenAsync(1);

        await abgleichen.Should().NotThrowAsync();
        ctx.Spiele.Where(s => s.TurnierRundeId == zielRundeId).Should().BeEmpty();
    }

    // ── Vorrunden-Heuristik ohne Übergangsregeln ────────────────────────────

    [Fact]
    public async Task Abgleichen_Heuristik_NimmtDieNaechstgelegeneVorrunde()
    {
        await using var ctx = NeuerContext();
        GrundSetupAnlegen(ctx, out int hfRundeId, out int finaleRundeId);
        // Eine ältere Vorrunde mit offenem Ausgang liegt vor dem Halbfinale (Reihenfolge 1).
        ctx.TurnierRunden.Single(r => r.Id == hfRundeId).Reihenfolge = 2;
        ctx.TurnierRunden.Single(r => r.Id == finaleRundeId).Reihenfolge = 3;
        ctx.TurnierRunden.Add(new TurnierRunde
        {
            Id = 3, TurnierInstanzId = 1, Name = "Frühes Halbfinale", Reihenfolge = 1, Rundenart = Rundenart.KoRunde,
            EingangsMannschaftsanzahl = 4, AusgangsMannschaftsanzahl = 2, RegelwerkId = 1
        });
        ctx.Spiele.AddRange(
            new Spiel { Id = 5, TurnierInstanzId = 1, TurnierRundeId = 3, Spielnummer = 5, HeimMannschaftId = 1, AuswaertsMannschaftId = 2, Status = SpielStatus.Geplant },
            new Spiel { Id = 6, TurnierInstanzId = 1, TurnierRundeId = 3, Spielnummer = 6, HeimMannschaftId = 3, AuswaertsMannschaftId = 4, Status = SpielStatus.Geplant });
        ctx.SaveChanges();
        HalbfinalSpielAnlegen(ctx, 1, hfRundeId, heimId: 1, auswaertsId: 2, siegerMannschaftId: 2);
        HalbfinalSpielAnlegen(ctx, 2, hfRundeId, heimId: 3, auswaertsId: 4, siegerMannschaftId: 4);

        await new SpielplanDienste(ctx).Finale.AbgleichenAsync(1);

        Paarung(ctx, finaleRundeId).Should().Be((2, 4), "maßgeblich ist das Halbfinale direkt vor dem Finale");
    }

    [Fact]
    public async Task Abgleichen_Heuristik_UeberspringtRundenAndererArtZwischenVorrundeUndZiel()
    {
        await using var ctx = NeuerContext();
        GrundSetupAnlegen(ctx, out int hfRundeId, out int finaleRundeId);
        ctx.TurnierRunden.Single(r => r.Id == finaleRundeId).Reihenfolge = 3;
        ctx.TurnierRunden.Add(new TurnierRunde
        {
            Id = 3, TurnierInstanzId = 1, Name = "Zwischenrunde", Reihenfolge = 2, Rundenart = Rundenart.Gruppenphase,
            EingangsMannschaftsanzahl = 4, AusgangsMannschaftsanzahl = 2, RegelwerkId = 1, GruppenAnzahl = 2
        });
        HalbfinalSpielAnlegen(ctx, 1, hfRundeId, heimId: 1, auswaertsId: 2, siegerMannschaftId: 1);
        HalbfinalSpielAnlegen(ctx, 2, hfRundeId, heimId: 3, auswaertsId: 4, siegerMannschaftId: 3);

        await new SpielplanDienste(ctx).Finale.AbgleichenAsync(1);

        Paarung(ctx, finaleRundeId).Should().Be((1, 3));
    }

    [Fact]
    public async Task Abgleichen_Heuristik_ZielrundeSelbstIstKeineVorrunde()
    {
        // Eine K.-o.-Zielrunde mit zwei Eingangs- und zwei Ausgangsteams darf sich nicht selbst als Vorrunde nehmen.
        await using var ctx = NeuerContext();
        GrundSetupAnlegen(ctx, out int hfRundeId, out int finaleRundeId);
        var ziel = ctx.TurnierRunden.Single(r => r.Id == finaleRundeId);
        ziel.Rundenart = Rundenart.KoRunde;
        ziel.AusgangsMannschaftsanzahl = 2;
        HalbfinalSpielAnlegen(ctx, 1, hfRundeId, heimId: 1, auswaertsId: 2, siegerMannschaftId: 1);
        HalbfinalSpielAnlegen(ctx, 2, hfRundeId, heimId: 3, auswaertsId: 4, siegerMannschaftId: 3);

        await new SpielplanDienste(ctx).Finale.AbgleichenAsync(1);

        Paarung(ctx, finaleRundeId).Should().Be((1, 3));
    }

    [Fact]
    public async Task Abgleichen_Heuristik_SiegerDerPaarungMitKleinererSpielnummerIstHeim()
    {
        await using var ctx = NeuerContext();
        GrundSetupAnlegen(ctx, out int hfRundeId, out int finaleRundeId);
        HalbfinalSpielAnlegen(ctx, 1, hfRundeId, heimId: 1, auswaertsId: 2, siegerMannschaftId: 2);
        HalbfinalSpielAnlegen(ctx, 2, hfRundeId, heimId: 3, auswaertsId: 4, siegerMannschaftId: 3);

        await new SpielplanDienste(ctx).Finale.AbgleichenAsync(1);

        Paarung(ctx, finaleRundeId).Should().Be((2, 3), "Sieger Spiel 1 gegen Sieger Spiel 2");
    }

    [Fact]
    public async Task Abgleichen_Heuristik_NurEinVorrundenspiel_GeneriertNicht()
    {
        await using var ctx = NeuerContext();
        GrundSetupAnlegen(ctx, out int hfRundeId, out int finaleRundeId);
        HalbfinalSpielAnlegen(ctx, 1, hfRundeId, heimId: 1, auswaertsId: 2, siegerMannschaftId: 1);

        await new SpielplanDienste(ctx).Finale.AbgleichenAsync(1);

        ctx.Spiele.Where(s => s.TurnierRundeId == finaleRundeId).Should().BeEmpty("zwei Teilnehmer sind Pflicht");
    }
}
