using FluentAssertions;
using Fussballturnierverwaltung.Application.Simulation;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Tests.Zufall;

namespace Fussballturnierverwaltung.Tests.Simulation;

/// <summary>Rückspiel der freien Hin-/Rückspiel-Simulation samt Entscheidungsverfahren (#509 Schnitt C, K3). Seit #688
/// prüfen die Tests die Struktur des Ausgangs (Art, Gesamtstand, angehängte Zusatzereignisse) über mehrere Seeds und
/// pinnen keinen Zufallsstrom mehr – eine Kalibrierung (#669, #679, …) macht sie nicht rot. Lage: Hinspiel 1:1,
/// Rückspiel-Heim = <c>GastTeam</c>, Rückspiel-Gast = <c>HeimTeam</c>.</summary>
public class SimulationsServiceRueckspielTests
{
    private static readonly SimulationsErgebnis _hinspielEinsZuEins =
        new(1, 1, null, null, null, null, EntscheidungArt.RegulaereSpielzeit, []);

    private static readonly EntscheidungsVerfahren[] _verlaengerungDannElfmeter =
        SimulationsEngineTestdaten.VerfahrenKette(VerfahrenArt.VerlaengerungKlassisch, VerfahrenArt.Elfmeterschiessen);

    private static SimulationsErgebnis Rueckspiel(int seed, IReadOnlyList<EntscheidungsVerfahren> verfahren)
    {
        var service = SimulationsDienste.Service(SimulationsDienste.NeuerContext(), TestZufall.Folge());
        return service.RueckspielSimulieren(
            SimulationsEngineTestdaten.GastTeam(), SimulationsEngineTestdaten.HeimTeam(),
            _hinspielEinsZuEins, verfahren, new Random(seed));
    }

    private static SimulationsErgebnis RueckspielMitRegel(int seed) =>
        SimulationsDienste.Service(SimulationsDienste.NeuerContext(), TestZufall.Folge()).RueckspielSimulieren(
            SimulationsEngineTestdaten.GastTeam(), SimulationsEngineTestdaten.HeimTeam(),
            _hinspielEinsZuEins, _verlaengerungDannElfmeter, new Random(seed), auswaertstorRegelAktiv: true);

    /// <summary>K1–K3 (#539) bei aktiver Regel und Hinspiel 1:1, über mehrere Seeds; jede der drei Lagen muss vorkommen
    /// (sonst prüfte der Test nichts): (1) der Gesamtstand entscheidet – regulärer Ausgang, (2) Gesamtstand gleich und
    /// ungleiche Auswärtstore – Art „Auswärtstorregel“ ohne Verfahren, (3) auch die Auswärtstore gleich – das Verfahren
    /// läuft. Das Rückspiel-Heim traf im Hinspiel einmal auswärts, das Rückspiel-Auswärts im Rückspiel
    /// <c>AuswaertsToreRegulaer</c> mal; gleich viele heißt also genau 1.</summary>
    [Fact]
    public void AuswaertstorRegelAktiv_EntscheidetNachAusgeglichenemGesamtstandVorDemVerfahren()
    {
        var lagen = new HashSet<string>();
        for (int seed = 0; seed < 60; seed++)
        {
            var e = RueckspielMitRegel(seed);
            bool gesamtGleich = e.HeimToreRegulaer == e.AuswaertsToreRegulaer; // Hinspiel 1:1 → Summe gleich ⇔ Rückspiel torgleich
            // Auswärtstore: Rückspiel-Heim (Hinspiel-Auswärts) hat im Hinspiel 1, Rückspiel-Gast (Hinspiel-Heim) im Rückspiel e.Auswaerts.
            if (!gesamtGleich)
            {
                e.EntscheidungArt.Should().Be(EntscheidungArt.RegulaereSpielzeit, $"Seed {seed}");
                lagen.Add("gesamt");
            }
            else if (e.AuswaertsToreRegulaer != 1)
            {
                e.EntscheidungArt.Should().Be(EntscheidungArt.Auswaertstorregel, $"Seed {seed}");
                e.HeimToreVerlaengerung.Should().BeNull($"Seed {seed}");
                e.HeimElfmetertore.Should().BeNull($"Seed {seed}");
                lagen.Add("auswaertstore");
            }
            else
            {
                e.EntscheidungArt.Should().NotBe(EntscheidungArt.Auswaertstorregel, $"Seed {seed}");
                e.HeimToreVerlaengerung.Should().NotBeNull($"Seed {seed}: gleiche Auswärtstore → Verfahren");
                lagen.Add("verfahren");
            }
        }
        lagen.Should().BeEquivalentTo("gesamt", "auswaertstore", "verfahren");
    }

    /// <summary>#776 (vorher GUI-Test <c>EinzelspielSimulationsTests</c>): Entscheidet die Auswärtstorregel, nennt die
    /// Gesamtwertung „nach Auswärtstorregel“, der Sieger ist das Team mit den meisten Auswärtstoren, und das Rückspiel
    /// kennt weder Verlängerung noch Elfmeterschießen — das Regelwerk kommt nicht mehr dran. Die Gesamtwertung ist die
    /// Summe beider Spiele. Hinspiel 1:1; gesucht über mehrere Seeds, die Lage muss vorkommen.</summary>
    [Fact]
    public void AuswaertstorRegelEntscheidet_GesamtwertungNenntSieMitAuswaertstorSiegerVorDemRegelwerk()
    {
        int gefunden = 0;
        for (int seed = 0; seed < 60; seed++)
        {
            var rueckspiel = RueckspielMitRegel(seed);
            if (rueckspiel.EntscheidungArt != EntscheidungArt.Auswaertstorregel) continue;
            gefunden++;

            var gesamt = FreiePaarungGesamt.Bewerten(_hinspielEinsZuEins, rueckspiel);
            gesamt.Zusatz.Should().Be("nach Auswärtstorregel", $"Seed {seed}");
            (gesamt.HeimTore, gesamt.AuswaertsTore).Should().Be((1 + rueckspiel.AuswaertsToreRegulaer, 1 + rueckspiel.HeimToreRegulaer));
            gesamt.HeimTore.Should().Be(gesamt.AuswaertsTore, "die Auswärtstorregel greift nur bei ausgeglichenem Gesamtstand");
            // Hinspiel-Heim = Rückspiel-Gast: seine Auswärtstore sind die des Rückspiels, die des Hinspiel-Gasts die 1 aus dem Hinspiel
            gesamt.Sieger.Should().Be(rueckspiel.AuswaertsToreRegulaer > 1 ? PaarungSieger.Heim : PaarungSieger.Auswaerts, $"Seed {seed}");
            (rueckspiel.HeimToreVerlaengerung, rueckspiel.HeimElfmetertore).Should().Be(((int?)null, (int?)null),
                "die Regel greift vor Verlängerung und Elfmeterschießen");
        }
        gefunden.Should().BeGreaterThan(0, "unter 60 Seeds endet ein Rückspiel mit ausgeglichenem Gesamtstand und ungleichen Auswärtstoren");
    }

    [Fact]
    public void AuswaertstorRegelInaktiv_NieAuswaertstorregel()
    {
        for (int seed = 0; seed < 60; seed++)
            Rueckspiel(seed, _verlaengerungDannElfmeter).EntscheidungArt.Should().NotBe(EntscheidungArt.Auswaertstorregel, $"Seed {seed}");
    }

    /// <summary>#688: prüft die Struktur des Ausgangs statt eines festgehaltenen Zufallsstroms, damit eine Kalibrierung
    /// die Tests nicht rot macht. Hinspiel 1:1, Kette „Verlängerung, Elfmeterschießen“; der Gesamtstand nach 90 Minuten ist
    /// gleich, wenn das Rückspiel torgleich endet. Jede der drei Lagen muss über die Seeds vorkommen.</summary>
    [Fact]
    public void Rueckspiel_EntscheidungsartFolgtDemGesamtstand_UndZusatzereignisseHaengenAn()
    {
        var lagen = new HashSet<EntscheidungArt>();
        for (int seed = 0; seed < 100; seed++)
        {
            var e = Rueckspiel(seed, _verlaengerungDannElfmeter);
            lagen.Add(e.EntscheidungArt);
            string seedText = $"Seed {seed}";

            if (e.HeimToreRegulaer != e.AuswaertsToreRegulaer)
            {
                e.EntscheidungArt.Should().Be(EntscheidungArt.RegulaereSpielzeit, seedText);
                e.HeimToreVerlaengerung.Should().BeNull(seedText);
                e.HeimElfmetertore.Should().BeNull(seedText);
                continue;
            }

            e.HeimToreVerlaengerung.Should().NotBeNull($"{seedText}: gleicher Gesamtstand → Verlängerung");
            if (e.EntscheidungArt == EntscheidungArt.Verlaengerung)
            {
                e.HeimToreVerlaengerung.Should().NotBe(e.AuswaertsToreVerlaengerung, seedText);
                e.HeimElfmetertore.Should().BeNull(seedText);
            }
            else
            {
                e.EntscheidungArt.Should().Be(EntscheidungArt.Elfmeterschiessen, seedText);
                e.HeimToreVerlaengerung.Should().Be(e.AuswaertsToreVerlaengerung, seedText);
                e.HeimElfmetertore.Should().NotBe(e.AuswaertsElfmetertore, seedText);
                e.Ereignisse.Should().Contain(
                    ev => ev.Art == EreignisArt.ElfmeterTor || ev.Art == EreignisArt.ElfmeterVerschossen, seedText);
            }
        }
        lagen.Should().BeEquivalentTo(
            [EntscheidungArt.RegulaereSpielzeit, EntscheidungArt.Verlaengerung, EntscheidungArt.Elfmeterschiessen]);
    }

    [Fact]
    public void GesamtstandAusgeglichen_OhneVerfahren_BleibtBeiDerRegulaerenSpielzeit()
    {
        var ergebnis = Rueckspiel(3, []);

        (ergebnis.HeimToreRegulaer, ergebnis.AuswaertsToreRegulaer).Should().Be((1, 1));
        ergebnis.EntscheidungArt.Should().Be(EntscheidungArt.RegulaereSpielzeit);
        ergebnis.HeimToreVerlaengerung.Should().BeNull();
        ergebnis.HeimElfmetertore.Should().BeNull();
    }

    // ── Wiederholungsspiel als eigener Schritt (#691) ─────────────────────

    private static SimulationsService Service() =>
        SimulationsDienste.Service(SimulationsDienste.NeuerContext(), TestZufall.Folge());

    /// <summary>Hinspiel 1:1, Kette „Wiederholungsspiel, Los“: Endet das Rückspiel torgleich, steht das Wiederholungsspiel an;
    /// ausgetragen ist das Ergebnis bitgleich zum Einzelzug <c>RueckspielSimulieren</c>.</summary>
    [Fact]
    public void RueckspielBisWiederholung_GesamtstandGleich_WiederholungAusstehendUndAusgetragenBitgleich()
    {
        var kette = SimulationsEngineTestdaten.VerfahrenKette(VerfahrenArt.Wiederholungsspiel, VerfahrenArt.Losentscheid);
        int ausstehend = 0;
        for (int seed = 0; seed < 100; seed++)
        {
            var einzelzug = Rueckspiel(seed, kette);
            var schritt = Service().RueckspielBisWiederholungSimulieren(
                SimulationsEngineTestdaten.GastTeam(), SimulationsEngineTestdaten.HeimTeam(),
                _hinspielEinsZuEins, kette, new Random(seed));

            bool torgleich = schritt.Ergebnis.HeimToreRegulaer == schritt.Ergebnis.AuswaertsToreRegulaer;
            (schritt.Ausstehend is not null).Should().Be(torgleich, $"Seed {seed}: Wiederholungsspiel nur beim Gesamt-Remis");
            if (schritt.Ausstehend is not { } offen)
                continue;

            ausstehend++;
            schritt.Ergebnis.Wiederholung.Should().BeNull();
            offen.Austragen().Should().BeEquivalentTo(einzelzug, $"Seed {seed}");
        }
        ausstehend.Should().BeGreaterThan(5);
    }

    [Fact]
    public void RueckspielBisWiederholung_HinspielFuehrtDeutlich_NichtsAusstehend()
    {
        var kette = SimulationsEngineTestdaten.VerfahrenKette(VerfahrenArt.Wiederholungsspiel, VerfahrenArt.Losentscheid);
        var hinspiel = new SimulationsErgebnis(9, 0, null, null, null, null, EntscheidungArt.RegulaereSpielzeit, []);
        for (int seed = 0; seed < 30; seed++)
        {
            var schritt = Service().RueckspielBisWiederholungSimulieren(
                SimulationsEngineTestdaten.GastTeam(), SimulationsEngineTestdaten.HeimTeam(), hinspiel, kette, new Random(seed));

            schritt.Ausstehend.Should().BeNull($"Seed {seed}");
        }
    }
}
