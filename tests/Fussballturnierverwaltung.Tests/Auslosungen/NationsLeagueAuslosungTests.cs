using FluentAssertions;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Enums;
using static Fussballturnierverwaltung.Tests.Auslosungen.AuslosungTestdaten;

namespace Fussballturnierverwaltung.Tests.Auslosungen;

/// <summary>Auslosungen der Vorlage „UEFA Nations League Liga A“ (#775, Hebel 4 aus #732) — die Fachprüfungen der
/// GUI-Tests <c>NachSetzlisteTests</c> und <c>GruppensiegerGegenZweiteTests</c>: Gruppenphase nach Setzliste (die
/// Gesetzten führen die Gruppen A–D der Reihe nach an), Viertelfinale „Gruppensieger gegen Zweite“ mit Hin- und
/// Rückspiel (der Gruppensieger hat im Rückspiel Heimrecht) und „Nach Setzliste“ (kein Gesetzter trifft auf einen
/// anderen). Gelost wird mit <see cref="Losverfahren"/>; geprüft werden Invarianten, keine festen Ziehungen.</summary>
public class NationsLeagueAuslosungTests
{
    private static readonly IReadOnlyDictionary<int, string> _ohneGruppen = new Dictionary<int, string>();
    private static readonly string[] _gruppen = ["A", "B", "C", "D"];

    /// <summary>Die wirksamen Regeln wie <c>AuslosungsVorbereitung</c> sie ermittelt: „Keine gleiche Gruppe“ wirkt bei
    /// „Gruppensieger vs. Zweite“ immer, die übrigen nur, wenn sie an der Auslosung aktiv sind.</summary>
    private static RegelKontext Regeln(Auslosung auslosung, bool mitRueckspiel = false)
    {
        bool Wirkt(AuslosungsRegelArt art) =>
            AuslosungsRegelKompatibilitaet.Wirkt(art, auslosung, auslosung.TurnierRunde?.Rundenart);
        return new RegelKontext(
            Wirkt(AuslosungsRegelArt.KeinGleichesLand), Wirkt(AuslosungsRegelArt.KeineGleicheGruppe),
            Wirkt(AuslosungsRegelArt.HeimrechtNachLos), Wirkt(AuslosungsRegelArt.HeimrechtNachSetzliste),
            Wirkt(AuslosungsRegelArt.FreilosMoeglich), Wirkt(AuslosungsRegelArt.Konfoederationsverteilung), mitRueckspiel);
    }

    private static Auslosung MitRegel(Auslosung auslosung, AuslosungsRegelArt art)
    {
        auslosung.Regeln.Add(new AuslosungsRegel { Regelart = art, Beschreibung = art.ToString(), IstAktiv = true });
        return auslosung;
    }

    private static LostopfEintrag Platzhalter(int id, string name) => new() { Id = id, PlatzhalterName = name };

    private static List<AuslosungsErgebnis> Ausloesen(Auslosung auslosung, RegelKontext regeln, int startwert) =>
        Losverfahren.Ausloesen(auslosung, new LosVorbereitung(regeln, _ohneGruppen, new Dictionary<int, int>()), new Random(startwert));

    // ── Gruppenphase nach Setzliste (NachSetzlisteTests) ──────────────────────

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Gruppenphase_NachSetzliste_GesetzteFuehrenDieGruppenInReihenfolgeAn(int startwert)
    {
        // 16 Teams in Ranglistenreihenfolge; Topf 1 (Plätze 1–4) ist die Setzliste, die übrigen Töpfe je 4 Teams
        var toepfe = Enumerable.Range(0, 4).Select(t => Topf(t + 1,
            [.. Enumerable.Range(t * 4 + 1, 4).Select(id => Eintrag(Team(id)))])).ToList();

        var auslosung = NeueAuslosung(Rundenart.Gruppenphase, Auslosungsart.NachSetzliste, toepfe, gruppenAnzahl: 4);
        var ergebnisse = Ausloesen(auslosung, Regeln(auslosung), startwert);

        var gruppen = ergebnisse.GroupBy(e => e.PaarungsNummer).OrderBy(g => g.Key)
            .Select(g => g.Select(e => e.HeimMannschaftId!.Value).ToList()).ToList();
        gruppen.Should().HaveCount(4);
        gruppen.SelectMany(g => g).Should().BeEquivalentTo(Enumerable.Range(1, 16));
        for (int i = 0; i < 4; i++)
        {
            gruppen[i].Should().HaveCount(4);
            gruppen[i].Should().Contain(i + 1, "Topf 1 belegt die Gruppen A–D in Setzreihenfolge");
            gruppen[i].Count(id => id <= 4).Should().Be(1, "je Gruppe genau ein Gesetzter");
        }
    }

    // ── Viertelfinale (GruppensiegerGegenZweiteTests, NachSetzlisteTests) ─────

    private static List<Lostopf> SiegerUndZweite() =>
    [
        Topf(1, [.. _gruppen.Select((g, i) => Platzhalter(i + 1, $"1. Gruppe {g}"))]),
        Topf(2, [.. _gruppen.Select((g, i) => Platzhalter(i + 11, $"2. Gruppe {g}"))]),
    ];

    private static string Gruppe(string? platzhalter) => GruppenHerkunft.AusPlatzhalter(platzhalter)!.Value.Gruppe;

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Viertelfinale_GruppensiegerGegenZweite_SiegerHatImRueckspielHeimrecht(int startwert)
    {
        var auslosung = MitRegel(
            NeueAuslosung(Rundenart.KoRunde, Auslosungsart.GruppensiegerGegenGruppenzweite, SiegerUndZweite()),
            AuslosungsRegelArt.HeimrechtNachSetzliste);
        var ergebnisse = Ausloesen(auslosung, Regeln(auslosung, mitRueckspiel: true), startwert);

        ergebnisse.Should().HaveCount(4, "vier Paarungen mit Hin- und Rückspiel");
        // Die Auslosung steht aus Sicht des Hinspiels, das Rückspiel wird gespiegelt: Der Zweite spielt zuerst zu
        // Hause, der Gruppensieger im Rückspiel.
        ergebnisse.Should().AllSatisfy(e =>
        {
            e.HeimPlatzhalterName.Should().StartWith("2. Gruppe", "im Rückspiel hat der Gruppensieger Heimrecht");
            e.AuswaertsPlatzhalterName.Should().StartWith("1. Gruppe");
            Gruppe(e.HeimPlatzhalterName).Should().NotBe(Gruppe(e.AuswaertsPlatzhalterName), "nie gegen den Zweiten der eigenen Gruppe");
        });
        ergebnisse.Select(e => e.AuswaertsPlatzhalterName).Should().BeEquivalentTo(_gruppen.Select(g => $"1. Gruppe {g}"));
        ergebnisse.Select(e => e.HeimPlatzhalterName).Should().BeEquivalentTo(_gruppen.Select(g => $"2. Gruppe {g}"));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Viertelfinale_NachSetzliste_KeinGesetzterTrifftAufEinenAnderen(int startwert)
    {
        // Topf 1 = die Gruppensieger (die Gesetzten), Topf 2 = die Zweiten
        var auslosung = NeueAuslosung(Rundenart.KoRunde, Auslosungsart.NachSetzliste, SiegerUndZweite());
        var ergebnisse = Ausloesen(auslosung, Regeln(auslosung, mitRueckspiel: true), startwert);

        ergebnisse.Should().HaveCount(4);
        ergebnisse.Should().AllSatisfy(e =>
            new[] { e.HeimPlatzhalterName, e.AuswaertsPlatzhalterName }.Count(p => p!.StartsWith("1. Gruppe"))
                .Should().Be(1, "ein Gesetzter trifft nie auf einen anderen ({0} – {1})", e.HeimPlatzhalterName, e.AuswaertsPlatzhalterName));
    }
}
