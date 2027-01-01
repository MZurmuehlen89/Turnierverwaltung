using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Seed.Daten;
using static Fussballturnierverwaltung.Tests.Spielplan.SpielplanTestdaten;

namespace Fussballturnierverwaltung.Tests.Spielplan;

/// <summary>Gespielter Baum der UEFA-Vorlage (#468, K5): Wer einen besser Platzierten ausschaltet, übernimmt dessen
/// Heimrecht im Rückspiel.</summary>
public class UefaFesterBaumTests
{
    [Fact]
    public async Task Platz16SchaltetPlatz1Aus_HatImViertelfinaleDasRueckspielZuHause()
    {
        await using var ctx = NeuerContext();
        ctx.Verbaende.Add(new Verband { Id = 1, Name = "Verband", Kurzname = "V" });
        ctx.Laender.Add(new Land { Id = 1, Name = "Land", Kurzname = "L", FifaCode = "LAN", VerbandId = 1 });
        ctx.Regelwerke.Add(new Regelwerk { Id = 1, Name = "Standard" });
        ctx.Entscheidungsverfahren.Add(new EntscheidungsVerfahren
            { Id = 1, RegelwerkId = 1, Reihenfolge = 1, VerfahrenArt = VerfahrenArt.Elfmeterschiessen });
        ctx.TurnierRunden.AddRange(
            new TurnierRunde
            {
                Id = 1, TurnierInstanzId = 1, Name = "Achtelfinale", Reihenfolge = 1, Rundenart = Rundenart.KoRunde,
                EingangsMannschaftsanzahl = 16, AusgangsMannschaftsanzahl = 8, RegelwerkId = 1,
            },
            new TurnierRunde
            {
                Id = 2, TurnierInstanzId = 1, Name = "Viertelfinale", Reihenfolge = 2, Rundenart = Rundenart.KoRunde,
                EingangsMannschaftsanzahl = 8, AusgangsMannschaftsanzahl = 4, RegelwerkId = 1, MitRueckspiel = true,
            });
        ctx.Mannschaften.AddRange(Enumerable.Range(1, 16)
            .Select(i => new Mannschaft { Id = i, Name = $"Platz {i}", Kurzname = $"P{i}", LandId = 1 }));
        await ctx.SaveChangesAsync();
        // Achtelfinale in Spielnummern-Reihenfolge; in Spiel 1 scheidet Platz 1 gegen Platz 16 aus.
        int[] sieger = [16, 2, 3, 4, 5, 6, 7, 8];
        for (int spiel = 1; spiel <= 8; spiel++)
            HalbfinalSpielAnlegen(ctx, spiel, 1, heimId: 17 - spiel, auswaertsId: spiel, sieger[spiel - 1]);
        var seed = TurnierVorlagenSeedDaten.Erstellen().Single(v => v.Name == "UEFA Champions League"
            && v.Variante == "36 Teams · ab 2024/25");
        var paarung = seed.Auslosungen.Single(a => a.TurnierRunde.Name == "Viertelfinale").Ergebnisse.First();
        var auslosung = await AuslosungMitPlatzhalternAnlegen(
            ctx, 2, (paarung.HeimPlatzhalterName!, paarung.AuswaertsPlatzhalterName!));
        var dienste = new SpielplanDienste(ctx);

        await dienste.Spielplan.GenerierenAusAuslosungAsync(2, [.. auslosung.Ergebnisse]);
        await dienste.Aufloesung.RundeAufloesenAsync(2);

        var rueckspiel = ctx.Spiele.Single(s => s.TurnierRundeId == 2 && s.IstRueckspiel);
        rueckspiel.HeimMannschaftId.Should().Be(16);
        rueckspiel.AuswaertsMannschaftId.Should().Be(7);
    }
}
