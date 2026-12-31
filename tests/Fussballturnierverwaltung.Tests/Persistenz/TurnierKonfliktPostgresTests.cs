using FluentAssertions;
using Fussballturnierverwaltung.Application.Abstraktionen;
using Fussballturnierverwaltung.Application.Konflikte;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Application.Turniere.Eingaben;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Tests.Praesentation;
using Fussballturnierverwaltung.Tests.Zugaenge;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>#656: Kopf, Runden, Übergänge und Quoten gelten als ein Stand. Ben hat die Seite „Turniere“ offen, Anna ändert
/// dasselbe Turnier.</summary>
public sealed class TurnierKonfliktPostgresTests(PostgresDatenbank datenbank) : IClassFixture<PostgresDatenbank>
{
    private const int TURNIER = Geraete.TURNIER;
    private const string MELDUNG = "^Anna hat dieses Turnier um \\d\\d:\\d\\d geändert\\. Deine Änderungen sind nicht gespeichert\\.$";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public enum Bereich { Kopf, Runden, Quoten }

    public static MatrixTheoryData<Bereich, Bereich> AlleBereiche { get; } = new(Enum.GetValues<Bereich>(), Enum.GetValues<Bereich>());

    // ── Fremde Änderung (K9) ───────────────────────

    [Theory]
    [MemberData(nameof(AlleBereiche))]
    public async Task Fremd_geaendertes_Turnier_wird_gemeldet_und_nicht_ueberschrieben(Bereich fremd, Bereich eigen)
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        var seite = await OeffnenAsync(geraete.Ben);
        await AendernAsync(geraete.Anna, fremd);
        var vorher = await StandAsync();

        await EigeneAenderungSpeichernAsync(seite, eigen);

        var konflikt = eigen == Bereich.Runden ? seite.RundenVm.Konflikt : seite.TurnierkopfVm.Konflikt;
        konflikt.Text.Should().MatchRegex(MELDUNG);
        konflikt.KannTrotzdemSpeichern.Should().BeFalse("das überschriebe alle Bereiche zugleich");
        seite.HatUngespeicherteAenderungen.Should().BeTrue("die Eingabe bleibt stehen");
        (await StandAsync()).Should().BeEquivalentTo(vorher);
    }

    [Fact]
    public async Task Fremd_geloeschtes_Turnier_wird_gemeldet_und_verschwindet_beim_Neuladen()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        var seite = await OeffnenAsync(geraete.Ben);
        await geraete.Anna.Erzeugen<TurnierInstanzService>().LoeschenAsync(TURNIER, Ct);

        await EigeneAenderungSpeichernAsync(seite, Bereich.Kopf);

        var konflikt = seite.TurnierkopfVm.Konflikt;
        konflikt.Text.Should().Be("Dieses Turnier wurde inzwischen gelöscht. Deine Änderungen sind nicht gespeichert.");
        await konflikt.NeuLadenBefehl.ExecuteAsync(null);
        konflikt.IstOffen.Should().BeFalse();
        seite.TabKoordinator.Instanzen.Should().BeEmpty();
        seite.TurnierkopfVm.FormularAktiv.Should().BeFalse();
    }

    /// <summary>Der eigene Stempel eines Teams macht das veraltete Turnier nicht zum gesehenen.</summary>
    [Fact]
    public async Task Eigenes_Turnierteam_verdeckt_die_fremde_Aenderung_nicht()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        var seite = await OeffnenAsync(geraete.Ben);
        await AendernAsync(geraete.Anna, Bereich.Kopf);
        await TeamAendernAsync(geraete.Ben);

        await EigeneAenderungSpeichernAsync(seite, Bereich.Kopf);

        seite.TurnierkopfVm.Konflikt.IstOffen.Should().BeTrue();
        (await StandAsync()).Variante.Should().Be("von Anna");
    }

    /// <summary>Dasselbe, wenn Anna genau zwischen dem Vergleich und dem Speichern des Teams geändert hätte.</summary>
    [Fact]
    public async Task Turnierteam_wartet_auf_eine_laufende_fremde_Aenderung_und_verdeckt_sie_nicht()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        var seite = await OeffnenAsync(geraete.Ben);
        Task team;
        await using (await geraete.Anna.Erzeugen<IAblaufsperre>().HaltenAsync(TURNIER, Ct))
        {
            team = Task.Run(() => TeamAendernAsync(geraete.Ben), Ct);
            await datenbank.WarteAufSperreAsync(1, team);
            await AendernAsync(geraete.Anna, Bereich.Kopf);
        }
        await team;

        await EigeneAenderungSpeichernAsync(seite, Bereich.Kopf);

        seite.TurnierkopfVm.Konflikt.IstOffen.Should().BeTrue();
        (await StandAsync()).Variante.Should().Be("von Anna");
    }

    // ── Quoten (K10) ───────────────────────────────

    [Fact]
    public async Task Gleichzeitig_gespeicherte_Koepfe_mischen_die_Quoten_nicht()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        await OeffnenAsync(geraete.Anna);
        await OeffnenAsync(geraete.Ben);
        var konflikte = new List<Konflikt>();

        await datenbank.GleichzeitigAsync("TurnierInstanzen",
            () => SpeichernAsync(geraete.Anna, "von Anna", 3), () => SpeichernAsync(geraete.Ben, "von Ben", 5));

        konflikte.Should().ContainSingle();
        var stand = await StandAsync();
        var erwartet = stand.Variante == "von Anna" ? 3 : 5;
        stand.Verbandsquoten.Should().Equal(erwartet);
        stand.Landesquoten.Should().Equal(erwartet);

        async Task SpeichernAsync(ViewModelUmgebung geraet, string variante, int quote)
        {
            try { await KopfSpeichernAsync(geraet, variante, quote); }
            catch (KonfliktException ex) { lock (konflikte) konflikte.Add(ex.Konflikt); }
        }
    }

    // ── Kein Fehlalarm (K11) ───────────────────────

    [Fact]
    public async Task Eigene_Aenderungen_nacheinander_in_allen_Bereichen_sind_kein_Konflikt()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        var seite = await OeffnenAsync(geraete.Ben);

        foreach (var bereich in new[] { Bereich.Kopf, Bereich.Runden, Bereich.Quoten, Bereich.Runden, Bereich.Kopf })
        {
            await EigeneAenderungSpeichernAsync(seite, bereich);
            KeineMeldung(seite, bereich.ToString());
        }
        await TeamAendernAsync(geraete.Ben);
        await EigeneAenderungSpeichernAsync(seite, Bereich.Kopf);
        KeineMeldung(seite, "nach dem eigenen Turnierteam");
    }

    [Fact]
    public async Task Fremde_Ergebnisse_und_Simulation_sind_kein_Konflikt_und_der_Zufallswert_bleibt()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        var seite = await OeffnenAsync(geraete.Ben);
        var spiel = (await geraete.Anna.SpieleAsync(RechteUmgebung.Gruppenphase(TURNIER)))[0];
        await geraete.Anna.Erzeugen<ITurnierInstanzRepository>().StaerkeSeedSichernAsync(TURNIER, 4711, Ct);
        await geraete.Anna.EintragenAsync(spiel.Id, 2, 1);

        await EigeneAenderungSpeichernAsync(seite, Bereich.Kopf);

        KeineMeldung(seite, "Durchführung ist nicht Definition");
        await using var context = datenbank.NeuerContext();
        (await context.TurnierInstanzen.SingleAsync(Ct)).StaerkeSeed.Should().Be(4711);
    }

    // ── Neu laden (K14) ────────────────────────────

    [Fact]
    public async Task Neu_laden_zeigt_alle_Bereiche_aus_der_Datenbank_und_danach_laesst_sich_speichern()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        await KopfSpeichernAsync(geraete.Anna, "alt", 1, gastgeber: [1, 2]);
        var seite = await OeffnenAsync(geraete.Ben);
        var (kopf, runden) = (seite.TurnierkopfVm, seite.RundenVm);
        await KopfSpeichernAsync(geraete.Anna, "von Anna", 7, gastgeber: [2, 3]);
        await RundenSpeichernAsync(geraete.Anna, "Vorrunde", ohneFinale: true);
        runden.Runden[0].Name = "von Ben";
        await EigeneAenderungSpeichernAsync(seite, Bereich.Kopf);
        kopf.Konflikt.IstOffen.Should().BeTrue();

        await kopf.Konflikt.NeuLadenBefehl.ExecuteAsync(null);

        KeineMeldung(seite, "neu geladen");
        seite.HatUngespeicherteAenderungen.Should().BeFalse();
        kopf.Variante.Should().Be("von Anna");
        kopf.TitelGastgeber.GastgeberIds().Should().BeEquivalentTo([2, 3]);
        kopf.Quoten.VerbandsQuotenZeilen.Select(q => q.Anzahl).Should().Equal(7);
        kopf.Quoten.LandesQuotenZeilen.Select(q => q.Anzahl).Should().Equal(7);
        runden.Runden.Select(r => r.Name).Should().Equal("Vorrunde", nameof(Rundenart.KoRunde));

        await EigeneAenderungSpeichernAsync(seite, Bereich.Runden);
        KeineMeldung(seite, "der geladene Stand ist jetzt der gesehene");
        (await StandAsync()).Runden.Should().Equal("von Ben", nameof(Rundenart.KoRunde));
    }

    /// <summary>Die Liste kann seit einer Stunde offen sein.</summary>
    [Fact]
    public async Task Turnier_aus_veralteter_Liste_gewaehlt_zeigt_den_neuen_Stand_ohne_Konflikt()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        var seite = geraete.Ben.Erzeugen<TurnierlisteViewModel>();
        await seite.AktivierenAsync();
        await AendernAsync(geraete.Anna, Bereich.Kopf);
        await AendernAsync(geraete.Anna, Bereich.Runden);

        seite.TabKoordinator.AusgewaehlteInstanz = seite.TabKoordinator.Instanzen.Single();
        await AbwartenAsync(seite);

        seite.TurnierkopfVm.Variante.Should().Be("von Anna");
        seite.RundenVm.Runden[0].Name.Should().Be("von Anna");
        await EigeneAenderungSpeichernAsync(seite, Bereich.Kopf);
        KeineMeldung(seite, "gesehen ist der neue Stand");
    }

    [Fact]
    public async Task Geloeschtes_Turnier_aus_veralteter_Liste_gewaehlt_wird_gemeldet()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        var seite = geraete.Ben.Erzeugen<TurnierlisteViewModel>();
        await seite.AktivierenAsync();
        await geraete.Anna.Erzeugen<TurnierInstanzService>().LoeschenAsync(TURNIER, Ct);

        seite.TabKoordinator.AusgewaehlteInstanz = seite.TabKoordinator.Instanzen.Single();
        await AbwartenAsync(seite);

        seite.TurnierkopfVm.Konflikt.Text.Should().Be("Dieses Turnier wurde inzwischen gelöscht.");
        seite.TurnierkopfVm.FormularAktiv.Should().BeFalse();
        await seite.TurnierkopfVm.Konflikt.NeuLadenBefehl.ExecuteAsync(null);
        seite.TabKoordinator.Instanzen.Should().BeEmpty();
        seite.TurnierkopfVm.Konflikt.IstOffen.Should().BeFalse();
    }

    // ── Hilfen ─────────────────────────────────────

    private static async Task<TurnierlisteViewModel> OeffnenAsync(ViewModelUmgebung geraet)
    {
        geraet.Erzeugen<AusgewaehlteTurnierInstanzService>().TurnierInstanzId = TURNIER;
        var seite = geraet.Erzeugen<TurnierlisteViewModel>();
        await seite.AktivierenAsync();
        await AbwartenAsync(seite);
        seite.TurnierkopfVm.FormularAktiv.Should().BeTrue();
        return seite;
    }

    private static async Task EigeneAenderungSpeichernAsync(TurnierlisteViewModel seite, Bereich bereich)
    {
        var (kopf, runden) = (seite.TurnierkopfVm, seite.RundenVm);
        switch (bereich)
        {
            case Bereich.Kopf: kopf.Beschreibung += "von Ben "; break;
            case Bereich.Runden: runden.Runden[0].Name = "von Ben"; runden.IsDirty = true; break;
            case Bereich.Quoten:
                kopf.Quoten.VerbandsQuotenZeilen.Add(new() { Verband = kopf.Quoten.AlleVerbaende[0], Anzahl = 4 });
                break;
        }
        if (bereich == Bereich.Runden) await runden.SpeichernCommand.ExecuteAsync(null);
        else await kopf.SpeichernCommand.ExecuteAsync(null);
        await AbwartenAsync(seite);
        (kopf.Fehlermeldung ?? runden.Fehlermeldung).Should().BeNull();
    }

    private static Task AendernAsync(ViewModelUmgebung geraet, Bereich bereich) => bereich switch
    {
        Bereich.Kopf   => KopfSpeichernAsync(geraet, "von Anna", null),
        Bereich.Runden => RundenSpeichernAsync(geraet, "von Anna"),
        _              => geraet.Erzeugen<LandesQuoteService>().QuotenErsetzenAsync(TURNIER, [new(1, 3)], ct: Ct)
    };

    private static Task KopfSpeichernAsync(ViewModelUmgebung geraet, string variante, int? quote, IReadOnlyList<int>? gastgeber = null) =>
        geraet.Erzeugen<TurnierkopfSpeicherung>().SpeichernAsync(TURNIER,
            Dienstaufrufe.Turnierkopf(TurnierStatus.Geplant) with
            {
                Variante = variante, StandardRegelwerkId = 1, GastgeberIds = gastgeber, MannschaftsartFilter = MannschaftsartFilter.Verein
            },
            new(quote is { } v ? [new(1, v)] : [], quote is { } l ? [new(1, l)] : [], null), Ct);

    private static async Task RundenSpeichernAsync(ViewModelUmgebung geraet, string ersterName, bool ohneFinale = false)
    {
        var runden = geraet.Erzeugen<RundenViewModel>();
        await runden.InstanzSetzenAsync(await geraet.Erzeugen<TurnierInstanzService>().FindenNachIdMitRundenAsync(TURNIER, Ct));
        runden.Runden[0].Name = ersterName;
        await geraet.Erzeugen<TurnierInstanzService>().RundenUndUebergaengeErsetzenAsync(
            TURNIER, [.. runden.RundenZuEingaben().SkipLast(ohneFinale ? 1 : 0)], [], Ct);
    }

    private static Task TeamAendernAsync(ViewModelUmgebung geraet) => geraet.Erzeugen<TurnierzuordnungService>()
        .AendernAsync([new(Geraete.ANNA, TURNIER, Benutzergruppe.Turnierleitung, null)], Ct);

    private static void KeineMeldung(TurnierlisteViewModel seite, string anlass) =>
        (seite.TurnierkopfVm.Konflikt.Text ?? seite.RundenVm.Konflikt.Text).Should().BeNull(anlass);

    /// <summary>Wartet, bis die angestoßenen Ladevorgänge den DbContext-Schutz wieder freigegeben haben.</summary>
    private static async Task AbwartenAsync(TurnierlisteViewModel seite)
    {
        for (int i = 0; i < 5; i++)
            await seite.TabKoordinator.SequenziellMitDbContextSchutzAsync(() => Task.CompletedTask);
    }

    private sealed record Stand(
        string Variante, string Beschreibung, DateTime? GeaendertAm, List<string> Runden, List<int> Verbandsquoten, List<int> Landesquoten);

    private async Task<Stand> StandAsync()
    {
        await using var context = datenbank.NeuerContext();
        TurnierInstanz turnier = await context.TurnierInstanzen.Include(t => t.Runden).Include(t => t.VerbandsQuoten)
            .Include(t => t.LandesQuoten).SingleAsync(Ct);
        return new(turnier.Variante, turnier.Beschreibung, turnier.GeaendertAm,
            [.. turnier.Runden.OrderBy(r => r.Reihenfolge).Select(r => r.Name)],
            [.. turnier.VerbandsQuoten.Select(q => q.Anzahl)], [.. turnier.LandesQuoten.Select(q => q.Anzahl)]);
    }
}
