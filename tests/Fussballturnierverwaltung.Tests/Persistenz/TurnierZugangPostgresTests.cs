using FluentAssertions;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Fussballturnierverwaltung.Tests.Zugaenge;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>#658 K6, K10, K13 gegen PostgreSQL: Kaskade, gleichzeitige Anmeldung, feste IDs.</summary>
public sealed class TurnierZugangPostgresTests(PostgresDatenbank datenbank) : IClassFixture<PostgresDatenbank>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<(ZugangsUmgebung Umgebung, int Turnier)> VorbereitenAsync()
    {
        datenbank.VerfuegbarOderUeberspringen();
        await using var context = datenbank.NeuerContext();
        var turnier = new TurnierInstanz { Name = "Zugangsprobe", SaisonOderJahr = "2027" };
        context.Add(turnier);
        await context.SaveChangesAsync(Ct);
        return (new ZugangsUmgebung(datenbank.NeuerContext), turnier.Id);
    }

    [Fact]
    public async Task TurnierGeloescht_NimmtSeineZugaengeMit_UndNurSeine()
    {
        var (umgebung, turnier) = await VorbereitenAsync();
        var (_, anderes) = await VorbereitenAsync();
        await umgebung.ZugangAnlegenAsync(turnier: turnier);
        var (bleibt, _) = await umgebung.ZugangAnlegenAsync(turnier: anderes);

        await using var context = datenbank.NeuerContext();
        await new TurnierInstanzRepository(context).LoeschenMitSpielen(turnier, Ct);

        (await context.TurnierZugaenge.Where(z => z.TurnierInstanzId == turnier || z.TurnierInstanzId == anderes)
            .Select(z => z.Id).ToListAsync(Ct)).Should().Equal(bleibt);
    }

    [Fact]
    public async Task Klon_BekommtKeineZugaenge()
    {
        var (umgebung, turnier) = await VorbereitenAsync();
        await umgebung.ZugangAnlegenAsync(turnier: turnier);
        await using var context = datenbank.NeuerContext();

        var klon = await new TurnierKlonService(new TurnierInstanzRepository(context), NullLogger<TurnierKlonService>.Instance)
            .KlonenAsync(turnier, "Klon", "2028", TurnierStatus.Geplant, Ct);

        (await context.TurnierZugaenge.AnyAsync(z => z.TurnierInstanzId == klon.Id, Ct)).Should().BeFalse();
    }

    [Fact]
    public async Task Id_WirdNachDemLoeschenNichtWiederverwendet()
    {
        var (umgebung, turnier) = await VorbereitenAsync();
        var (alt, _) = await umgebung.ZugangAnlegenAsync(turnier: turnier);
        await umgebung.Verwaltung().LoeschenAsync(alt, Ct);

        (await umgebung.ZugangAnlegenAsync(turnier: turnier)).Id.Should().BeGreaterThan(alt);
    }

    [Fact]
    public async Task VieleGeraeteScannenZugleich_GenauEinesGewinnt()
    {
        var (umgebung, turnier) = await VorbereitenAsync();
        var (_, code) = await umgebung.ZugangAnlegenAsync(turnier: turnier);

        var ergebnisse = await Task.WhenAll(Enumerable.Range(0, 5)
            .Select(_ => Task.Run(() => umgebung.Anmeldung().MitSchluesselAsync(code.Schluessel, null, Ct), Ct)));

        ergebnisse.Count(e => e.Geraet is not null).Should().Be(1);
        ergebnisse.Where(e => e.Geraet is null).Should().OnlyContain(e => e.Fehler == ZugangsFehler.AnderesGeraet);
    }

    /// <summary>Der Administrator ersetzt den Code zwischen Prüfen und Speichern der Anmeldung: Der zweite Anlauf sieht den
    /// neuen Stand und weist den alten Code ab.</summary>
    [Fact]
    public async Task CodeErneuertWaehrendDerAnmeldung_DerAlteGewinntNicht()
    {
        var (umgebung, turnier) = await VorbereitenAsync();
        var (id, _) = await umgebung.ZugangAnlegenAsync(turnier: turnier);
        await using var context = datenbank.NeuerContext();
        var staende = new List<string>();

        await new TurnierZugangRepository(context).AendernAsync(id, zugang =>
        {
            staende.Add(zugang.SchluesselGeschuetzt);
            if (staende.Count == 1) Task.Run(() => umgebung.Verwaltung().CodeErneuernAsync(id, Ct), Ct).Wait(Ct);
            zugang.GeraeteKennung = "geraet";
            return true;
        }, Ct);

        staende.Should().HaveCount(2).And.OnlyHaveUniqueItems();
    }
}
