using FluentAssertions;
using Fussballturnierverwaltung.Application.Spielplan.Eingaben;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Tests.Turniere;

/// <summary>#722: <see cref="VorlagenMuster.Aus"/> (Regel-Ids → Positionen) und <see cref="VorlagenMuster.PasstBis"/>
/// direkt, nicht nur über <c>UebergangsVorschlaegeTests</c>.</summary>
public class VorlagenMusterTests
{
    // Standardwerte passen zueinander: jeder Fall ändert genau ein Merkmal.
    #pragma warning disable S107 // Testdaten-Helfer: Aufrufer setzen nur einzelne der benannten optionalen Parameter (#517)
    private static TurnierRunde Runde(
        string name = "Runde", Rundenart art = Rundenart.Liga, int eingang = 8, int ausgang = 4, int? gruppen = null,
        int id = 0, int reihenfolge = 0) =>
    #pragma warning restore S107
        new()
        {
            Id = id, Reihenfolge = reihenfolge, Name = name, Rundenart = art,
            EingangsMannschaftsanzahl = eingang, AusgangsMannschaftsanzahl = ausgang, GruppenAnzahl = gruppen,
        };

    private static TurnierRunde[] Folge() =>
    [
        Runde("Liga", Rundenart.Liga, 8, 4),
        Runde("Halbfinale", Rundenart.KoRunde, 4, 2),
        Runde("Finale", Rundenart.Finale, 2, 1),
    ];

    private static VorlagenMuster Muster(params TurnierRunde[] runden) => new("Vorlage", runden, []);

    #pragma warning disable S107 // Testdaten-Helfer: Aufrufer setzen nur einzelne der benannten optionalen Parameter (#517)
    private static Uebergangsregel Regel(int quelleId, int zielId, int? gruppe = null, int von = 1, int bis = 2, int? beste = null) =>
    #pragma warning restore S107
        new() { QuellRundeId = quelleId, ZielRundeId = zielId, GruppeIndex = gruppe, PlatzierungVon = von, PlatzierungBis = bis, AnzahlBeste = beste };

    private static TurnierInstanz Vorlage(int id, string name, params TurnierRunde[] runden)
    {
        var vorlage = new TurnierInstanz { Id = id, Name = name };
        foreach (var r in runden) vorlage.Runden.Add(r);
        return vorlage;
    }

    // ── K1: Sortierung und Positionen ───────────────────────────────────────

    [Fact]
    public void K1_Aus_SortiertNachReihenfolge_RegelnVerweisenAufPositionenNichtReihenfolge()
    {
        var a = Runde("A", id: 70, reihenfolge: 9);
        var b = Runde("B", id: 12, reihenfolge: 2);
        var c = Runde("C", id: 45, reihenfolge: 5);
        var vorlage = Vorlage(1, "V", a, b, c); // vertauscht: B(2), C(5), A(9)

        var muster = VorlagenMuster.Aus(vorlage, [Regel(12, 45), Regel(45, 70)]);

        muster.Runden.Select(r => r.Name).Should().Equal("B", "C", "A");
        muster.Regeln.Select(r => (r.QuellReihenfolge, r.ZielReihenfolge)).Should().Equal((1, 2), (2, 3));
    }

    // ── K2: Felder werden übernommen ────────────────────────────────────────

    [Fact]
    public void K2_Aus_UebernimmtFelderUnveraendert()
    {
        var vorlage = Vorlage(42, "EM", Runde(id: 1, reihenfolge: 1), Runde(id: 2, reihenfolge: 2));

        var muster = VorlagenMuster.Aus(vorlage, [Regel(1, 2, gruppe: 3, von: 2, bis: 5, beste: 4)]);

        muster.Name.Should().Be("EM");
        muster.InstanzId.Should().Be(42);
        muster.Regeln.Should().Equal(new UebergangsregelPositionsEingabe(1, 2, 3, 2, 5, 4));
    }

    [Fact]
    public void K2_Aus_NullBleibtNull()
    {
        var vorlage = Vorlage(1, "V", Runde(id: 1, reihenfolge: 1), Runde(id: 2, reihenfolge: 2));

        var muster = VorlagenMuster.Aus(vorlage, [Regel(1, 2, gruppe: null, von: 1, bis: 1, beste: null)]);

        var regel = muster.Regeln.Should().ContainSingle().Subject;
        regel.GruppeIndex.Should().BeNull();
        regel.AnzahlBeste.Should().BeNull();
    }

    // ── K3: fremde Runden ───────────────────────────────────────────────────

    [Fact]
    public void K3_Aus_RegelMitFremderQuellOderZielrundeEntfaellt()
    {
        var vorlage = Vorlage(1, "V", Runde(id: 1, reihenfolge: 1), Runde(id: 2, reihenfolge: 2));

        var muster = VorlagenMuster.Aus(vorlage, [Regel(1, 2), Regel(99, 2), Regel(1, 99)]);

        muster.Regeln.Should().Equal(new UebergangsregelPositionsEingabe(1, 2, null, 1, 2, null));
    }

    // ── K4: genau ein abweichendes Merkmal ──────────────────────────────────

    [Fact]
    public void K4_PasstBis_GleicheFolge_Wahr() =>
        Muster(Folge()).PasstBis(Folge(), 1).Should().BeTrue();

    public static TheoryData<string> Merkmale => new() { "Art", "Eingang", "Ausgang", "Gruppen" };

    private static void Abweichen(TurnierRunde runde, string merkmal)
    {
        switch (merkmal)
        {
            case "Art": runde.Rundenart = Rundenart.Gruppenphase; break;
            case "Eingang": runde.EingangsMannschaftsanzahl += 1; break;
            case "Ausgang": runde.AusgangsMannschaftsanzahl += 1; break;
            case "Gruppen": runde.GruppenAnzahl = 2; break; // Standard null → 2 gelten als verschieden
            default: throw new ArgumentOutOfRangeException(nameof(merkmal));
        }
    }

    [Theory]
    [MemberData(nameof(Merkmale))]
    public void K4_PasstBis_AbweichungInErsterRunde_Falsch(string merkmal)
    {
        var eigene = Folge();
        Abweichen(eigene[0], merkmal);

        Muster(Folge()).PasstBis(eigene, 1).Should().BeFalse();
    }

    [Theory]
    [MemberData(nameof(Merkmale))]
    public void K4_PasstBis_AbweichungInZielrunde_Falsch(string merkmal)
    {
        var eigene = Folge();
        Abweichen(eigene[1], merkmal);

        Muster(Folge()).PasstBis(eigene, 1).Should().BeFalse();
    }

    // ── K5: Abweichungen, die nichts ändern ─────────────────────────────────

    [Fact]
    public void K5_PasstBis_AbweichungNachZielrunde_AendertNichts()
    {
        var eigene = Folge();
        eigene[2].Rundenart = Rundenart.Liga;
        eigene[2].EingangsMannschaftsanzahl = 99;

        Muster(Folge()).PasstBis(eigene, 1).Should().BeTrue();
    }

    [Fact]
    public void K5_PasstBis_AnderesRundenname_AendertNichts()
    {
        var eigene = Folge();
        eigene[0].Name = "Ganz anders";
        eigene[1].Name = "Auch anders";

        Muster(Folge()).PasstBis(eigene, 1).Should().BeTrue();
    }

    // ── K6: zu kurze Folgen ─────────────────────────────────────────────────

    [Fact]
    public void K6_PasstBis_MusterZuKurz_Falsch() =>
        Muster(Folge()[..2]).PasstBis(Folge(), 2).Should().BeFalse();

    [Fact]
    public void K6_PasstBis_EigeneFolgeZuKurz_Falsch() =>
        Muster(Folge()).PasstBis(Folge()[..2], 2).Should().BeFalse();

    [Fact]
    public void K6_PasstBis_GenauPassendeLaenge_Wahr() =>
        Muster(Folge()[..2]).PasstBis(Folge()[..2], 1).Should().BeTrue();
}
