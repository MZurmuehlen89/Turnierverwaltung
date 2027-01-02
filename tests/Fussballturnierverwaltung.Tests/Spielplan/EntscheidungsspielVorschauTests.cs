using FluentAssertions;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using static Fussballturnierverwaltung.Tests.Tabelle.EntscheidungsspielTestdaten;

namespace Fussballturnierverwaltung.Tests.Spielplan;

/// <summary>#484 K7: welche Entscheidungsspiele die Rückfrage vor dem Löschen nennt.</summary>
public class EntscheidungsspielVorschauTests
{
    private static Spiel MitId(int id, Spiel spiel)
    {
        spiel.Id = id;
        return spiel;
    }

    private static List<KaskadenEntscheidungsspielSchritt> Vorschau(int geloescht, params Spiel[] spiele) =>
        [.. EntscheidungsspielVorschau.Ermitteln(
            new TurnierRunde { Id = 1, Name = "Liga" }, spiele, new HashSet<int> { geloescht })];

    private static Spiel[] Runde() =>
    [
        MitId(1, Spiel(1, 2, 1, 0)),
        MitId(10, Entscheidungsspiel(1, 1, 2, 1, 0)),
        MitId(11, Entscheidungsspiel(3, 2, 3, 1, 0)),
        MitId(12, Entscheidungsspiel(5, 5, 6))
    ];

    [Fact]
    public void RegulaeresErgebnisGeloescht_AlleEntfallenVonObenNachUnten()
    {
        var schritte = Vorschau(1, Runde());

        schritte.Select(s => (s.Platz, s.HatteErgebnis)).Should().Equal((1, true), (3, true), (5, false));
    }

    [Fact]
    public void HoeheresEntscheidungsspielGeloescht_NimmtNurDasDarunterMitSeinemTeamMit()
    {
        Vorschau(10, Runde()).Should().ContainSingle().Which.SpielIds.Should().Equal(11);
    }

    [Fact]
    public void TieferesEntscheidungsspielGeloescht_LaesstDasHoehereStehen() =>
        Vorschau(11, Runde()).Should().BeEmpty();

    [Fact]
    public void SpielOhneErgebnis_AendertNichts() => Vorschau(12, Runde()).Should().BeEmpty();

    [Fact]
    public void Gruppenspiel_TrifftNurDieEigeneGruppe()
    {
        var schritte = Vorschau(1,
            MitId(1, Spiel(1, 2, 1, 0, gruppe: 1)),
            MitId(10, Entscheidungsspiel(1, 1, 2, gruppe: 1)),
            MitId(20, Entscheidungsspiel(1, 3, 4, gruppe: 2)));

        schritte.Should().ContainSingle().Which.GruppenNummer.Should().Be(1);
    }

    [Fact]
    public void HinUndRueckspiel_EntfaelltGemeinsam_UndMeldetDasGespielteHinspiel()
    {
        var hin = Entscheidungsspiel(1, 2, 1, 1, 0);
        hin.IstEntscheidungsHinspiel = true;

        var schritt = Vorschau(1, MitId(1, Spiel(1, 2, 1, 0)), MitId(10, hin), MitId(11, Entscheidungsspiel(1, 1, 2)))
            .Should().ContainSingle().Subject;

        schritt.SpielIds.Should().Equal(10, 11);
        schritt.HatteErgebnis.Should().BeTrue();
    }
}
