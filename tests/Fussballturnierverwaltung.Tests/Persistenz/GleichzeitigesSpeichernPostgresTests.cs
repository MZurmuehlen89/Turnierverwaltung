using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Fussballturnierverwaltung.Tests.Spielplan;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>#866: Zwei Geräte (je ein eigener Kontext) speichern gleichzeitig
/// (<see cref="Gleichzeitigkeit"/>).</summary>
public sealed class GleichzeitigesSpeichernPostgresTests(PostgresDatenbank datenbank) : IClassFixture<PostgresDatenbank>
{
    private const int TURNIER = 1;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // ── Finale ─────────────────────────────────────

    [Fact]
    public async Task Finale_von_zwei_Geraeten_zugleich_abgeglichen_hat_genau_ein_Spiel()
    {
        var (_, finale) = await HalbfinalsEntschiedenAsync();
        await using var a = datenbank.NeuerContext();
        await using var b = datenbank.NeuerContext();

        await datenbank.GleichzeitigAsync("Spiele",
            () => new SpielplanDienste(a).Finale.AbgleichenAsync(TURNIER, Ct),
            () => new SpielplanDienste(b).Finale.AbgleichenAsync(TURNIER, Ct));

        await using var neu = datenbank.NeuerContext();
        var spiele = await neu.Spiele.Where(s => s.TurnierRundeId == finale).ToListAsync(Ct);
        spiele.Should().ContainSingle();
        new[] { spiele[0].HeimMannschaftId, spiele[0].AuswaertsMannschaftId }.Should().BeEquivalentTo(new int?[] { 1, 3 });
    }

    private async Task<(int Halbfinale, int Finale)> HalbfinalsEntschiedenAsync()
    {
        await datenbank.LeerenAsync(Ct);
        await using var context = datenbank.NeuerContext();
        context.Add(new TurnierInstanz { Id = TURNIER, Name = "Turnier", SaisonOderJahr = "2027" });
        await context.SaveChangesAsync(Ct);
        SpielplanTestdaten.GrundSetupAnlegen(context, out int halbfinale, out int finale);
        SpielplanTestdaten.HalbfinalSpielAnlegen(context, 1, halbfinale, 1, 2, 1);
        SpielplanTestdaten.HalbfinalSpielAnlegen(context, 2, halbfinale, 3, 4, 3);
        await context.SaveChangesAsync(Ct);
        await datenbank.SequenzenNachrueckenAsync(Ct);
        return (halbfinale, finale);
    }

    // ── Quoten ─────────────────────────────────────

    [Fact]
    public async Task Landesquoten_zugleich_gespeichert_sind_der_Satz_eines_Geraets_ohne_Doppelte()
    {
        await QuotenStammdatenAsync();
        LandesQuote[] erster = [Land(1, 2), Land(2, 2)], zweiter = [Land(1, 3), Land(3, 1)];
        await using var a = datenbank.NeuerContext();
        await using var b = datenbank.NeuerContext();

        await datenbank.GleichzeitigAsync("LandesQuoten",
            () => new LandesQuoteRepository(a).QuotenErsetzenAsync(TURNIER, erster, Ct),
            () => new LandesQuoteRepository(b).QuotenErsetzenAsync(TURNIER, zweiter, Ct));

        string.Join(" ", await LandesQuotenAsync()).Should().BeOneOf("(1, 2) (2, 2)", "(1, 3) (3, 1)");
    }

    [Fact]
    public async Task Verbandsquoten_zugleich_gespeichert_sind_der_Satz_eines_Geraets_ohne_Doppelte()
    {
        await QuotenStammdatenAsync();
        VerbandsQuote[] erster = [Verband(1, 2), Verband(2, 2)], zweiter = [Verband(1, 3), Verband(3, 1)];
        await using var a = datenbank.NeuerContext();
        await using var b = datenbank.NeuerContext();

        await datenbank.GleichzeitigAsync("VerbandsQuoten",
            () => new VerbandsQuoteRepository(a).QuotenErsetzenAsync(TURNIER, erster, Ct),
            () => new VerbandsQuoteRepository(b).QuotenErsetzenAsync(TURNIER, zweiter, Ct));

        await using var neu = datenbank.NeuerContext();
        var gespeichert = (await neu.VerbandsQuoten.OrderBy(q => q.VerbandId).ToListAsync(Ct)).Select(q => (q.VerbandId, q.Anzahl));
        string.Join(" ", gespeichert).Should().BeOneOf("(1, 2) (2, 2)", "(1, 3) (3, 1)");
    }

    [Fact]
    public async Task Landesquote_mit_altem_Stand_gespeichert_setzt_die_eigene_Anzahl_durch()
    {
        await QuotenStammdatenAsync();
        await using var seite = datenbank.NeuerContext();
        var repository = new LandesQuoteRepository(seite);
        await repository.QuotenErsetzenAsync(TURNIER, [Land(1, 2)], Ct);
        await using (var anderes = datenbank.NeuerContext())
            await new LandesQuoteRepository(anderes).QuotenErsetzenAsync(TURNIER, [Land(1, 5)], Ct);

        await repository.QuotenErsetzenAsync(TURNIER, [Land(1, 2)], Ct);

        (await LandesQuotenAsync()).Should().Equal((1, 2));
    }

    [Fact]
    public async Task Verbandsquote_mit_altem_Stand_gespeichert_setzt_die_eigene_Anzahl_durch()
    {
        await QuotenStammdatenAsync();
        await using var seite = datenbank.NeuerContext();
        var repository = new VerbandsQuoteRepository(seite);
        await repository.QuotenErsetzenAsync(TURNIER, [Verband(1, 2)], Ct);
        await using (var anderes = datenbank.NeuerContext())
            await new VerbandsQuoteRepository(anderes).QuotenErsetzenAsync(TURNIER, [Verband(1, 5)], Ct);

        await repository.QuotenErsetzenAsync(TURNIER, [Verband(1, 2)], Ct);

        await using var neu = datenbank.NeuerContext();
        (await neu.VerbandsQuoten.SingleAsync(Ct)).Anzahl.Should().Be(2);
    }

    /// <summary>Sonst zeigt die Seite den alten Wert und schreibt ihn beim nächsten Speichern des Turniers zurück.</summary>
    [Fact]
    public async Task Neu_geladene_Quoten_zeigen_die_fremd_geaenderte_Anzahl()
    {
        await QuotenStammdatenAsync();
        await using var seite = datenbank.NeuerContext();
        var laender = new LandesQuoteRepository(seite);
        var verbaende = new VerbandsQuoteRepository(seite);
        await laender.QuotenErsetzenAsync(TURNIER, [Land(1, 2)], Ct);
        await verbaende.QuotenErsetzenAsync(TURNIER, [Verband(1, 2)], Ct);
        await laender.AlleNachTurnierInstanzIdAsync(TURNIER, Ct);
        await verbaende.AlleNachTurnierInstanzIdAsync(TURNIER, Ct);
        await using (var anderes = datenbank.NeuerContext())
        {
            await new LandesQuoteRepository(anderes).QuotenErsetzenAsync(TURNIER, [Land(1, 5)], Ct);
            await new VerbandsQuoteRepository(anderes).QuotenErsetzenAsync(TURNIER, [Verband(1, 5)], Ct);
        }

        (await laender.AlleNachTurnierInstanzIdAsync(TURNIER, Ct)).Single().Anzahl.Should().Be(5);
        (await verbaende.AlleNachTurnierInstanzIdAsync(TURNIER, Ct)).Single().Anzahl.Should().Be(5);
    }

    private async Task QuotenStammdatenAsync()
    {
        await datenbank.LeerenAsync(Ct);
        await using var context = datenbank.NeuerContext();
        QuotenStammdaten.Anlegen(context, TURNIER);
        await context.SaveChangesAsync(Ct);
    }

    private async Task<(int LandId, int Anzahl)[]> LandesQuotenAsync()
    {
        await using var context = datenbank.NeuerContext();
        var quoten = await context.LandesQuoten.OrderBy(q => q.LandId).ToListAsync(Ct);
        return [.. quoten.Select(q => (q.LandId, q.Anzahl))];
    }

    private static LandesQuote Land(int land, int anzahl) => new() { TurnierInstanzId = TURNIER, LandId = land, Anzahl = anzahl };

    private static VerbandsQuote Verband(int verband, int anzahl) => new() { TurnierInstanzId = TURNIER, VerbandId = verband, Anzahl = anzahl };
}
