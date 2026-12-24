using FluentAssertions;
using Fussballturnierverwaltung.Application.Ranglisten;
using Fussballturnierverwaltung.Application.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Eintragsliste des Ranglisten-Editors ohne Oberfläche (#785): die Ränge folgen immer der Position.</summary>
public class RanglistenEintraegeViewModelTests
{
    private static readonly string[] _nationen = ["Spanien", "Frankreich", "England", "Portugal", "Belgien"];

    [Fact]
    public void UmsortierenUndEntfernen_HaeltDieRaengeFortlaufend()
    {
        var liste = Liste();

        Markieren(liste, "Spanien");
        liste.EintraegeRunterCommand.Execute(null);
        Reihenfolge(liste).Should().Equal("Frankreich", "Spanien", "England", "Portugal", "Belgien");

        Markieren(liste, "Portugal");
        liste.EintraegeHochCommand.Execute(null);
        Reihenfolge(liste).Should().Equal("Frankreich", "Spanien", "Portugal", "England", "Belgien");

        Markieren(liste, "Belgien");
        liste.ZielRang = 1;
        liste.AufRangVerschiebenCommand.Execute(null);
        Reihenfolge(liste).Should().Equal("Belgien", "Frankreich", "Spanien", "Portugal", "England");
        liste.Eintraege.Select(e => e.Rang).Should().Equal(1, 2, 3, 4, 5);

        Markieren(liste, "Spanien", "England");
        liste.EintraegeEntfernenCommand.Execute(null);

        Reihenfolge(liste).Should().Equal("Belgien", "Frankreich", "Portugal");
        liste.Eintraege.Select(e => e.Rang).Should().Equal(1, 2, 3);
    }

    [Fact]
    public void MarkierteAufRang_SetztDenBlockAufDenZielrang_UndMarktNeuAn()
    {
        var liste = Liste();
        var angefordert = new List<string>();
        liste.MarkierungAngefordert += (_, zeilen) => angefordert.AddRange(zeilen.Select(z => z.Name));
        var geaendert = 0;
        liste.Geaendert += (_, _) => geaendert++;

        Markieren(liste, "Spanien", "Frankreich");
        liste.MarkierteAufRang(4);

        Reihenfolge(liste).Should().Equal("England", "Portugal", "Belgien", "Spanien", "Frankreich").And.HaveCount(5);
        liste.Eintraege.Select(e => e.Rang).Should().Equal(1, 2, 3, 4, 5);
        angefordert.Should().Equal("Spanien", "Frankreich");
        geaendert.Should().Be(1);
    }

    [Fact]
    public void MarkierteAufRang_OhneMarkierung_AendertNichts()
    {
        var liste = Liste();
        var geaendert = 0;
        liste.Geaendert += (_, _) => geaendert++;

        liste.MarkierteAufRang(1);

        Reihenfolge(liste).Should().Equal(_nationen);
        geaendert.Should().Be(0);
    }

    [Fact]
    public void Suchen_MarkiertDenTreffer_UndMeldetKeinenTreffer()
    {
        var liste = Liste();
        var angefordert = new List<string>();
        liste.MarkierungAngefordert += (_, zeilen) => angefordert.AddRange(zeilen.Select(z => z.Name));

        liste.SuchText = "Portu";

        angefordert.Should().Equal("Portugal");
        liste.SucheOhneTreffer.Should().BeFalse();

        liste.SuchText = "Atlantis";

        liste.SucheOhneTreffer.Should().BeTrue();
        angefordert.Should().Equal("Portugal");
    }

    private static RanglistenEintraegeViewModel Liste()
    {
        var liste = new RanglistenEintraegeViewModel();
        liste.Laden(
            _nationen.Select((name, i) => new RanglistenEintragZeile
                { Objekt = AuswahlObjekt.Aus(new Mannschaft { Id = i + 1, Name = name }) }),
            new List<AbschnittsZeile>());
        return liste;
    }

    // #838: Die Stammdaten werden nach jedem Speichern neu gesetzt.
    [Fact]
    public void StammdatenSetzen_ErhaeltVerbandwahlInDerselbenListe()
    {
        var liste = new RanglistenEintraegeViewModel();
        var optionen = liste.VerbandFilterOptionen;
        var caf = new Verband { Id = 1, Name = "CAF", Kurzname = "CAF" };
        var uefa = new Verband { Id = 2, Name = "UEFA", Kurzname = "UEFA" };
        liste.StammdatenSetzen([], [], [uefa, caf]);
        var gewaehlt = optionen.Single(o => o.Anzeige == "UEFA");
        liste.MannschaftVerbandFilterAuswahl = gewaehlt;

        liste.StammdatenSetzen([], [], [caf, uefa]);

        liste.VerbandFilterOptionen.Should().BeSameAs(optionen);
        liste.MannschaftVerbandFilterAuswahl.Should().BeSameAs(gewaehlt);

        liste.StammdatenSetzen([], [], [caf]);

        optionen.Select(o => o.Anzeige).Should().Equal("— Alle —", "CAF");
        liste.MannschaftVerbandFilterAuswahl.Should().BeSameAs(optionen[0]);
    }

    private static void Markieren(RanglistenEintraegeViewModel liste, params string[] namen) =>
        liste.MarkierungSetzen(liste.Eintraege.Where(e => namen.Contains(e.Name)));

    private static IEnumerable<string> Reihenfolge(RanglistenEintraegeViewModel liste) => liste.Eintraege.Select(e => e.Name);
}
