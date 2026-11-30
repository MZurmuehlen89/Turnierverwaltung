using FluentAssertions;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Tests.Auslosungen;

/// <summary>Turnierregel für die Gruppenbezeichnung (#710) und Anzeige der Kennung.</summary>
public class GruppenbezeichnungenTests
{
    private const Rundenart G = Rundenart.Gruppenphase;
    private const Rundenart K = Rundenart.KoRunde;

    private static Gruppenbezeichnung[] Alle(params Rundenart[] arten) =>
        [.. Enumerable.Range(0, arten.Length).Select(i => Gruppenbezeichnungen.Bestimmen(arten, i))];

    [Fact]
    public void KeineGruppenphase_Buchstaben() =>
        Alle(K, Rundenart.Finale).Should().OnlyContain(b => b == Gruppenbezeichnung.Buchstaben);

    [Fact]
    public void EineGruppenphase_Buchstaben() =>
        Alle(G, K).Should().OnlyContain(b => b == Gruppenbezeichnung.Buchstaben);

    [Fact]
    public void ZweiGruppenphasen_NummernDannBuchstaben() =>
        Alle(G, G, K)[..2].Should().Equal(Gruppenbezeichnung.Nummern, Gruppenbezeichnung.Buchstaben);

    [Fact]
    public void DreiGruppenphasen_NummernBuchstabenNummern() =>
        Alle(G, G, G)[..3].Should().Equal(Gruppenbezeichnung.Nummern, Gruppenbezeichnung.Buchstaben, Gruppenbezeichnung.Nummern);

    [Fact]
    public void AndereRundenDazwischen_AendernNichts() =>
        Alle(K, G, K, K, G, K)[new[] { 1, 4 }[0]].Should().Be(Gruppenbezeichnung.Nummern);

    [Fact]
    public void AndereRundenDazwischen_ZweiteGruppenphaseBuchstaben() =>
        Alle(K, G, K, K, G, K)[4].Should().Be(Gruppenbezeichnung.Buchstaben);

    [Fact]
    public void TurnierRunde_ReihenfolgeDerListeSpieltKeineRolle()
    {
        var erste  = new TurnierRunde { Id = 1, Reihenfolge = 1, Rundenart = G };
        var zweite = new TurnierRunde { Id = 2, Reihenfolge = 2, Rundenart = G };
        var liste  = new List<TurnierRunde> { zweite, erste };

        Gruppenbezeichnungen.Bestimmen(erste, liste).Should().Be(Gruppenbezeichnung.Nummern);
        Gruppenbezeichnungen.Bestimmen(zweite, liste).Should().Be(Gruppenbezeichnung.Buchstaben);
    }

    [Fact]
    public void TurnierRunde_FehltInDerListe_Buchstaben() =>
        Gruppenbezeichnungen.Bestimmen(new TurnierRunde { Id = 9, Reihenfolge = 1, Rundenart = G }, [])
            .Should().Be(Gruppenbezeichnung.Buchstaben);

    [Fact]
    public void VorhergehendeGruppenphase_IstDieNaechstgelegene()
    {
        var a = new TurnierRunde { Id = 1, Reihenfolge = 1, Rundenart = G };
        var b = new TurnierRunde { Id = 2, Reihenfolge = 2, Rundenart = G };
        var ko = new TurnierRunde { Id = 3, Reihenfolge = 3, Rundenart = K };

        Gruppenbezeichnungen.VorhergehendeGruppenphase(ko, [ko, a, b]).Should().BeSameAs(b);
        Gruppenbezeichnungen.VorhergehendeGruppenphase(a, [ko, a, b]).Should().BeNull();
    }
}

public class GruppenKennungTests
{
    [Theory]
    [InlineData(3, Gruppenbezeichnung.Buchstaben, "C", "Gruppe C")]
    [InlineData(3, Gruppenbezeichnung.Nummern, "3", "Gruppe 3")]
    [InlineData(27, Gruppenbezeichnung.Buchstaben, "G27", "Gruppe G27")]
    [InlineData(27, Gruppenbezeichnung.Nummern, "27", "Gruppe 27")]
    public void Kennung_UndName(int nr, Gruppenbezeichnung art, string kennung, string name)
    {
        GruppenKennung.Kennung(nr, art).Should().Be(kennung);
        GruppenKennung.Name(nr, art).Should().Be(name);
    }
}
