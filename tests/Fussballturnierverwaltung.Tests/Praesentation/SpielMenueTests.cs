using FluentAssertions;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>#803 K8: Einträge, Reihenfolge und Sperrgründe der Kontextmenüs, die WinUI und Web zeichnen.</summary>
public class SpielMenueTests
{
    private const string TRENNER = "---";

    private readonly Anzeige _anzeige = new();

    [Fact]
    public void OffenesSpiel_BietetEingabeUndSimulation_OhneErgebnisIstLoeschenGesperrt()
    {
        using var umgebung = new ViewModelUmgebung();
        var vm = umgebung.Erzeugen<SpielplanViewModel>();

        var menue = SpielMenue.Zeile(vm, _anzeige, Zeile(), [Zeile()], TurnierReiterAngebot.ALLE);

        Beschriftungen(menue).Should().Equal(
            "Ergebnis eingeben", "Simulieren", "Ausführlich simulieren …",
            "Spielverlauf ansehen (noch kein Ergebnis)", "Ergebnis löschen (noch kein Ergebnis)", TRENNER,
            "Alle Spiele von Heim", "Statistik von Heim", "Alle Spiele von Gast", "Statistik von Gast");
    }

    [Fact]
    public void SpielMitErgebnis_LaesstSichAendernAberNichtSimulieren()
    {
        using var umgebung = new ViewModelUmgebung();
        var vm = umgebung.Erzeugen<SpielplanViewModel>();
        var zeile = Zeile(hatErgebnis: true);

        var menue = SpielMenue.Zeile(vm, mannschaftsZiel: null, zeile, [zeile], TurnierReiterAngebot.ALLE);

        Beschriftungen(menue).Should().Equal(
            "Ergebnis ändern", "Simulieren (hat schon ein Ergebnis)", "Ausführlich simulieren …",
            "Spielverlauf ansehen", "Ergebnis löschen");
    }

    [Fact]
    public void Platzhalter_SperrtEingabeUndSimulation_UndZeigtKeineMannschaften()
    {
        using var umgebung = new ViewModelUmgebung();
        var vm = umgebung.Erzeugen<SpielplanViewModel>();
        var zeile = new SpielZeile { Id = 1, IstPlatzhalterSpiel = true, HeimName = "Sieger 1", AuswaertsName = "Sieger 2" };

        var menue = SpielMenue.Zeile(vm, _anzeige, zeile, [zeile], TurnierReiterAngebot.ALLE);

        Beschriftungen(menue).Should().Equal(
            "Ergebnis eingeben (Gegner stehen noch nicht fest)", "Simulieren (Gegner stehen noch nicht fest)",
            "Ausführlich simulieren … (Gegner stehen noch nicht fest)", "Spielverlauf ansehen (noch kein Ergebnis)",
            "Ergebnis löschen (noch kein Ergebnis)");
    }

    [Fact]
    public void Mehrfachauswahl_SimuliertDieOffenenUndLoeschtDieErgebnisse()
    {
        using var umgebung = new ViewModelUmgebung();
        var vm = umgebung.Erzeugen<SpielplanViewModel>();
        SpielZeile[] auswahl = [Zeile(), Zeile(hatErgebnis: true)];
        vm.AktualisiereMehrfachAuswahl(auswahl);

        var menue = SpielMenue.Zeile(vm, _anzeige, auswahl[0], auswahl, TurnierReiterAngebot.ALLE);

        Beschriftungen(menue).Should().Equal("Auswahl (1) simulieren", "Ergebnisse löschen (1)");
    }

    [Fact]
    public void OhneSimulationUndStatistik_FehlenDieEintraege()
    {
        using var umgebung = new ViewModelUmgebung();
        var vm = umgebung.Erzeugen<SpielplanViewModel>();

        var menue = SpielMenue.Zeile(vm, _anzeige, Zeile(), [Zeile()], new(Simulation: false, Statistik: false));

        Beschriftungen(menue).Should().Equal(
            "Ergebnis eingeben", "Simulieren", "Ergebnis löschen (noch kein Ergebnis)", TRENNER,
            "Alle Spiele von Heim", "Alle Spiele von Gast");
    }

    [Fact]
    public void Karte_MitRueckspiel_HatJeEinUntermenue()
    {
        var karte = new BracketKnotenAnzeige
        {
            TurnierRundeId = 3, SpielId = 1, RueckspielId = 2, SpielHatErgebnis = true,
            HeimMannschaftId = 7, HeimName = "Heim",
        };

        var menue = SpielMenue.Karte(karte, () => _anzeige, _anzeige, TurnierReiterAngebot.ALLE);

        Beschriftungen(menue).Should().Equal("Hinspiel", "Rückspiel", TRENNER, "Alle Spiele von Heim", "Statistik von Heim");
        Beschriftungen(menue[0].Unterpunkte).Should()
            .Equal("Im Spielplan zeigen", "Ausführlich simulieren …", "Spielverlauf ansehen");
        Beschriftungen(menue[1].Unterpunkte).Should()
            .Equal("Im Spielplan zeigen", "Ausführlich simulieren …", "Spielverlauf ansehen (noch kein Ergebnis)");
        menue[1].Unterpunkte[0].Befehl!.Execute(null);
        _anzeige.Aufrufe.Should().Equal("Spiel 3/2");
    }

    [Fact]
    public void Karte_Freilos_HatKeinMenue() =>
        SpielMenue.Karte(new BracketKnotenAnzeige { IstFreilos = true }, () => _anzeige, _anzeige, TurnierReiterAngebot.ALLE)
            .Should().BeEmpty();

    [Fact]
    public void Mannschaft_FragtZielUndIdErstBeimAusfuehren()
    {
        int id = 1;
        var menue = SpielMenue.Mannschaft(() => id, () => _anzeige, TurnierReiterAngebot.ALLE);
        id = 5;

        foreach (var eintrag in menue) eintrag.Befehl!.Execute(null);

        Beschriftungen(menue).Should().Equal(SpielMenue.ALLE_SPIELE_TEXT, SpielMenue.STATISTIK_TEXT);
        _anzeige.Aufrufe.Should().Equal("Spiele 5", "Statistik 5");
    }

    private static SpielZeile Zeile(bool hatErgebnis = false) => new()
    {
        Id = 1, HeimMannschaftId = 1, AuswaertsMannschaftId = 2, HeimName = "Heim", AuswaertsName = "Gast",
        HatErgebnis = hatErgebnis, Status = hatErgebnis ? SpielStatus.Abgeschlossen : SpielStatus.Geplant,
    };

    private static IEnumerable<string> Beschriftungen(IEnumerable<MenueEintrag> menue) =>
        menue.Select(e => e.IstTrenner ? TRENNER : e.Beschriftung);

    private sealed class Anzeige : IMannschaftsAnzeige, ISpielAnzeige
    {
        public List<string> Aufrufe { get; } = [];

        public Task MannschaftsSpieleAnzeigenAsync(int mannschaftId) => Merken($"Spiele {mannschaftId}");

        public void MannschaftsStatistikAnzeigen(int mannschaftId) => Merken($"Statistik {mannschaftId}");

        public Task SpielZeigenAsync(int rundeId, int spielId) => Merken($"Spiel {rundeId}/{spielId}");

        public void SimulationOeffnen(int rundeId, int spielId, bool nurAnzeigen) => Merken($"Simulation {spielId}");

        private Task Merken(string aufruf)
        {
            Aufrufe.Add(aufruf);
            return Task.CompletedTask;
        }
    }
}
