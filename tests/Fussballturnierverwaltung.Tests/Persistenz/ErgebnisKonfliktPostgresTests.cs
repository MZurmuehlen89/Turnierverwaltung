using FluentAssertions;
using Fussballturnierverwaltung.Application.Konflikte;
using Fussballturnierverwaltung.Application.Simulation;
using Fussballturnierverwaltung.Application.Spiele;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Tests.Praesentation;
using Fussballturnierverwaltung.Tests.Zugaenge;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>#656: Ben speichert auf einem Stand, den Anna inzwischen geändert hat.</summary>
public sealed class ErgebnisKonfliktPostgresTests(PostgresDatenbank datenbank) : IClassFixture<PostgresDatenbank>
{
    private static readonly int _gruppenphase = RechteUmgebung.Gruppenphase(Geraete.TURNIER);
    private static readonly int _halbfinale = RechteUmgebung.Halbfinale(Geraete.TURNIER);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // ── Einzelnes Ergebnis (K1, K3–K5) ─────────────

    [Fact]
    public async Task Fremd_eingetragenes_Ergebnis_bleibt_stehen_und_meldet_Person_Zeit_und_Stand()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        var (spiel, gesehen) = await GesehenAsync(geraete.Ben);
        await geraete.Anna.EintragenAsync(spiel, 2, 1);
        var vorher = await TurnierstandAsync();

        var konflikt = await KonfliktAsync(() => geraete.Ben.EintragenAsync(spiel, 0, 3, gesehen));

        konflikt.Should().BeEquivalentTo(new { Gegenstand = Konfliktgegenstand.Ergebnis, Geloescht = false, VonNummer = Geraete.ANNA, Stand = "2:1" });
        konflikt.Am.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1));
        (await TurnierstandAsync()).Should().Be(vorher);
    }

    [Fact]
    public async Task Fremd_geaendertes_Ergebnis_loest_auch_keine_Kaskade_aus()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        await Turnierverlauf.EintragenAsync(geraete.Anna.Erzeugen, Geraete.TURNIER);
        var (spiel, gesehen) = await GesehenAsync(geraete.Ben);
        await geraete.Anna.EintragenAsync(spiel, 7, 1);
        var vorher = await TurnierstandAsync();

        var konflikt = await KonfliktAsync(() => geraete.Ben.EintragenAsync(spiel, 0, 3, gesehen));

        konflikt.Stand.Should().Be("7:1");
        (await TurnierstandAsync()).Should().Be(vorher);
    }

    [Fact]
    public async Task Fremd_geloeschtes_Ergebnis_wird_nicht_wieder_angelegt()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        var (spiel, _) = await GesehenAsync(geraete.Anna);
        await geraete.Anna.EintragenAsync(spiel, 2, 1);
        var gesehen = Spielstand.Von((await geraete.Ben.SpieleAsync(_gruppenphase))[0]);
        await geraete.Anna.Erzeugen<SpielErgebnisService>().ErgebnisLoeschenAsync(spiel, Ct);

        var konflikt = await KonfliktAsync(() => geraete.Ben.EintragenAsync(spiel, 0, 3, gesehen));

        konflikt.Should().BeEquivalentTo(new { Gegenstand = Konfliktgegenstand.Ergebnis, Geloescht = true });
        (await SpielAsync(spiel)).Ergebnis.Should().BeNull();
    }

    [Fact]
    public async Task Trotzdem_speichern_gelingt_mit_dem_gemeldeten_Stand_aber_nicht_wenn_wieder_jemand_speichert()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        var (spiel, gesehen) = await GesehenAsync(geraete.Ben);
        await geraete.Anna.EintragenAsync(spiel, 2, 1);
        var erster = await KonfliktAsync(() => geraete.Ben.EintragenAsync(spiel, 0, 3, gesehen));
        await geraete.Anna.EintragenAsync(spiel, 2, 2);

        var zweiter = await KonfliktAsync(() => geraete.Ben.EintragenAsync(spiel, 0, 3, erster.Aktuell));
        await geraete.Ben.EintragenAsync(spiel, 0, 3, zweiter.Aktuell);

        zweiter.Stand.Should().Be("2:2");
        (await SpielAsync(spiel)).Ergebnis.Should().BeEquivalentTo(
            new { HeimToreRegulaer = 0, AuswaertsToreRegulaer = 3, GeaendertVonNummer = Geraete.BEN });
    }

    [Fact]
    public async Task Geaenderte_Paarung_laesst_sich_nicht_ueberschreiben()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        await Turnierverlauf.EintragenAsync(geraete.Anna.Erzeugen, Geraete.TURNIER);
        var halbfinale = (await geraete.Ben.SpieleAsync(_halbfinale))[0];
        var gesehen = Spielstand.Von(halbfinale);
        // Alle Gruppenspiele umgedreht: Im Halbfinale stehen andere Mannschaften.
        foreach (var spiel in await geraete.Anna.SpieleAsync(_gruppenphase))
            await geraete.Anna.EintragenAsync(spiel.Id, 0, 13 - spiel.Spielnummer);
        var jetzt = await SpielAsync(halbfinale.Id);
        Spielstand.Von(jetzt).HeimMannschaftId.Should().NotBe(gesehen.HeimMannschaftId, "sonst prüft der Test nichts");

        var konflikt = await KonfliktAsync(() => geraete.Ben.EintragenAsync(halbfinale.Id, 1, 0, gesehen));

        konflikt.Should().BeEquivalentTo(new
        {
            Gegenstand = Konfliktgegenstand.Spiel, Geloescht = false, Aktuell = (Spielstand?)null,
            Stand = $"{jetzt.HeimMannschaft!.Name} – {jetzt.AuswaertsMannschaft!.Name}"
        });
        (await SpielAsync(halbfinale.Id)).Ergebnis.Should().BeNull();
    }

    [Fact]
    public async Task Geloeschtes_Spiel_wird_gemeldet()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        var (spiel, gesehen) = await GesehenAsync(geraete.Ben);
        await geraete.Anna.Erzeugen<PlatzhalterKaskadeService>().RundenSpielplanOhneKaskadeLoeschenAsync(_gruppenphase, Ct);

        var konflikt = await KonfliktAsync(() => geraete.Ben.EintragenAsync(spiel, 0, 3, gesehen));

        konflikt.Should().Be(new Konflikt(Konfliktgegenstand.Spiel, Geloescht: true));
    }

    [Fact]
    public async Task Einzeln_loeschen_prueft_den_Stand_die_Menge_nicht()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        var (spiel, _) = await GesehenAsync(geraete.Anna);
        await geraete.Anna.EintragenAsync(spiel, 2, 1);
        var gesehen = Spielstand.Von((await geraete.Ben.SpieleAsync(_gruppenphase))[0]);
        await geraete.Anna.EintragenAsync(spiel, 3, 1);
        var bens = geraete.Ben.Erzeugen<SpielErgebnisService>();

        (await KonfliktAsync(() => bens.ErgebnisLoeschenAsync(spiel, Ct, gesehen))).Stand.Should().Be("3:1");
        (await SpielAsync(spiel)).Ergebnis!.HeimToreRegulaer.Should().Be(3);

        await bens.MehrereErgebnisseLoeschenAsync([spiel], Ct);
        (await SpielAsync(spiel)).Ergebnis.Should().BeNull();
    }

    // ── Simulation (K6) ────────────────────────────

    [Fact]
    public async Task Simulation_des_Spieltags_laesst_waehrenddessen_fremd_eingetragene_Spiele_aus()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        var spiele = await geraete.Ben.SpieleAsync(_gruppenphase);
        int fremdes = spiele[^1].Id;
        Task<int> simulation;
        // Annas Sperre hält die Simulation nach dem Laden der offenen Spiele an, vor dem ersten Würfeln.
        await using (await geraete.Anna.Erzeugen<Application.Abstraktionen.IAblaufsperre>().HaltenAsync(Geraete.TURNIER, Ct))
        {
            simulation = Task.Run(() => geraete.Ben.Erzeugen<SimulationsService>().SpieleSimulierenAsync([.. spiele.Select(s => s.Id)], 1, Ct), Ct);
            await datenbank.WarteAufSperreAsync(1, simulation);
            await geraete.Anna.EintragenAsync(fremdes, 9, 0);
        }

        (await simulation).Should().Be(spiele.Count - 1);
        (await SpielAsync(fremdes)).Ergebnis.Should().BeEquivalentTo(new { HeimToreRegulaer = 9, GeaendertVonNummer = Geraete.ANNA });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Einzelne_Simulation_meldet_das_fremde_Ergebnis(bool ueberschreiben)
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        var (spiel, gesehen) = await GesehenAsync(geraete.Ben);
        await geraete.Anna.EintragenAsync(spiel, 9, 0);

        var konflikt = await KonfliktAsync(() => geraete.Ben.Erzeugen<SimulationsService>()
            .SpielSimulierenAsync(spiel, ct: Ct, ueberschreiben: ueberschreiben, gesehen: gesehen));

        konflikt.Stand.Should().Be("9:0");
        (await SpielAsync(spiel)).Ergebnis!.HeimToreRegulaer.Should().Be(9);
    }

    // ── Kein Fehlalarm (K7) ────────────────────────

    [Fact]
    public async Task Eigenes_zweites_Speichern_und_fremde_andere_Spiele_sind_kein_Konflikt()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        var (spiel, gesehen) = await GesehenAsync(geraete.Ben);
        foreach (var anderes in (await geraete.Anna.SpieleAsync(_gruppenphase)).Skip(1))
            await geraete.Anna.EintragenAsync(anderes.Id, 1, 0);

        await geraete.Ben.EintragenAsync(spiel, 0, 3, gesehen);
        (_, gesehen) = await GesehenAsync(geraete.Ben);
        await geraete.Ben.EintragenAsync(spiel, 0, 4, gesehen);

        (await SpielAsync(spiel)).Ergebnis!.AuswaertsToreRegulaer.Should().Be(4);
    }

    // ── Zwei Geräte zugleich (K8) ──────────────────

    [Fact]
    public async Task Kaskade_von_zwei_Geraeten_zugleich_erzeugt_das_Halbfinale_einmal()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank, mitHalbfinale: false);

        await datenbank.GleichzeitigAsync("Spiele",
            () => Turnierverlauf.HalbfinaleAnlegenAsync(geraete.Anna.Erzeugen, Geraete.TURNIER),
            () => Turnierverlauf.HalbfinaleAnlegenAsync(geraete.Ben.Erzeugen, Geraete.TURNIER));

        (await geraete.Anna.SpieleAsync(_halbfinale)).Should().HaveCount(2);
    }

    [Fact]
    public async Task Letzte_Gruppenspiele_zugleich_eingetragen_besetzen_das_Halbfinale_wie_nacheinander()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        var spiele = await geraete.Anna.SpieleAsync(_gruppenphase);
        foreach (var spiel in spiele.SkipLast(2)) await geraete.Anna.EintragenAsync(spiel.Id, spiel.Spielnummer, 0);
        await geraete.Ben.SpieleAsync(_halbfinale);

        await datenbank.GleichzeitigAsync("SpielErgebnisse",
            () => geraete.Anna.EintragenAsync(spiele[^2].Id, spiele[^2].Spielnummer, 0),
            () => geraete.Ben.EintragenAsync(spiele[^1].Id, spiele[^1].Spielnummer, 0));
        var zugleich = await PaarungenAsync();

        // Dasselbe nacheinander
        using var zweite = await Geraete.ErstellenAsync(datenbank);
        foreach (var spiel in await zweite.Anna.SpieleAsync(_gruppenphase)) await zweite.Anna.EintragenAsync(spiel.Id, spiel.Spielnummer, 0);
        zugleich.Should().Equal(await PaarungenAsync()).And.NotContain(p => p.Heim == null || p.Auswaerts == null);
    }

    // ── Hilfen ─────────────────────────────────────

    /// <summary>Das erste Gruppenspiel, wie es das Gerät gerade zeigt.</summary>
    private static async Task<(int Spiel, Spielstand Gesehen)> GesehenAsync(ViewModelUmgebung geraet)
    {
        var spiel = (await geraet.SpieleAsync(_gruppenphase))[0];
        return (spiel.Id, Spielstand.Von(spiel));
    }

    private static async Task<Konflikt> KonfliktAsync(Func<Task> vorgang) =>
        (await FluentActions.Awaiting(vorgang).Should().ThrowAsync<KonfliktException>()).Which.Konflikt;

    private async Task<Spiel> SpielAsync(int id)
    {
        await using var context = datenbank.NeuerContext();
        return await context.Spiele.Include(s => s.Ergebnis).Include(s => s.HeimMannschaft).Include(s => s.AuswaertsMannschaft)
            .SingleAsync(s => s.Id == id, Ct);
    }

    private async Task<List<Paarung>> PaarungenAsync()
    {
        await using var context = datenbank.NeuerContext();
        return await context.Spiele.Where(s => s.TurnierRundeId == _halbfinale).OrderBy(s => s.Spielnummer)
            .Select(s => new Paarung(s.HeimMannschaftId, s.AuswaertsMannschaftId)).ToListAsync(Ct);
    }

    /// <summary>Alle Spiele mit Paarung und Ergebnis als Text, für „nichts hat sich geändert“.</summary>
    private async Task<string> TurnierstandAsync()
    {
        await using var context = datenbank.NeuerContext();
        var spiele = await context.Spiele.Include(s => s.Ergebnis).OrderBy(s => s.Id).ToListAsync(Ct);
        return string.Join('\n', spiele.Select(s => $"{s.Id} {s.Status} {Spielstand.Von(s)} {s.Ergebnis?.HeimToreRegulaer}:{s.Ergebnis?.AuswaertsToreRegulaer}"));
    }
}
