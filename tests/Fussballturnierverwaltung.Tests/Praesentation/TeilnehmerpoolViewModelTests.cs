using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Ranglisten;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Zustandslogik des Teilnehmerpools ohne Oberfläche (#782): was die GUI-Szenarien <c>Teilnehmerpool</c> und
/// <c>QuoteFilter</c> bisher mit App, Klicks und PostgreSQL geprüft haben — Stand der Quoten, genau eine Meldung bei
/// einem Mangel, die Freigabe der Automatik, „Neu vorbelegen“ und der Klick auf eine Quote. Das Eltern-ViewModel ist
/// eine Attrappe, die nur merkt, welche Mannschaften ihren Topf verlassen. Quote: 2 Vereine aus Deutschland in einer
/// Runde mit 4 Plätzen.</summary>
public class TeilnehmerpoolViewModelTests
{
    private const string DEUTSCHLAND = "Deutschland";
    private const string SCHOTTLAND = "Schottland";

    [Fact]
    public async Task Vorschlag_ErfuelltDieQuote_UndZeigtStandJeLandUndGesamt()
    {
        using var umgebung = new ViewModelUmgebung();
        var (pool, _) = await PoolZeigenAsync(umgebung);

        pool.Aktiv.Should().BeTrue();
        pool.Erfuellt.Should().BeTrue("der Vorschlag erfüllt die Quote");
        pool.PoolAnzahl.Should().Be(4);
        pool.MaengelText.Should().BeEmpty();
        pool.ReiterText.Should().Be("Teilnehmerpool");
        pool.HatUngespeicherteAenderungen.Should().BeFalse("der Vorschlag ist keine Änderung");
        Stand(pool, DEUTSCHLAND).Should().Be("2 / 2");
        Stand(pool, "Gesamt").Should().Be("4 / 4");
    }

    [Fact]
    public async Task Herausnehmen_VerletztDieQuoteMitGenauEinerMeldung_AufnehmenErfuelltSieWieder()
    {
        using var umgebung = new ViewModelUmgebung();
        var (pool, _) = await PoolZeigenAsync(umgebung);
        var deutscher = ImPool(pool, DEUTSCHLAND)[0];

        await pool.HerausnehmenAsync([deutscher]);

        pool.Erfuellt.Should().BeFalse("die Automatik wartet, bis der Pool seine Quote erfüllt");
        pool.HatMaengel.Should().BeTrue();
        pool.Stand!.Maengel.Should().ContainSingle("was dem Pool fehlt, steht nur einmal da (#593)")
            .Which.Should().Be("Deutschland: 1 Mannschaft fehlt");
        pool.ReiterText.Should().Be("Teilnehmerpool – Quoten offen");
        pool.HatUngespeicherteAenderungen.Should().BeTrue("ein Reiterwechsel fragt dann nach");
        Stand(pool, "Gesamt").Should().Be("3 / 4");

        await pool.AufnehmenAsync([deutscher]);

        pool.Erfuellt.Should().BeTrue();
        pool.HatUngespeicherteAenderungen.Should().BeFalse("der Pool gleicht wieder dem Vorschlag");
    }

    [Fact]
    public async Task NeuVorbelegen_StelltDenVorschlagWiederHer()
    {
        using var umgebung = new ViewModelUmgebung();
        var (pool, _) = await PoolZeigenAsync(umgebung);
        await pool.HerausnehmenAsync([ImPool(pool, DEUTSCHLAND)[0]]);
        pool.Erfuellt.Should().BeFalse();

        await pool.NeuVorbelegenCommand.ExecuteAsync(null);

        pool.Erfuellt.Should().BeTrue();
        pool.PoolAnzahl.Should().Be(4);
        pool.HatUngespeicherteAenderungen.Should().BeFalse();
    }

    [Fact]
    public async Task OhneBearbeitbarkeit_IstTauschenWirkungslos_UndNeuVorbelegenGesperrt()
    {
        using var umgebung = new ViewModelUmgebung();
        var (pool, _) = await PoolZeigenAsync(umgebung);
        pool.BearbeitbarSetzen(false);

        await pool.HerausnehmenAsync([ImPool(pool, DEUTSCHLAND)[0]]);

        pool.PoolAnzahl.Should().Be(4);
        pool.NeuVorbelegenCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task Herausnehmen_EinerEingelegtenMannschaft_NimmtSieAuchAusIhremTopf()
    {
        using var umgebung = new ViewModelUmgebung();
        var (pool, eltern) = await PoolZeigenAsync(umgebung, eingelegt: true);
        var eingelegte = ImPool(pool, DEUTSCHLAND).Single(t => t.Name == "Deutsch 1");

        await pool.HerausnehmenAsync([eingelegte]);

        eltern.Herausgenommen.Should().Equal(eingelegte.MannschaftId!.Value);
    }

    [Fact]
    public async Task Verschieben_InDieselbeListe_AendertNichts_InDieAndereTauscht()
    {
        using var umgebung = new ViewModelUmgebung();
        var (pool, _) = await PoolZeigenAsync(umgebung);
        var deutscher = ImPool(pool, DEUTSCHLAND)[0];

        await pool.VerschiebenAsync([deutscher], vonPool: true, nachPool: true);
        pool.PoolAnzahl.Should().Be(4);

        await pool.VerschiebenAsync([deutscher], vonPool: true, nachPool: false);
        pool.PoolAnzahl.Should().Be(3);

        await pool.TauschenAsync(ausPool: false, [deutscher]);
        pool.PoolAnzahl.Should().Be(4);
    }

    [Fact]
    public async Task Bearbeitbar_ZeigtDenStandDesElternViewModels()
    {
        using var umgebung = new ViewModelUmgebung();
        var (pool, _) = await PoolZeigenAsync(umgebung);
        pool.Bearbeitbar.Should().BeTrue();

        pool.BearbeitbarSetzen(false);

        pool.Bearbeitbar.Should().BeFalse();
    }

    [Fact]
    public async Task QuoteAnklicken_FiltertBeideListenAufDasLand_ZweiterKlickHebtAuf()
    {
        using var umgebung = new ViewModelUmgebung();
        var (pool, _) = await PoolZeigenAsync(umgebung);

        Quote(pool, DEUTSCHLAND).Umschalten!.Execute(null);

        Quote(pool, DEUTSCHLAND).IstAktiv.Should().BeTrue();
        pool.WeitereVerfuegbar.Should().NotBeEmpty()
            .And.OnlyContain(z => z.Teilnehmer.LandName == DEUTSCHLAND);
        pool.Gruppen.SelectMany(g => g).Should().OnlyContain(z => z.Teilnehmer.LandName == DEUTSCHLAND);

        Quote(pool, DEUTSCHLAND).Umschalten!.Execute(null);

        Quote(pool, DEUTSCHLAND).IstAktiv.Should().BeFalse("der zweite Klick hebt den Filter auf");
        pool.WeitereVerfuegbar.Should().Contain(z => z.Teilnehmer.LandName == SCHOTTLAND);
    }

    // Mit Landesquote für das Gastland gruppiert der Pool nach Land.
    [Theory]
    [InlineData(false, "Nordamerika (Gäste)  ·  2/1")]
    [InlineData(true, "USA (Gäste)  ·  2/1")]
    public async Task Gastquote_IstAlsGaesteBeschriftet_UndUeberzaehligeStehenNichtAufFreiemPlatz(bool mitLandesquote, string kopf)
    {
        using var umgebung = new ViewModelUmgebung();
        var heim = new Verband { Name = "Südamerika", Kurzname = "CONMEBOL" };
        var gast = new Verband { Name = "Nordamerika", Kurzname = "CONCACAF" };
        var brasilien = new Land { Name = "Brasilien", Verband = heim };
        var usa = new Land { Name = "USA", Verband = gast };
        List<Mannschaft> teams =
        [
            new() { Name = "Brasilien", Land = brasilien }, new() { Name = "USA", Land = usa }, new() { Name = "Mexiko", Land = usa },
        ];
        TurnierInstanz turnier = null!;
        TurnierRunde runde = null!;
        umgebung.Vorbereiten(ctx =>
        {
            ctx.Mannschaften.AddRange(teams);
            turnier = ViewModelTestdaten.Turnier(ctx);
            turnier.Verband = heim;
            runde = new TurnierRunde { Name = "Gruppenphase", Reihenfolge = 1, EingangsMannschaftsanzahl = 3 };
            turnier.Runden.Add(runde);
            turnier.VerbandsQuoten.Add(new VerbandsQuote { Verband = gast, Anzahl = 1 });
            if (mitLandesquote)
            {
                turnier.MannschaftsartFilter = MannschaftsartFilter.Verein; // sonst zählen Landesquoten nicht
                turnier.LandesQuoten.Add(new LandesQuote { Land = usa, Anzahl = 1 });
            }
        });
        var auslosung = new Auslosung { Id = 1, TurnierInstanzId = turnier.Id, TurnierRundeId = runde.Id, TurnierRunde = runde };
        var pool = new TeilnehmerpoolViewModel(new Eltern(), umgebung.Erzeugen<TeilnehmerpoolVorbelegung>());
        pool.BearbeitbarSetzen(true);
        await pool.ZeigenAsync(
            auslosung,
            [.. teams.Select(t => TeilnehmerAnzeige.AusMannschaft(t) with { VerbandName = t.Land.Verband.Name })],
            null, MannschaftsartFilter.Alle);

        await pool.AufnehmenAsync([.. pool.WeitereVerfuegbar.Select(z => z.Teilnehmer)]);

        pool.Gruppen.Select(g => g.Kopf).Should().Contain(kopf);
        Stand(pool, "Nordamerika (Gäste)").Should().Be("2 / 1");
        pool.Stand!.Maengel.Should().Equal("Nordamerika (Gäste): 1 Mannschaft zu viel");
    }

    private static QuoteAnzeige Quote(TeilnehmerpoolViewModel pool, string name) =>
        pool.Quoten.Eintraege.Single(q => q.Name == name);

    private static string Stand(TeilnehmerpoolViewModel pool, string name) => Quote(pool, name).AnzeigeText;

    private static IReadOnlyList<TeilnehmerAnzeige> ImPool(TeilnehmerpoolViewModel pool, string land) =>
        [.. pool.Gruppen.SelectMany(g => g).Select(z => z.Teilnehmer).Where(t => t.LandName == land)];

    /// <summary>Legt das Turnier mit Quote an und zeigt den Pool seiner ersten Runde: 3 deutsche und 3 schottische
    /// Vereine, in der Rangliste der Automatik die schottischen vorn. Der Vorschlag nimmt also 2 Deutsche nach der Quote
    /// und 2 Schotten auf die freien Plätze. <paramref name="eingelegt"/>: der beste deutsche Verein liegt schon in Topf 1.</summary>
    private static async Task<(TeilnehmerpoolViewModel Pool, Eltern Eltern)> PoolZeigenAsync(
        ViewModelUmgebung umgebung, bool eingelegt = false)
    {
        var deutschland = new Land { Name = DEUTSCHLAND };
        var schottland = new Land { Name = SCHOTTLAND };
        List<Mannschaft> vereine =
        [
            .. Enumerable.Range(1, 3).Select(i => new Mannschaft { Name = $"Schottisch {i}", Land = schottland }),
            .. Enumerable.Range(1, 3).Select(i => new Mannschaft { Name = $"Deutsch {i}", Land = deutschland })
        ];
        TurnierInstanz turnier = null!;
        TurnierRunde runde = null!;
        Rangliste rangliste = null!;
        umgebung.Vorbereiten(ctx =>
        {
            ctx.Mannschaften.AddRange(vereine);
            rangliste = ViewModelTestdaten.RanglisteAnlegen(ctx, "Vereinsrangliste", RanglistenArt.Mannschaften);
            for (int i = 0; i < vereine.Count; i++)
                rangliste.Eintraege.Add(new RanglistenEintrag { Mannschaft = vereine[i], Rang = i + 1 });

            deutschland.Rangliste = rangliste; // die Quote des Landes wird aus seiner Rangliste besetzt

            turnier = ViewModelTestdaten.Turnier(ctx);
            turnier.MannschaftsartFilter = MannschaftsartFilter.Verein;
            runde = new TurnierRunde
            {
                Name = "Ligaphase", Reihenfolge = 1, Rundenart = Rundenart.Gruppenphase,
                EingangsMannschaftsanzahl = 4, AusgangsMannschaftsanzahl = 2
            };
            turnier.Runden.Add(runde);
            ctx.LandesQuoten.Add(new LandesQuote { TurnierInstanz = turnier, Land = deutschland, Anzahl = 2 });
        });

        var auslosung = new Auslosung { Id = 1, TurnierInstanzId = turnier.Id, TurnierRundeId = runde.Id, TurnierRunde = runde };
        if (eingelegt)
        {
            var topf = new Lostopf { Name = "Topf 1" };
            topf.Eintraege.Add(new LostopfEintrag { MannschaftId = vereine.Single(v => v.Name == "Deutsch 1").Id });
            auslosung.Lostoepfe.Add(topf);
        }

        var eltern = new Eltern();
        var pool = new TeilnehmerpoolViewModel(eltern, umgebung.Erzeugen<TeilnehmerpoolVorbelegung>());
        pool.BearbeitbarSetzen(true);
        await pool.ZeigenAsync(
            auslosung, [.. vereine.Select(TeilnehmerAnzeige.AusMannschaft)], rangliste.Id, MannschaftsartFilter.Verein);
        return (pool, eltern);
    }

    private sealed class Eltern : ITeilnehmerpoolKontext
    {
        public List<int> Herausgenommen { get; } = [];

        public Task PoolGeaendertAsync(IReadOnlyCollection<int> herausgenommen)
        {
            Herausgenommen.AddRange(herausgenommen);
            return Task.CompletedTask;
        }
    }
}
