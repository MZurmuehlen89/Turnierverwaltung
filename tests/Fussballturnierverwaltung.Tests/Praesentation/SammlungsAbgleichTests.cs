using System.Collections.ObjectModel;
using System.Collections.Specialized;
using FluentAssertions;
using Fussballturnierverwaltung.Praesentation.Helpers;

namespace Fussballturnierverwaltung.Tests.Praesentation;

public class SammlungsAbgleichTests
{
    private sealed record Eintrag(int Id, string Text);

    // ── Abgleichen: Instanzen bleiben erhalten (#388) ───────────────────────────────────────────────────────────

    [Fact]
    public void Abgleichen_BehaeltVorhandeneInstanzenUndFolgtDerReihenfolgeDesZiels()
    {
        var a = new Eintrag(1, "a"); var b = new Eintrag(2, "b"); var c = new Eintrag(3, "c");
        var ist = new ObservableCollection<Eintrag> { a, b, c };

        SammlungsAbgleich.Abgleichen(ist, [c, a, new Eintrag(4, "d")], e => e.Id);

        ist.Select(e => e.Id).Should().Equal(3, 1, 4);
        ist[0].Should().BeSameAs(c);
        ist[1].Should().BeSameAs(a);
    }

    [Fact]
    public void Abgleichen_ErsetztEinenVeraltetenEintragMitGleichemSchluessel()
    {
        var alt = new Eintrag(1, "alt");
        var neu = new Eintrag(1, "neu");
        var ist = new ObservableCollection<Eintrag> { alt };

        SammlungsAbgleich.Abgleichen(ist, [neu], e => e.Id, (x, y) => x.Text == y.Text);

        ist.Should().ContainSingle().Which.Should().BeSameAs(neu);
    }

    // ── TeilfolgeAbgleichen: nur Insert und RemoveAt, nie Replace, Move oder Reset (#335) ───────────────────────

    [Fact]
    public void TeilfolgeAbgleichen_FuehrtNurEinfuegenUndEntfernenAus()
    {
        var alle = new[] { "–", "a", "b", "c", "d" };
        var ziel = new ObservableCollection<string>(alle);
        var aktionen = new List<NotifyCollectionChangedAction>();
        ziel.CollectionChanged += (_, e) => aktionen.Add(e.Action);

        SammlungsAbgleich.TeilfolgeAbgleichen(ziel, ["–", "b", "d"]);
        SammlungsAbgleich.TeilfolgeAbgleichen(ziel, ["–", "a", "b", "c", "d"]);

        ziel.Should().Equal(alle);
        aktionen.Should().OnlyContain(a => a == NotifyCollectionChangedAction.Add || a == NotifyCollectionChangedAction.Remove);
    }

    [Fact]
    public void TeilfolgeAbgleichen_LaesstEinenVorhandenenEintragUnangetastet()
    {
        var ziel = new ObservableCollection<string> { "–", "a", "b" };
        var betroffen = new List<object?>();
        ziel.CollectionChanged += (_, e) =>
        {
            betroffen.AddRange(e.OldItems?.Cast<object>() ?? []);
            betroffen.AddRange(e.NewItems?.Cast<object>() ?? []);
        };

        SammlungsAbgleich.TeilfolgeAbgleichen(ziel, ["–", "b", "c"]);

        ziel.Should().Equal("–", "b", "c");
        betroffen.Should().NotContain("b", "ein bestehender Eintrag wird nie entfernt und neu eingefügt");
        betroffen.Should().NotContain("–");
    }

    // ── TeilfolgeErgaenzen: erster Schritt entfernt nichts (#447) ───────────────────────────────────────────────

    [Fact]
    public void TeilfolgeErgaenzen_FuegtNurEinUndEntferntNichts()
    {
        var alle = new[] { "–", "a", "b", "c" };
        var ziel = new ObservableCollection<string> { "–", "a" };

        SammlungsAbgleich.TeilfolgeErgaenzen(ziel, alle, ["–", "c"]);

        ziel.Should().Equal("–", "a", "c");
    }

    // ── Verzoegert ──────────────────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public void Verzoegert_LaeuftErstNachDemAufruf()
    {
        using var kontext = new SammelKontext();
        var ziel = new ObservableCollection<int> { 1 };

        SammlungsAbgleich.Verzoegert(() => SammlungsAbgleich.Abgleichen(ziel, [1, 2], x => x));

        ziel.Should().Equal(1);
        kontext.AllesAusfuehren();
        ziel.Should().Equal(1, 2);
    }
}
