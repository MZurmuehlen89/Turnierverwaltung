using FluentAssertions;
using Fussballturnierverwaltung.Application.Konflikte;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Die Zeilen der Spiellisten (#514), Zeile für Zeile über alle Eigenschaften: Liste ohne Vorschau,
/// Spielplan und Mannschaftsansicht.</summary>
public class SpielZeilenMapperTests
{
    private static readonly byte[] _wappen = [1, 2, 3];
    private static readonly Mannschaft _anton = new() { Id = 1, Name = "Anton", Wappen = _wappen };
    private static readonly Mannschaft _berta = new() { Id = 2, Name = "Berta" };

    private static readonly TurnierRunde _gruppenphase = new()
        { Id = 1, Name = "Gruppenphase", Reihenfolge = 1, Rundenart = Rundenart.Gruppenphase, EingangsMannschaftsanzahl = 8 };
    private static readonly TurnierRunde _halbfinale = new()
    {
        Id = 2, Name = "Halbfinale", Reihenfolge = 2, Rundenart = Rundenart.KoRunde, EingangsMannschaftsanzahl = 4,
        MitRueckspiel = true
    };
    private static readonly TurnierRunde _finale = new()
        { Id = 3, Name = "Finale", Reihenfolge = 3, Rundenart = Rundenart.Finale, EingangsMannschaftsanzahl = 2 };
    private static readonly TurnierRunde[] _runden = [_gruppenphase, _halbfinale, _finale];

    [Fact]
    public void Zeilen_OhneRunde_ZeigenNamenUndPlatzhalterUnveraendert()
    {
        var spiele = new[]
        {
            Spiel(11, 1, null, _anton, _berta, spieltag: 3),
            Spiel(12, 2, null, heimPlatzhalter: "1. Gruppe A")
        };

        var zeilen = SpielZeilenMapper.Zeilen(spiele, null, _runden);

        Vergleichen(zeilen,
            new SpielZeile
            {
                Id = 11, Spielnummer = 1, Spieltag = 3, HeimName = "Anton", AuswaertsName = "Berta", HeimWappen = _wappen,
                HeimMannschaftId = 1, AuswaertsMannschaftId = 2
            },
            new SpielZeile
            {
                Id = 12, Spielnummer = 2, HeimName = "1. Gruppe A", AuswaertsName = "?", IstPlatzhalterSpiel = true
            });
    }

    [Fact]
    public void Zeilen_KoRunde_BehaltenDieReihenfolge_MitKuerzelDerPaarung()
    {
        var spiele = new[]
        {
            Spiel(13, 1, _halbfinale, _anton, _berta, ergebnis: Ergebnis(2, 1)),
            Spiel(14, 2, _halbfinale, _berta, _anton),
            Spiel(15, 3, _halbfinale, _berta, _anton, ergebnis: Ergebnis(1, 0), hinspielId: 13)
        };

        var zeilen = SpielZeilenMapper.Zeilen(spiele, _halbfinale, _runden);

        zeilen.Select(z => (z.Id, z.KoLabel, z.GesamtText, z.IstPaarungsStart)).Should().Equal(
            (13, "HF 1 H", "", false), (14, "HF 2 H", "", false), (15, "HF 1 R", "", false));
    }

    /// <summary>Gruppenbezeichnung und Platzhalter hängen an allen Runden des Turniers (#710).</summary>
    [Fact]
    public void Zeilen_BeiZweiGruppenphasen_ZeigenNummernUndUebersetzenDiePlatzhalter()
    {
        var vorrunde = new TurnierRunde { Id = 4, Name = "Vorrunde", Reihenfolge = 1, Rundenart = Rundenart.Gruppenphase };
        var zwischenrunde = new TurnierRunde
            { Id = 5, Name = "Zwischenrunde", Reihenfolge = 2, Rundenart = Rundenart.Gruppenphase };
        var spiele = new[]
        {
            Spiel(51, 1, vorrunde, _anton, _berta),
            Spiel(52, 2, zwischenrunde, heimPlatzhalter: "1. Gruppe C")
        };
        spiele[0].GruppenNummer = 2;

        var zeilen = SpielZeilenMapper.MannschaftsZeilen(spiele, [vorrunde, zwischenrunde]);

        zeilen.Select(z => (z.HeimName, z.GruppeAnzeige, z.RundeAnzeige)).Should().Equal(
            ("Anton", "Gr.2", "Vorrunde · Gr.2"), ("1. Gruppe 3", "", "Zwischenrunde"));
    }

    [Fact]
    public void SpielplanZeilen_GruppenphaseZeigtGespeicherteGruppeVorDerZuordnung()
    {
        var spiele = new[]
        {
            Spiel(21, 1, _gruppenphase, _anton, _berta, ergebnis: Ergebnis(2, 0, halbzeit: (1, 0))),
            Spiel(22, 2, _gruppenphase, _berta, _anton)
        };
        spiele[0].GruppenNummer = 2;

        var zeilen = SpielZeilenMapper.SpielplanZeilen(
            spiele, _gruppenphase, _runden, new Dictionary<int, int> { [1] = 1, [2] = 1 }, Vorschau());

        Vergleichen(zeilen,
            new SpielZeile
            {
                Id = 21, Spielnummer = 1, HeimName = "Anton", AuswaertsName = "Berta", HeimWappen = _wappen,
                Status = SpielStatus.Abgeschlossen, HatErgebnis = true, ErgebnisText = "2:0", ErgebnisDetail = "(1:0)",
                GruppeNummer = 2, RundeId = 1, HeimMannschaftId = 1, AuswaertsMannschaftId = 2
            },
            new SpielZeile
            {
                Id = 22, Spielnummer = 2, HeimName = "Berta", AuswaertsName = "Anton", AuswaertsWappen = _wappen,
                GruppeNummer = 1, RundeId = 1, HeimMannschaftId = 2, AuswaertsMannschaftId = 1
            });
    }

    [Fact]
    public void SpielplanZeilen_HinUndRueckspielStehenPaarweise_MitVorschauUndGesamtergebnis()
    {
        var spiele = new[]
        {
            Spiel(31, 1, _halbfinale, _anton, _berta, ergebnis: Ergebnis(2, 1)),
            Spiel(32, 2, _halbfinale, heimPlatzhalter: "1. Gruppe B", auswaertsPlatzhalter: "2. Gruppe A"),
            Spiel(33, 3, _halbfinale, _berta, _anton, ergebnis: Ergebnis(1, 0, elfmeter: (4, 3)), hinspielId: 31),
            Spiel(34, 4, _halbfinale, heimPlatzhalter: "2. Gruppe A", auswaertsPlatzhalter: "1. Gruppe B", hinspielId: 32)
        };

        var zeilen = SpielZeilenMapper.SpielplanZeilen(
            spiele, _halbfinale, _runden, new Dictionary<int, int>(),
            Vorschau((32, "Carl", "Dora"), (34, "Dora", null)));

        Vergleichen(zeilen,
            new SpielZeile
            {
                Id = 31, Spielnummer = 1, KoLabel = "HF 1 H", HeimName = "Anton", AuswaertsName = "Berta",
                HeimWappen = _wappen, Status = SpielStatus.Abgeschlossen, HatErgebnis = true, ErgebnisText = "2:1",
                RundeId = 2, HeimMannschaftId = 1, AuswaertsMannschaftId = 2
            },
            new SpielZeile
            {
                Id = 33, Spielnummer = 3, KoLabel = "HF 1 R", HeimName = "Berta", AuswaertsName = "Anton",
                AuswaertsWappen = _wappen, Status = SpielStatus.Abgeschlossen, HatErgebnis = true, ErgebnisText = "1:0",
                ErgebnisDetail = "i.E. 4:3", GesamtText = "Gesamt 2:2 · i.E. 4:3", IstRueckspiel = true, HinspielId = 31,
                RundeId = 2, HeimMannschaftId = 2, AuswaertsMannschaftId = 1
            },
            new SpielZeile
            {
                Id = 32, Spielnummer = 2, KoLabel = "HF 2 H", HeimName = "(Carl)", AuswaertsName = "(Dora)",
                IstPlatzhalterSpiel = true, HeimIstVorschau = true, AuswaertsIstVorschau = true, IstPaarungsStart = true,
                RundeId = 2
            },
            new SpielZeile
            {
                Id = 34, Spielnummer = 4, KoLabel = "HF 2 R", HeimName = "(Dora)", AuswaertsName = "1. Gruppe B",
                IstRueckspiel = true, HinspielId = 32, IstPlatzhalterSpiel = true, HeimIstVorschau = true, RundeId = 2
            });
    }

    [Fact]
    public void MannschaftsZeilen_JedesSpielMitSeinerRunde_UndGesamtergebnisUnterDemRueckspiel()
    {
        var spiele = new[]
        {
            Spiel(41, 1, _gruppenphase, _anton, _berta, spieltag: 1),
            Spiel(42, 1, _halbfinale, _anton, _berta, ergebnis: Ergebnis(2, 1)),
            Spiel(43, 2, _halbfinale, _berta, _anton, ergebnis: Ergebnis(1, 1), hinspielId: 42),
            Spiel(44, 1, _finale, _anton, auswaertsPlatzhalter: "Sieger HF 2")
        };
        spiele[0].GruppenNummer = 2;

        var zeilen = SpielZeilenMapper.MannschaftsZeilen(spiele, _runden);

        Vergleichen(zeilen,
            new SpielZeile
            {
                Id = 41, Spielnummer = 1, Spieltag = 1, HeimName = "Anton", AuswaertsName = "Berta", HeimWappen = _wappen,
                GruppeNummer = 2, RundeId = 1, HeimMannschaftId = 1, AuswaertsMannschaftId = 2,
                RundeAnzeige = "Gruppenphase · Gr.B"
            },
            new SpielZeile
            {
                Id = 42, Spielnummer = 1, KoLabel = "Hinspiel", HeimName = "Anton", AuswaertsName = "Berta",
                HeimWappen = _wappen, Status = SpielStatus.Abgeschlossen, HatErgebnis = true, ErgebnisText = "2:1",
                RundeId = 2, HeimMannschaftId = 1, AuswaertsMannschaftId = 2, RundeAnzeige = "Halbfinale"
            },
            new SpielZeile
            {
                Id = 43, Spielnummer = 2, KoLabel = "Rückspiel", HeimName = "Berta", AuswaertsName = "Anton",
                AuswaertsWappen = _wappen, Status = SpielStatus.Abgeschlossen, HatErgebnis = true, ErgebnisText = "1:1",
                GesamtText = "Gesamt 2:3", IstRueckspiel = true, HinspielId = 42, RundeId = 2, HeimMannschaftId = 2,
                AuswaertsMannschaftId = 1, RundeAnzeige = "Halbfinale"
            },
            new SpielZeile
            {
                Id = 44, Spielnummer = 1, KoLabel = "", HeimName = "Anton", AuswaertsName = "Sieger HF 2",
                HeimWappen = _wappen, IstPlatzhalterSpiel = true, RundeId = 3, HeimMannschaftId = 1, RundeAnzeige = "Finale"
            });
    }

    /// <summary>Aktionen auf der Zeile prüfen gegen genau das, was sie zeigt (#656).</summary>
    [Fact]
    public void Zeile_TraegtDenStandDesSpiels()
    {
        var spiel = Spiel(51, 1, _halbfinale, _anton, _berta, ergebnis: Ergebnis(2, 1));
        (spiel.Ergebnis!.Id, spiel.Ergebnis.GeaendertAm) = (7, new DateTime(2026, 12, 31, 13, 32, 0, DateTimeKind.Utc));

        var zeile = SpielZeilenMapper.Zeilen([spiel], _halbfinale, _runden).Single();

        zeile.Stand.Should().Be(new Spielstand(1, 2, 7, spiel.Ergebnis.GeaendertAm));
    }

    private static void Vergleichen(List<SpielZeile> zeilen, params SpielZeile[] erwartet) =>
        zeilen.Should().BeEquivalentTo(erwartet, o => o.WithStrictOrdering().Excluding(z => z.Stand));

#pragma warning disable S107 // Testbaustein: die Parameter sind die Felder eines Spiels, Aufrufe benennen sie
    private static Spiel Spiel(
        int id, int nummer, TurnierRunde? runde, Mannschaft? heim = null, Mannschaft? auswaerts = null,
        string? heimPlatzhalter = null, string? auswaertsPlatzhalter = null, SpielErgebnis? ergebnis = null,
        int? hinspielId = null, int? spieltag = null) =>
#pragma warning restore S107
        new()
        {
            Id = id, Spielnummer = nummer, Spieltag = spieltag, TurnierRunde = runde!, TurnierRundeId = runde?.Id ?? 0,
            HeimMannschaft = heim, HeimMannschaftId = heim?.Id, AuswaertsMannschaft = auswaerts,
            AuswaertsMannschaftId = auswaerts?.Id, HeimPlatzhalterName = heimPlatzhalter,
            AuswaertsPlatzhalterName = auswaertsPlatzhalter, Ergebnis = ergebnis,
            Status = ergebnis is null ? SpielStatus.Geplant : SpielStatus.Abgeschlossen,
            IstRueckspiel = hinspielId is not null, HinspielId = hinspielId
        };

    private static SpielErgebnis Ergebnis(
        int heim, int auswaerts, (int Heim, int Auswaerts)? halbzeit = null, (int Heim, int Auswaerts)? elfmeter = null) =>
        new()
        {
            HeimToreRegulaer = heim, AuswaertsToreRegulaer = auswaerts,
            HalbzeitHeimTore = halbzeit?.Heim, HalbzeitAuswaertsTore = halbzeit?.Auswaerts,
            HeimElfmetertore = elfmeter?.Heim, AuswaertsElfmetertore = elfmeter?.Auswaerts,
            EntscheidungArt = elfmeter is null ? EntscheidungArt.RegulaereSpielzeit : EntscheidungArt.Elfmeterschiessen
        };

    private static Dictionary<int, (string? Heim, string? Auswaerts)> Vorschau(
        params (int SpielId, string? Heim, string? Auswaerts)[] eintraege) =>
        eintraege.ToDictionary(e => e.SpielId, e => (e.Heim, e.Auswaerts));
}
