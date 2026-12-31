using FluentAssertions;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Application.Konflikte;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Ribbon;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Tests.Praesentation;
using Fussballturnierverwaltung.Tests.Zugaenge;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>#656: Eine Auslosung gilt mit Töpfen, Regeln und Ergebnissen als ein Stand. Ben hat sie offen, Anna ändert
/// dieselbe.</summary>
public sealed class AuslosungKonfliktPostgresTests(PostgresDatenbank datenbank) : IClassFixture<PostgresDatenbank>
{
    private const int TURNIER = Geraete.TURNIER;
    private const int OFFENE = TURNIER * 10;
    private const int TOPF = TURNIER * 10;
    private const int FERTIGE = TURNIER * 10 + 1;
    private const AuslosungsRegelArt REGEL = AuslosungsRegelArt.KeinGleichesLand;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public enum Aenderung { Topf, Regel, Kopf, Topfanzahl, Losen, Ziehung, Zuruecksetzen, Loeschen }

    // ── Dienste (K12) ──────────────────────────────

    [Theory]
    [InlineData(Aenderung.Topf, Aenderung.Topf)]
    [InlineData(Aenderung.Regel, Aenderung.Topf)]
    [InlineData(Aenderung.Kopf, Aenderung.Regel)]
    [InlineData(Aenderung.Topfanzahl, Aenderung.Kopf)]
    [InlineData(Aenderung.Topf, Aenderung.Topfanzahl)]
    [InlineData(Aenderung.Topf, Aenderung.Losen)]
    [InlineData(Aenderung.Regel, Aenderung.Loeschen)]
    [InlineData(Aenderung.Loeschen, Aenderung.Topf)]
    [InlineData(Aenderung.Loeschen, Aenderung.Kopf)]
    public async Task Fremd_geaenderte_offene_Auslosung_laesst_keine_Aenderung_zu(Aenderung fremd, Aenderung eigen)
        => await FremdeAenderungVerlangtNeuladenAsync(OFFENE, fremd, eigen);

    [Theory]
    [InlineData(Aenderung.Zuruecksetzen, Aenderung.Zuruecksetzen)]
    [InlineData(Aenderung.Zuruecksetzen, Aenderung.Ziehung)]
    [InlineData(Aenderung.Zuruecksetzen, Aenderung.Loeschen)]
    [InlineData(Aenderung.Loeschen, Aenderung.Zuruecksetzen)]
    [InlineData(Aenderung.Loeschen, Aenderung.Ziehung)]
    public async Task Fremd_geaenderte_fertige_Auslosung_laesst_keine_Aenderung_zu(Aenderung fremd, Aenderung eigen)
        => await FremdeAenderungVerlangtNeuladenAsync(FERTIGE, fremd, eigen);

    private async Task FremdeAenderungVerlangtNeuladenAsync(int id, Aenderung fremd, Aenderung eigen)
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        await Dienst(geraete.Ben).FindenNachIdAsync(id, Ct);
        await AendernAsync(geraete.Anna, id, fremd, team: 1);
        var vorher = await StandAsync();

        var konflikt = (await FluentActions.Awaiting(() => AendernAsync(geraete.Ben, id, eigen, team: 2))
            .Should().ThrowAsync<KonfliktException>()).Which.Konflikt;

        konflikt.Gegenstand.Should().Be(Konfliktgegenstand.Auslosung);
        konflikt.Geloescht.Should().Be(fremd == Aenderung.Loeschen);
        konflikt.VonNummer.Should().Be(fremd == Aenderung.Loeschen ? null : Geraete.ANNA);
        (await StandAsync()).Should().BeEquivalentTo(vorher);
    }

    [Fact]
    public async Task Eigene_Aenderungen_nacheinander_und_fremde_an_anderer_Stelle_sind_kein_Konflikt()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        await Dienst(geraete.Ben).FindenNachIdAsync(OFFENE, Ct);
        await AendernAsync(geraete.Anna, FERTIGE, Aenderung.Zuruecksetzen);
        await TurnierAendernAsync(geraete.Anna);

        await Dienst(geraete.Ben).BearbeitenAsync(OFFENE, "Gruppen", Auslosungsart.Zufall, Gruppenposition.NachTopf, Ct);
        foreach (int team in Enumerable.Range(1, 8)) await AendernAsync(geraete.Ben, OFFENE, Aenderung.Topf, team);
        foreach (var eigen in new[] { Aenderung.Losen, Aenderung.Zuruecksetzen, Aenderung.Regel })
            await AendernAsync(geraete.Ben, OFFENE, eigen);
        await Dienst(geraete.Ben).RegelDeaktivierenAsync(OFFENE, REGEL, Ct); // alle Teams sind aus einem Land
        await AendernAsync(geraete.Ben, OFFENE, Aenderung.Losen);

        (await StandAsync()).Auslosungen.Should().Contain(a => a.StartsWith($"{OFFENE} Abgeschlossen"));
    }

    [Fact]
    public async Task Neu_geladen_zeigt_die_Auslosung_den_Stand_der_Datenbank_und_laesst_sich_aendern()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        foreach (int team in new[] { 1, 2 }) await AendernAsync(geraete.Anna, OFFENE, Aenderung.Topf, team);
        var gesehen = (await Dienst(geraete.Ben).FindenNachIdAsync(OFFENE, Ct))!;
        await Dienst(geraete.Anna).LostopfLeerenAsync(OFFENE, TOPF, Ct);
        await AendernAsync(geraete.Anna, OFFENE, Aenderung.Topf, 3);
        await AendernAsync(geraete.Anna, OFFENE, Aenderung.Regel);
        await AendernAsync(geraete.Anna, OFFENE, Aenderung.Kopf);

        var neu = (await Dienst(geraete.Ben).FindenNachIdAsync(OFFENE, Ct))!;

        neu.Should().BeSameAs(gesehen);
        neu.Name.Should().Be("Neuer Name");
        neu.Lostoepfe.SelectMany(t => t.Eintraege).Select(e => e.MannschaftId).Should().Equal(3);
        neu.Regeln.Should().ContainSingle(r => r.IstAktiv);
        await AendernAsync(geraete.Ben, OFFENE, Aenderung.Topf, 4);
    }

    /// <summary>Die Kaskade rechnet sonst mit Paarungen, die es nicht mehr gibt.</summary>
    [Fact]
    public async Task Abgeschlossene_Auslosung_kommt_auch_dann_aus_der_Datenbank_wenn_eine_alte_offen_ist()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        await Dienst(geraete.Ben).FindenNachIdAsync(FERTIGE, Ct);
        await AendernAsync(geraete.Anna, FERTIGE, Aenderung.Zuruecksetzen);
        await AendernAsync(geraete.Anna, FERTIGE, Aenderung.Ziehung);

        var gefunden = await Dienst(geraete.Ben).FindenAbgeschlosseneNachRundeAsync(TURNIER, RechteUmgebung.Halbfinale(TURNIER), Ct);

        gefunden!.Ergebnisse.Select(e => e.HeimPlatzhalterName).Should().Equal("1. Gruppe A", "2. Gruppe A");
        await FluentActions.Awaiting(() => AendernAsync(geraete.Ben, FERTIGE, Aenderung.Zuruecksetzen))
            .Should().ThrowAsync<KonfliktException>("gesehen hat Ben weiter nur den alten Stand");
    }

    // ── Vorbelegung (K13) ──────────────────────────

    [Fact]
    public async Task Gleichzeitig_abgeschlossene_Vorbelegung_ohne_Auslosung_legt_nur_eine_an()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        await VorbelegungAnlegenAsync(mitAuslosung: false);
        var (anna, ben) = (await VorbelegungOeffnenAsync(geraete.Anna), await VorbelegungOeffnenAsync(geraete.Ben));
        Belegen(anna);
        Belegen(ben);

        await datenbank.GleichzeitigAsync("Auslosungen", () => AbschliessenAsync(anna), () => AbschliessenAsync(ben));

        new[] { anna, ben }.Count(s => s.VorbelegungVm.Konflikt.IstOffen).Should().Be(1);
        await using var context = datenbank.NeuerContext();
        int runde = RechteUmgebung.Halbfinale(TURNIER);
        (await context.Auslosungen.CountAsync(a => a.TurnierRundeId == runde, Ct)).Should().Be(1);
        (await context.Spiele.CountAsync(s => s.TurnierRundeId == runde, Ct)).Should().Be(2);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Fremd_abgeschlossene_Vorbelegung_wird_gemeldet_und_nach_dem_Neuladen_gezeigt(bool mitAuslosung)
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        await VorbelegungAnlegenAsync(mitAuslosung);
        var (anna, ben) = (await VorbelegungOeffnenAsync(geraete.Anna), await VorbelegungOeffnenAsync(geraete.Ben));
        Belegen(anna);
        Belegen(ben);
        await AbschliessenAsync(anna);
        var vorher = await StandAsync();

        await AbschliessenAsync(ben);

        var vorbelegung = ben.VorbelegungVm;
        vorbelegung.Konflikt.Text.Should().MatchRegex(
            "^Anna hat diese Auslosung um \\d\\d:\\d\\d geändert\\. Deine Paarungen sind nicht gespeichert\\.$");
        vorbelegung.Workspace!.Belegung.BelegungVollstaendig.Should().BeTrue("die Paarungen bleiben stehen");
        (await StandAsync()).Should().BeEquivalentTo(vorher);

        await vorbelegung.Konflikt.NeuLadenBefehl.ExecuteAsync(null);
        await AbwartenAsync(ben);

        vorbelegung.Konflikt.IstOffen.Should().BeFalse();
        vorbelegung.AusgewaehlteRunde!.StatusText.Should().Be("Abgeschlossen");
        vorbelegung.Workspace.IstAbgeschlossen.Should().BeTrue();
        await vorbelegung.Workspace.ZuruecksetzenCommand.ExecuteAsync(null);
        vorbelegung.Konflikt.Text.Should().BeNull();
        vorbelegung.Workspace.IstAbgeschlossen.Should().BeFalse();
    }

    /// <summary>Die Vorbelegung stempelt das Turnier mit. Ohne Prüfung gälte die fremde Änderung danach als gesehen.</summary>
    [Fact]
    public async Task Fremd_geaendertes_Turnier_laesst_keine_Vorbelegung_zu()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        await VorbelegungAnlegenAsync(mitAuslosung: false);
        var ben = await VorbelegungOeffnenAsync(geraete.Ben);
        Belegen(ben);
        await TurnierAendernAsync(geraete.Anna);
        var vorher = await StandAsync();

        await AbschliessenAsync(ben);

        ben.VorbelegungVm.Konflikt.Text.Should().StartWith("Anna hat dieses Turnier um ");
        (await StandAsync()).Should().BeEquivalentTo(vorher);
    }

    [Fact]
    public async Task Eigene_Vorbelegung_und_Turnierkopf_nacheinander_sind_kein_Konflikt()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        await VorbelegungAnlegenAsync(mitAuslosung: false);
        var ben = await VorbelegungOeffnenAsync(geraete.Ben);
        Belegen(ben);
        await AbschliessenAsync(ben);

        ben.TurnierkopfVm.Beschreibung = "von Ben";
        await ben.TurnierkopfVm.SpeichernCommand.ExecuteAsync(null);
        await AbwartenAsync(ben);

        (ben.VorbelegungVm.Konflikt.Text ?? ben.TurnierkopfVm.Konflikt.Text).Should().BeNull();
        ben.TurnierkopfVm.Fehlermeldung.Should().BeNull();
    }

    // ── Reiter „Auslosung“ (K14) ───────────────────

    [Fact]
    public async Task Reiter_meldet_die_fremde_Aenderung_und_zeigt_nach_dem_Neuladen_den_gespeicherten_Stand()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        var reiter = await ReiterOeffnenAsync(geraete.Ben);
        await AendernAsync(geraete.Anna, OFFENE, Aenderung.Topf, 1);
        await AendernAsync(geraete.Anna, OFFENE, Aenderung.Kopf);

        await reiter.Arbeitsbereich.VerschiebenAsync([reiter.Arbeitsbereich.VerfuegbareTeilnehmer[^1]], null, TOPF);

        reiter.Konflikt.Text.Should().MatchRegex(
            "^Anna hat diese Auslosung um \\d\\d:\\d\\d geändert\\. Deine Änderung ist nicht gespeichert\\.$");
        reiter.Konflikt.KannTrotzdemSpeichern.Should().BeFalse();
        reiter.Fehlermeldung.Should().BeNull();

        await reiter.Konflikt.NeuLadenBefehl.ExecuteAsync(null);

        reiter.Konflikt.IstOffen.Should().BeFalse();
        reiter.DetailName.Should().Be("Neuer Name");
        reiter.AusgewaehlteAuslosung!.Name.Should().Be("Neuer Name", "auch die Liste ist neu");
        reiter.Arbeitsbereich.Lostoepfe.Single().Teilnehmer.Select(t => t.MannschaftId).Should().Equal(1);
        await reiter.Arbeitsbereich.VerschiebenAsync([reiter.Arbeitsbereich.VerfuegbareTeilnehmer[^1]], null, TOPF);
        reiter.Konflikt.IstOffen.Should().BeFalse();
        reiter.Arbeitsbereich.Lostoepfe.Single().Teilnehmer.Should().HaveCount(2);
    }

    [Fact]
    public async Task Regelschalter_springt_bei_einem_Konflikt_zurueck()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        var reiter = await ReiterOeffnenAsync(geraete.Ben);
        await AendernAsync(geraete.Anna, OFFENE, Aenderung.Topf, 1);

        Schalter().Setzen(true);
        await AuslosungTestaufbau.AbwartenAsync(reiter);

        reiter.Konflikt.IstOffen.Should().BeTrue();
        Schalter().IstAktiv.Should().BeFalse();

        RibbonToggleAktion Schalter() => reiter.RibbonZusatzGruppen.SelectMany(g => g.Aktionen)
            .SelectMany(a => a.ToggleUnterpunkte ?? []).Single(s => s.AutomationId == $"Befehlsleiste.Regel.{REGEL}");
    }

    [Fact]
    public async Task Fremd_geloeschte_Auslosung_verschwindet_beim_Neuladen()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        var reiter = await ReiterOeffnenAsync(geraete.Ben);
        await AendernAsync(geraete.Anna, OFFENE, Aenderung.Loeschen);

        await reiter.AuslosungAusfuehrenCommand.ExecuteAsync(null);

        reiter.Konflikt.Text.Should().Be("Diese Auslosung wurde inzwischen gelöscht.");
        await reiter.Konflikt.NeuLadenBefehl.ExecuteAsync(null);
        reiter.Konflikt.IstOffen.Should().BeFalse();
        reiter.DetailAktiv.Should().BeFalse();
        reiter.AusgewaehlteAuslosung.Should().BeNull();
        reiter.Auslosungen.Should().NotContain(a => a.Id == OFFENE);
    }

    [Fact]
    public async Task Geloeschte_Auslosung_aus_veralteter_Liste_gewaehlt_wird_gemeldet()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        var reiter = await ReiterOeffnenAsync(geraete.Ben);
        await AendernAsync(geraete.Anna, FERTIGE, Aenderung.Loeschen);

        reiter.AusgewaehlteAuslosung = reiter.Auslosungen.Single(a => a.Id == FERTIGE);
        await AuslosungTestaufbau.AbwartenAsync(reiter);

        reiter.Konflikt.Text.Should().Be("Diese Auslosung wurde inzwischen gelöscht.");
        reiter.DetailAktiv.Should().BeFalse();
    }

    /// <summary>Von Hand Gezogenes ist erst mit dem Abschließen gespeichert und bleibt darum bis zum Neuladen stehen.</summary>
    [Fact]
    public async Task Ziehung_von_Hand_bleibt_bei_einem_Konflikt_stehen()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        await Dienst(geraete.Anna).BearbeitenAsync(OFFENE, "Gruppen", Auslosungsart.Manuell, Gruppenposition.NachTopf, Ct);
        foreach (int team in Enumerable.Range(1, 8)) await AendernAsync(geraete.Anna, OFFENE, Aenderung.Topf, team);
        var reiter = await ReiterOeffnenAsync(geraete.Ben);
        await reiter.AuslosungAusfuehrenCommand.ExecuteAsync(null);
        reiter.HandZiehung.Laeuft.Should().BeTrue();
        AuslosungViewModelTests.ZuEndeZiehen(reiter);
        await AendernAsync(geraete.Anna, OFFENE, Aenderung.Regel);

        await reiter.HandZiehungAbschliessenCommand.ExecuteAsync(null);

        reiter.Konflikt.Text.Should().EndWith(" Deine Paarungen sind nicht gespeichert.");
        reiter.HandZiehung.IstFertig.Should().BeTrue();
        await reiter.Konflikt.NeuLadenBefehl.ExecuteAsync(null);
        reiter.HandZiehung.Laeuft.Should().BeFalse();
        reiter.IstBearbeitbar.Should().BeTrue();
    }

    // ── Hilfen ─────────────────────────────────────

    private static AuslosungService Dienst(ViewModelUmgebung geraet) => geraet.Erzeugen<AuslosungService>();

    private static Task AendernAsync(ViewModelUmgebung geraet, int id, Aenderung aenderung, int team = 1)
    {
        var dienst = Dienst(geraet);
        return aenderung switch
        {
            Aenderung.Topf          => dienst.MannschaftZuLostopfHinzufuegenAsync(id, TOPF, team, Ct),
            Aenderung.Regel         => dienst.RegelHinzufuegenOderAktivierenAsync(id, REGEL, "Regel", Ct),
            Aenderung.Kopf          => dienst.BearbeitenAsync(id, "Neuer Name", Auslosungsart.NachToepfen, Gruppenposition.NachTopf, Ct),
            Aenderung.Topfanzahl    => dienst.LostoepfeSynchronisierenAsync(id, team + 1, Ct),
            Aenderung.Losen         => dienst.AusfuehrenAsync(id, ct: Ct),
            Aenderung.Zuruecksetzen => dienst.ZuruecksetzenAsync(id, Ct),
            Aenderung.Loeschen      => dienst.LoeschenAsync(id, Ct),
            _ => dienst.ManuelleErgebnisseAbschliessenAsync(id,
                [new(null, "1. Gruppe A", null, "1. Gruppe B"), new(null, "2. Gruppe A", null, "2. Gruppe B")], Ct)
        };
    }

    private static Task TurnierAendernAsync(ViewModelUmgebung geraet) =>
        geraet.Erzeugen<LandesQuoteService>().QuotenErsetzenAsync(TURNIER, [new(1, 3)], ct: Ct);

    /// <summary>Macht das Halbfinale zur Runde mit fester Paarung.</summary>
    private async Task VorbelegungAnlegenAsync(bool mitAuslosung)
    {
        await using var context = datenbank.NeuerContext();
        int runde = RechteUmgebung.Halbfinale(TURNIER);
        await context.TurnierRunden.Where(r => r.Id == runde).ExecuteUpdateAsync(r => r.SetProperty(x => x.PaarungFestVorgegeben, true), Ct);
        await context.Spiele.Where(s => s.TurnierRundeId == runde).ExecuteDeleteAsync(Ct);
        await context.AuslosungsErgebnisse.Where(e => e.AuslosungId == FERTIGE).ExecuteDeleteAsync(Ct);
        if (mitAuslosung)
            await context.Auslosungen.Where(a => a.Id == FERTIGE)
                .ExecuteUpdateAsync(a => a.SetProperty(x => x.Status, AuslosungsStatus.Vorbereitung), Ct);
        else
            await context.Auslosungen.Where(a => a.Id == FERTIGE).ExecuteDeleteAsync(Ct);
    }

    private static async Task<TurnierlisteViewModel> VorbelegungOeffnenAsync(ViewModelUmgebung geraet)
    {
        geraet.Erzeugen<Fussballturnierverwaltung.Application.Turniere.AusgewaehlteTurnierInstanzService>().TurnierInstanzId = TURNIER;
        var seite = geraet.Erzeugen<TurnierlisteViewModel>();
        await seite.AktivierenAsync();
        await AbwartenAsync(seite);
        seite.VorbelegungVm.AusgewaehlteRunde = seite.VorbelegungVm.Runden.Single();
        await AbwartenAsync(seite);
        return seite;
    }

    private static void Belegen(TurnierlisteViewModel seite)
    {
        var belegung = seite.VorbelegungVm.Workspace!.Belegung;
        while (!belegung.BelegungVollstaendig)
            belegung.AufNaechstenFreienPlatz(belegung.VerfuegbareTeilnehmerGefiltert[0]).Should().BeTrue();
    }

    private static Task AbschliessenAsync(TurnierlisteViewModel seite) =>
        seite.VorbelegungVm.Workspace!.AbschliessenCommand.ExecuteAsync(null);

    private static Task AbwartenAsync(TurnierlisteViewModel seite) => TurnierlisteViewModelTests.HintergrundAbwartenAsync(seite);

    private static async Task<AuslosungViewModel> ReiterOeffnenAsync(ViewModelUmgebung geraet)
    {
        var turnier = await geraet.Erzeugen<TurnierInstanzService>().FindenNachIdMitRundenAsync(TURNIER, Ct);
        var reiter = geraet.Erzeugen<AuslosungViewModel>();
        await reiter.InstanzSetzenAsync(turnier);
        reiter.AusgewaehlteAuslosung = reiter.Auslosungen.Single(a => a.Id == OFFENE);
        await AuslosungTestaufbau.AbwartenAsync(reiter);
        reiter.DetailAktiv.Should().BeTrue();
        return reiter;
    }

    private sealed record Stand(List<string> Auslosungen, int Spiele, DateTime? Turnier);

    private async Task<Stand> StandAsync()
    {
        await using var context = datenbank.NeuerContext();
        var auslosungen = await context.Auslosungen.Include(a => a.Regeln).Include(a => a.Ergebnisse)
            .Include(a => a.Lostoepfe).ThenInclude(t => t.Eintraege).AsSplitQuery().OrderBy(a => a.Id).ToListAsync(Ct);
        TurnierInstanz turnier = await context.TurnierInstanzen.SingleAsync(Ct);
        return new([.. auslosungen.Select(Beschreiben)], await context.Spiele.CountAsync(Ct), turnier.GeaendertAm);
    }

    private static string Beschreiben(Auslosung a) =>
        $"{a.Id} {a.Status} {a.Name} {a.GeaendertAm:O} Töpfe {string.Join('|', a.Lostoepfe.OrderBy(t => t.Reihenfolge)
            .Select(t => string.Join(',', t.Eintraege.Select(e => e.MannschaftId).Order())))} Regeln {string.Join(',',
            a.Regeln.Where(r => r.IstAktiv).Select(r => r.Regelart).Order())} Ergebnisse {string.Join(',', a.Ergebnisse.Select(e => e.Id).Order())}";
}
