using FluentAssertions;
using Fussballturnierverwaltung.Application.Ranglisten;

namespace Fussballturnierverwaltung.Tests.Ranglisten;

/// <summary>Schlüssel-Abgleich von Ranglisten-Einträgen (#729): ändern, anlegen, entfernen – Bestehende behalten ihr Objekt.</summary>
public class EintragsAbgleichTests
{
    private sealed class Eintrag { public int Schluessel; public int Rang; }

    private static void Abgleichen(List<Eintrag> vorhanden, IEnumerable<(int Schluessel, int Rang)> soll) =>
        EintragsAbgleich.Abgleichen(vorhanden, soll,
            e => e.Schluessel, s => s.Schluessel,
            s => new Eintrag { Schluessel = s.Schluessel },
            (e, s) => e.Rang = s.Rang);

    [Fact]
    public void BehaeltVerbleibendeObjekte_AendertRang_EntferntFehlende_LegtNeueAn()
    {
        var a = new Eintrag { Schluessel = 1, Rang = 1 };
        var b = new Eintrag { Schluessel = 2, Rang = 2 };
        var c = new Eintrag { Schluessel = 3, Rang = 3 };
        var liste = new List<Eintrag> { a, b, c };

        Abgleichen(liste, [(3, 1), (1, 2), (4, 3)]);

        liste.Should().HaveCount(3);
        liste.Should().Contain(a).And.Contain(c).And.NotContain(b);
        a.Rang.Should().Be(2);
        c.Rang.Should().Be(1);
        liste.Single(e => e.Schluessel == 4).Rang.Should().Be(3);
    }

    [Fact]
    public void LeereSollListe_LeertDieListe()
    {
        var liste = new List<Eintrag> { new() { Schluessel = 1 } };
        Abgleichen(liste, []);
        liste.Should().BeEmpty();
    }
}
