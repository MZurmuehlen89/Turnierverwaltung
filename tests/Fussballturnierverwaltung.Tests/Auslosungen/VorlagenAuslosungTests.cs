using FluentAssertions;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Ranglisten;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Seed.Daten;
using static Fussballturnierverwaltung.Tests.Auslosungen.AuslosungTestdaten;

namespace Fussballturnierverwaltung.Tests.Auslosungen;

/// <summary>Auslosungen in der Form der Turniervorlagen (#774, Hebel 4 aus #732): Ligaphase der UEFA-Wettbewerbe, DFB-Pokal
/// mit Profi- und Amateurtopf, Klub-WM-Pool und Kontingent der 2. Bundesliga — die Fachprüfungen, die vorher die
/// GUI-Tests über Datenbankabfragen und Bildschirmzeilen machten. Aufbau wie die Automatik der App
/// (<see cref="LostopfVorbelegung"/>, <see cref="Teilnehmerpool"/>), gelost wird mit <see cref="Losverfahren"/>.
/// Geprüft werden Invarianten, keine festen Ziehungen.</summary>
public class VorlagenAuslosungTests
{
    private static readonly IReadOnlyDictionary<int, string> _ohneGruppen = new Dictionary<int, string>();

    // ── Ligaphase der UEFA-Klubwettbewerbe (TopfLigaTests) ───────────────────

    private const int TEAMS = 36;
    private const int MAX_GEGNER_JE_LAND = 2;

    /// <summary>36 Vereine aus sieben Ländern, reihum in die Rangliste: Bei höchstens zwei Gegnern je Land braucht
    /// ein Team in der Champions League mindestens vier fremde Länder.</summary>
    private static readonly int[] _vereineJeLand = [6, 6, 6, 6, 6, 3, 3];

    /// <summary>Land je Verein; die Id eines Vereins ist sein Ranglistenplatz (1…36).</summary>
    private static Dictionary<int, int> LaenderReihum()
    {
        var uebrig = _vereineJeLand.ToArray();
        var land = new Dictionary<int, int>();
        for (int id = 1; id <= TEAMS; id++)
        {
            int index = Enumerable.Range(0, uebrig.Length).Where(l => uebrig[l] > 0).Skip((id - 1) % uebrig.Count(n => n > 0)).First();
            land[id] = index + 1;
            uebrig[index]--;
        }
        return land;
    }

    [Theory]
    [InlineData(4, 2, 1)]
    [InlineData(4, 2, 2)]
    [InlineData(4, 2, 3)]
    [InlineData(6, 1, 1)]
    [InlineData(6, 1, 2)]
    [InlineData(6, 1, 3)]
    public void Ligaphase_HaeltDieRegelnEin(int toepfe, int gegnerJeTopf, int startwert)
    {
        var land = LaenderReihum();
        var rang = land.Keys.ToDictionary(id => id, id => id);
        var verteilt = LostopfVorbelegung.Verteilen([.. land.Keys], rang, toepfe);
        var lostoepfe = verteilt.Select((ids, i) => Topf(i + 1, [.. ids.Select(id => Eintrag(Team(id, land[id])))])).ToList();
        var regeln = new RegelKontext(true, false, false, false, false, false, false);
        int gegner = toepfe * gegnerJeTopf;
        var topfVon = verteilt.SelectMany((ids, t) => ids.Select(id => (id, t))).ToDictionary(e => e.id, e => e.t);

        var paarungen = Losverfahren.Ausloesen(
            NeueAuslosung(Rundenart.TopfLiga, Auslosungsart.TopfZuordnung, lostoepfe, gegnerJeTopf: gegnerJeTopf),
            new LosVorbereitung(regeln, _ohneGruppen, new Dictionary<int, int>()), new Random(startwert));

        paarungen.Should().HaveCount(TEAMS * gegner / 2);
        paarungen.SelectMany(p => new[] { p.HeimMannschaftId!.Value, p.AuswaertsMannschaftId!.Value }).Distinct()
            .Should().BeEquivalentTo(land.Keys);
        paarungen.Select(p => (Math.Min(p.HeimMannschaftId!.Value, p.AuswaertsMannschaftId!.Value),
                Math.Max(p.HeimMannschaftId.Value, p.AuswaertsMannschaftId.Value)))
            .Should().OnlyHaveUniqueItems("in der Ligaphase trifft jedes Paar höchstens einmal aufeinander");
        foreach (int team in land.Keys)
            TeamPruefen(team, paarungen, land, topfVon, gegner, gegnerJeTopf);
    }

    #pragma warning disable S107 // Prüfhelfer: Zustand des Turniers als benannte Parameter statt eines Datenobjekts (#517)
    private static void TeamPruefen(int team, IReadOnlyList<AuslosungsErgebnis> paarungen,
        IReadOnlyDictionary<int, int> land, IReadOnlyDictionary<int, int> topfVon, int gegner, int gegnerJeTopf)
    #pragma warning restore S107
    {
        var heim = paarungen.Where(p => p.HeimMannschaftId == team).Select(p => p.AuswaertsMannschaftId!.Value).ToList();
        var auswaerts = paarungen.Where(p => p.AuswaertsMannschaftId == team).Select(p => p.HeimMannschaftId!.Value).ToList();
        var alle = heim.Concat(auswaerts).ToList();

        alle.Should().HaveCount(gegner, "Team {0}", team);
        heim.Should().HaveCount(gegner / 2, "Team {0} spielt die Hälfte zu Hause", team);
        alle.GroupBy(g => topfVon[g]).Should().HaveCount(topfVon.Values.Distinct().Count(), "Team {0} hat Gegner aus jedem Topf", team)
            .And.OnlyContain(t => t.Count() == gegnerJeTopf, "Team {0}: {1} Gegner je Topf", team, gegnerJeTopf);
        alle.Should().NotContain(g => land[g] == land[team], "Team {0} trifft auf keinen Verein aus dem eigenen Land", team);
        alle.GroupBy(g => land[g]).Should().OnlyContain(l => l.Count() <= MAX_GEGNER_JE_LAND,
            "Team {0} hat höchstens {1} Gegner aus demselben Land", team, MAX_GEGNER_JE_LAND);
    }

    // ── DFB-Pokal: Profi- und Amateurtopf (DfbPokalTests) ────────────────────

    private const int PROFIGRENZE = 2;

    /// <summary>64 Teams nach Ranglistenplatz = Id: Bundesliga 1–18, 2. Bundesliga 19–36, 3. Liga 37–56, darunter
    /// vier Regionalliga-Teams — wie die Ligapyramide der Vorlage, Profigrenze 2. Bundesliga.</summary>
    private static Rangliste Pyramide() => new()
    {
        ProfigrenzeSpielklasse = PROFIGRENZE,
        Abschnitte =
        [
            new RanglistenAbschnitt { Name = "Bundesliga", Spielklasse = 1, BisPlatz = 18 },
            new RanglistenAbschnitt { Name = "2. Bundesliga", Spielklasse = 2, BisPlatz = 36 },
            new RanglistenAbschnitt { Name = "3. Liga", Spielklasse = 3, BisPlatz = 56 },
            new RanglistenAbschnitt { Name = "Regionalliga", Spielklasse = 4, BisPlatz = 64 },
        ],
        Eintraege = [.. Enumerable.Range(1, 64).Select(id => new RanglistenEintrag { MannschaftId = id, Rang = id })],
    };

    private static List<AuslosungsErgebnis> PokalAusloesen(
        RegelKontext regeln, int startwert, IReadOnlyList<IReadOnlyList<int>> toepfe) =>
        Losverfahren.Ausloesen(
            NeueAuslosung(Rundenart.KoRunde, Auslosungsart.NachToepfen,
                toepfe.Select((ids, i) => Topf(i + 1, [.. ids.Select(id => Eintrag(Team(id)))]))),
            new LosVorbereitung(regeln, _ohneGruppen, new Dictionary<int, int>()), new Random(startwert));

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Pokal_AmateurtopfDaheim_ZweiteRundeNachSpielklasse(int startwert)
    {
        var spielklassen = Spielklassen.Aus(Pyramide());
        var rang = Enumerable.Range(1, 64).ToDictionary(id => id, id => id);
        Func<int, bool> istProfi = id => spielklassen.Klasse(id) <= PROFIGRENZE;

        // 1. Runde: gleich große Töpfe nach Rang, der ganze untere Topf spielt zu Hause
        var erste = LostopfVorbelegung.Verteilen([.. rang.Keys], rang, 2);
        var amateurtopf = erste[1];
        amateurtopf.Should().HaveCount(32);
        amateurtopf.Should().Contain(id => istProfi(id), "36 Profis passen nicht in einen Topf mit 32 Plätzen – die schwächsten Zweitligisten landen im Amateurtopf");
        var ersteRunde = PokalAusloesen(new RegelKontext(false, false, false, false, false, false, false, null, true), startwert, erste);
        ersteRunde.Should().HaveCount(32);
        ersteRunde.Select(p => p.HeimMannschaftId!.Value).Should().BeEquivalentTo(amateurtopf, "in der 1. Runde spielt der Amateurtopf zu Hause");

        // Sieger: bei geraden Paarungen der Gastgeber, bei ungeraden der Gast – Profis und Amateure bleiben gemischt
        var sieger = ersteRunde.Select(p => (p.PaarungsNummer % 2 == 0 ? p.HeimMannschaftId : p.AuswaertsMannschaftId)!.Value).ToList();

        // 2. Runde: Töpfe nach Spielklasse, ungleich groß; jeder Amateur trifft einen Profi und hat Heimrecht
        var zweite = LostopfVorbelegung.NachProfigrenzeVerteilen(sieger, rang, spielklassen);
        int profis = sieger.Count(istProfi);
        int amateure = sieger.Count - profis;
        zweite[0].Should().HaveCount(profis, "Topf 1 ist der Profitopf");
        zweite[1].Should().HaveCount(amateure, "Topf 2 ist der Amateurtopf");
        profis.Should().BePositive();
        amateure.Should().BePositive();

        var zweiteRunde = PokalAusloesen(new RegelKontext(false, false, false, false, false, false, false, spielklassen), startwert, zweite);

        var gemischt = zweiteRunde.Where(p => istProfi(p.HeimMannschaftId!.Value) != istProfi(p.AuswaertsMannschaftId!.Value)).ToList();
        gemischt.Should().HaveCount(Math.Min(profis, amateure), "Amateure treffen auf Profis, solange beide Töpfe Teams haben");
        gemischt.Should().OnlyContain(p => !istProfi(p.HeimMannschaftId!.Value), "der Amateur hat Heimrecht gegen den Profi");
    }

    // ── Klub-WM: Pool erfüllt jede Verbandsquote (KlubWmTests) ───────────────

    private static readonly (int Verband, string Name, int Quote, int Vereine)[] _verbaende =
    [
        (1, "UEFA", 12, 30), (2, "CONMEBOL", 6, 20), (3, "CONCACAF", 5, 20), (4, "AFC", 4, 20), (5, "CAF", 4, 20), (6, "OFC", 1, 3),
    ];

    private static (Teilnehmerpool Pool, Dictionary<int, int> VerbandJeVerein) KlubWmPool(bool ohneOfc = false)
    {
        var kandidaten = new List<AuswahlKandidat>();
        var verbandsquoten = new List<VerbandsKontingent>();
        int id = 1;
        foreach (var (verband, name, quote, alleVereine) in _verbaende)
        {
            int vereine = ohneOfc && name == "OFC" ? 0 : alleVereine;
            var ids = Enumerable.Range(id, vereine).ToList();
            id += vereine;
            kandidaten.AddRange(ids.Select(i => new AuswahlKandidat(i, $"Verein {i}", 1000 + i, verband)));
            verbandsquoten.Add(new VerbandsKontingent(verband, name, quote,
                new Rangliste { Eintraege = [.. ids.Select((i, r) => new RanglistenEintrag { MannschaftId = i, Rang = r + 1 })] }));
        }
        var pool = new Teilnehmerpool(new Kontingentvorgabe([], verbandsquoten), kandidaten, 32, new Dictionary<int, int>(), []);
        return (pool, kandidaten.ToDictionary(k => k.MannschaftId, k => k.VerbandId!.Value));
    }

    [Fact]
    public void KlubWm_PoolErfuelltJedeVerbandsquote_AutomatikBefuelltDieToepfeMitGenauDemPool()
    {
        var (pool, verbandJeVerein) = KlubWmPool();

        var vorschlag = pool.Vorschlagen([]);

        pool.Stand(vorschlag).Erfuellt.Should().BeTrue("jeder Verband hat genug Vereine in seiner Rangliste");
        pool.Stand(vorschlag).Maengel.Should().BeEmpty();
        vorschlag.GroupBy(v => verbandJeVerein[v]).ToDictionary(g => g.Key, g => g.Count())
            .Should().BeEquivalentTo(_verbaende.ToDictionary(v => v.Verband, v => v.Quote));

        var toepfe = LostopfVorbelegung.Verteilen([.. vorschlag], vorschlag.ToDictionary(v => v, v => v), 4);
        toepfe.Should().HaveCount(4).And.OnlyContain(t => t.Count == 8);
        toepfe.SelectMany(t => t).Should().BeEquivalentTo(vorschlag, "die Töpfe enthalten genau den Pool");
    }

    [Fact]
    public void KlubWm_VerbandOhneVereine_Quote_FehltImStand()
    {
        var (pool, _) = KlubWmPool(ohneOfc: true);

        var stand = pool.Stand(pool.Vorschlagen([]));

        stand.Erfuellt.Should().BeFalse();
        stand.Maengel.Should().NotBeEmpty();
    }

    // ── Kontingent der 2. Bundesliga (KontingentBefuellenTests) ──────────────

    [Fact]
    public void Kontingent_BefuelltGenauDieVereineDerSpielklasse()
    {
        var pyramide = Pyramide();
        var kandidaten = Enumerable.Range(1, 64).Select(id => new AuswahlKandidat(id, $"Verein {id}", 1, 1)).ToList();
        var quoten = new Kontingentvorgabe([new LandesKontingent(1, "Deutschland", 18, Spielklasse: 2, AbPlatz: 1, pyramide)], []);
        var pool = new Teilnehmerpool(quoten, kandidaten, 18, new Dictionary<int, int>(), []);

        var vorschlag = pool.Vorschlagen([]);

        vorschlag.Should().BeEquivalentTo(Enumerable.Range(19, 18), "die Pyramide hat 18 Plätze in der 2. Bundesliga");
        pool.Stand(vorschlag).Maengel.Should().BeEmpty("der Pool erfüllt das Kontingent");
    }

    // ── Copa América mit Gästen (#373) ───────────────────────────────────────

    [Fact]
    public void CopaVorlage_AutomatikNimmtZehnConmebolUndSechsConcacaf_PoolOhneMangel()
    {
        var verbaende = VerbaendeSeedDaten.Erstellen().Select((v, i) => (v.Kurzname, Id: i + 1))
            .ToDictionary(v => v.Kurzname, v => v.Id);
        var vorlage = TurnierVorlagenSeedDaten.Erstellen(verbandLookup: verbaende)
            .Single(v => v.Name == "Copa América" && v.Variante == "16 Teams · 2016/2024");
        var filter = new Verband { Id = vorlage.VerbandId!.Value, Kurzname = "CONMEBOL" };
        // Je Verband zwölf Nationalmannschaften in der Reihenfolge ihrer Rangliste.
        var kandidaten = new[] { verbaende["CONMEBOL"], verbaende["CONCACAF"] }
            .SelectMany(v => Enumerable.Range(1, 12).Select(i => new AuswahlKandidat(v * 100 + i, $"Team {v}-{i:00}", v * 100 + i, v)))
            .ToList();
        static Rangliste Liste(int verbandId) => new()
        {
            Eintraege = [.. Enumerable.Range(1, 12).Select(i => new RanglistenEintrag { MannschaftId = verbandId * 100 + i, Rang = i })],
        };
        var quoten = new Kontingentvorgabe([],
            [.. vorlage.VerbandsQuoten.Select(q => new VerbandsKontingent(q.VerbandId, "Verband", q.Anzahl,
                Liste(q.VerbandId), Gastregel.IstGast(filter, vorlage.LandId, q.VerbandId)))]);
        var pool = new Teilnehmerpool(quoten, kandidaten, 16, new Dictionary<int, int>(), []);

        var vorschlag = pool.Vorschlagen([]);

        vorschlag.Count(id => id / 100 == verbaende["CONMEBOL"]).Should().Be(10);
        vorschlag.Count(id => id / 100 == verbaende["CONCACAF"]).Should().Be(6);
        pool.Stand([.. vorschlag]).Erfuellt.Should().BeTrue();
    }
}
