using FluentAssertions;
using Fussballturnierverwaltung.Application.Spielplan.Eingaben;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Tests.Seed;

/// <summary>#723 K1: Die Vorlagen aus dem Seed ergeben für „TopfLiga 36→24“ und „K.-o. 16→8“ zwei Optionen
/// (Vorlagenherkunft, danach Rechenregel). Das GUI-Szenario erwartet dieselben Werte.</summary>
public class SeedUebergangsVorschlagTests
{
    private static TurnierRunde Runde(string name, Rundenart art, int eingang, int ausgang) =>
        new() { Name = name, Rundenart = art, EingangsMannschaftsanzahl = eingang, AusgangsMannschaftsanzahl = ausgang };

    private static async Task<IReadOnlyList<VorlagenMuster>> VorlagenLaden(TurnierverwaltungDbContext ctx)
    {
        var vorlagen = await ctx.TurnierInstanzen.Include(i => i.Runden)
            .Where(i => i.Status == TurnierStatus.Vorlage).ToListAsync();
        var regeln = await ctx.Uebergangsregeln.ToListAsync();
        return vorlagen
            .Select(v => VorlagenMuster.Aus(v, regeln.Where(r => v.Runden.Any(x => x.Id == r.ZielRundeId))))
            .ToList();
    }

    [Fact]
    public async Task K1_TopfLigaUndKoRunde_ErgebenZweiOptionen_VorlageVorRechenregel()
    {
        var optionen = new DbContextOptionsBuilder<TurnierverwaltungDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var ctx = new TurnierverwaltungDbContext(optionen);
        await SeedTestDienst.Erzeugen(ctx).InitialisierenAsync();
        var runden = new[]
        {
            Runde("Ligaphase", Rundenart.TopfLiga, 36, 24),
            Runde("Playoffs", Rundenart.KoRunde, 16, 8),
        };

        var vorschlag = UebergangsVorschlaege.Berechnen(runden, [], await VorlagenLaden(ctx))
            .Should().ContainSingle(v => v.ZielReihenfolge == 2).Subject;

        vorschlag.Optionen.Should().HaveCount(2);
        vorschlag.Optionen[0].Regeln.Should().Equal(new UebergangsregelPositionsEingabe(1, 2, null, 9, 24, null));
        vorschlag.Optionen[0].Herkuenfte.Should().Contain("UEFA Champions League");
        vorschlag.Optionen[1].Regeln.Should().Equal(new UebergangsregelPositionsEingabe(1, 2, null, 1, 16, null));
        vorschlag.Optionen[1].Herkuenfte.Should().Equal("Rechenregel");
        // Dieselben Texte erwartet das GUI-Szenario.
        UebergangsVorschlagText.Beschreiben(vorschlag.Optionen[0], runden).Should().Be("Ligaphase: Platz 9–24");
        UebergangsVorschlagText.Beschreiben(vorschlag.Optionen[1], runden).Should().Be("Ligaphase: Platz 1–16");
    }
}
