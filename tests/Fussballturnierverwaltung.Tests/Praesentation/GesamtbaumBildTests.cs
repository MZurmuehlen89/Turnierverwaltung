using FluentAssertions;
using Fussballturnierverwaltung.Application.Turnierbaum;
using Fussballturnierverwaltung.Domain.Entitaeten.Turnierbaum;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using static Fussballturnierverwaltung.Tests.Praesentation.ViewModelTestdaten;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Positionen der Gesamtübersicht (#804, K4): zwei Halbfinals links und rechts, das Finale in der Mitte.
/// Die Werte sind die, die die WinUI-Ansicht vor dem Herauslösen gezeichnet hat.</summary>
public class GesamtbaumBildTests
{
    [Fact]
    public async Task Ungestreckt_DreiSpalten_UndPlatzFuerDasSiegerfeld()
    {
        using var umgebung = new ViewModelUmgebung();
        var bild = GesamtbaumBild.Aus(await BaumLadenAsync(umgebung), 1.0);

        (bild.Breite, bild.Hoehe).Should().Be((690, 208));
        bild.Karten.Select(k => (k.X, k.Oben)).Should().BeEquivalentTo([(16.0, 134.0), (484.0, 134.0), (250.0, 134.0)]);
        bild.Beschriftungen.Select(b => (b.Name, b.X, b.Y)).Should().BeEquivalentTo(
            [("Finale", 250.0, 112.0), ("Halbfinale", 16.0, 4.0), ("Halbfinale", 484.0, 4.0)]);
        bild.Siegerfeld.Should().Match<GesamtbaumSiegerfeld>(s => s.X == 250 && s.Oben == 16);
    }

    [Fact]
    public async Task Gestreckt_KartenBeschriftungUndSiegerfeldWandern_DieSpaltenkoepfeBleiben()
    {
        using var umgebung = new ViewModelUmgebung();
        var bild = GesamtbaumBild.Aus(await BaumLadenAsync(umgebung), 2.0);

        bild.Hoehe.Should().Be(368);
        bild.Karten.Select(k => k.Oben).Should().OnlyContain(oben => oben == 262);
        bild.Beschriftungen.Single(b => b.Name == "Finale").Y.Should().Be(240);
        bild.Beschriftungen.Where(b => b.Name == "Halbfinale").Should().OnlyContain(b => b.Y == 4);
        bild.Siegerfeld!.Oben.Should().Be(144);
        bild.Linien.Should().BeEquivalentTo(new[]
        {
            new Punkt[] { new(206, 288), new(228, 288), new(228, 288), new(250, 288) },
            [new(484, 288), new(462, 288), new(462, 288), new(440, 288)]
        }, o => o.WithStrictOrdering());
    }

    private static async Task<TurnierBaumViewModel> BaumLadenAsync(ViewModelUmgebung umgebung)
    {
        umgebung.Vorbereiten(ctx =>
        {
            var turnier = Turnier(ctx);
            turnier.Runden.Add(new TurnierRunde { Name = HALBFINALE, Reihenfolge = 1, Rundenart = Rundenart.KoRunde });
            turnier.Runden.Add(new TurnierRunde { Name = "Finale", Reihenfolge = 2, Rundenart = Rundenart.KoRunde });
            var baum = new TurnierBaum { TurnierInstanz = turnier };
            var links = new TurnierBaumKnoten { Runde = 1 };
            var rechts = new TurnierBaumKnoten { Runde = 1 };
            baum.Knoten.Add(links);
            baum.Knoten.Add(rechts);
            baum.Knoten.Add(new TurnierBaumKnoten { Runde = 2, LinkerKindKnoten = links, RechterKindKnoten = rechts });
            ctx.TurnierBaeume.Add(baum);
        });
        var viewModel = umgebung.Erzeugen<TurnierBaumViewModel>();
        await viewModel.InstanzSetzenAsync(umgebung.Kontext.TurnierInstanzen.Single());
        return viewModel;
    }
}
