using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>#551 K1–K3: Reihenfolge der Kategorien, Wettbewerbsgruppen und der Wettbewerb echter Turniere.</summary>
public class TurnierGruppierungTests
{
    private int _naechsteId = 1;

    [Fact]
    public void Kategorien_StehenInAnzeigereihenfolge_LeereFehlen()
    {
        var zeilen = Zeilen(
            Vorlage("Liga A", TurnierKategorie.Liga),
            Vorlage("Pokal", TurnierKategorie.Vereinspokal),
            Vorlage("Europapokal", TurnierKategorie.Klubwettbewerb),
            Vorlage("WM", TurnierKategorie.Weltmeisterschaft));

        zeilen.Where(z => z.Ebene == 0).Select(z => z.Titel)
            .Should().Equal("Weltmeisterschaft", "Klubwettbewerb", "Vereinspokal", "Liga");
    }

    [Fact]
    public void MehrereEintraege_BildenEineGruppeMitAnzahl_EinzelneStehenDirektDarunter()
    {
        var zustand = new TurnierGruppenzustand();
        var turniere = new[]
        {
            Vorlage("FIFA WM", TurnierKategorie.Weltmeisterschaft, "48 Teams"),
            Vorlage("FIFA WM", TurnierKategorie.Weltmeisterschaft, "32 Teams"),
            Vorlage("Beach-WM", TurnierKategorie.Weltmeisterschaft, "16 Teams"),
        };
        zustand.Setzen(TurnierGruppierung.Pfad(turniere[0])[1], true);

        var zeilen = TurnierGruppierung.Zeilen(turniere, vorlagen: true, suche: false, zustand);

        zeilen.Select(z => (z.Ebene, z.Titel, z.Untertitel, z.Anzahl)).Should().Equal(
            (0, "Weltmeisterschaft", "", 3),
            (1, "Beach-WM", "16 Teams", 0),
            (1, "FIFA WM", "", 2),
            (2, "32 Teams", "", 0),
            (2, "48 Teams", "", 0));
    }

    [Fact]
    public void Anfangszustand_KategorienOffen_WettbewerbeZu()
    {
        var zeilen = Zeilen(Vorlage("FIFA WM", variante: "a"), Vorlage("FIFA WM", variante: "b"));

        zeilen.Select(z => (z.Titel, z.Aufgeklappt)).Should().Equal(("Weltmeisterschaft", true), ("FIFA WM", false));
    }

    [Theory]
    [InlineData("FIFA WM 2026", "2026", "FIFA WM")]
    [InlineData("Bundesliga 2026/27", "2026/27", "Bundesliga")]
    [InlineData("FIFA WM 2026", "", "FIFA WM 2026")]
    [InlineData("Sommerturnier", "2026", "Sommerturnier")]
    [InlineData("2026", "2026", "2026")]
    [InlineData("Cup2026", "2026", "Cup2026")]
    public void Wettbewerb_EinesTurniers_IstDerNameOhneSaison(string name, string saison, string erwartet) =>
        TurnierGruppierung.Wettbewerb(new TurnierInstanz { Name = name, SaisonOderJahr = saison }).Should().Be(erwartet);

    [Fact]
    public void EchteTurniere_ZeigenVollenNamenUndStatus()
    {
        var turniere = new[] { Turnier("FIFA WM 2022", "2022"), Turnier("FIFA WM 2026", "2026") };
        var zustand = new TurnierGruppenzustand();
        zustand.Setzen(TurnierGruppierung.Pfad(turniere[0])[1], true);

        var zeilen = TurnierGruppierung.Zeilen(turniere, vorlagen: false, suche: false, zustand);

        zeilen.Select(z => z.Titel).Should().Equal("Weltmeisterschaft", "FIFA WM", "FIFA WM 2022", "FIFA WM 2026");
        zeilen[2].Untertitel.Should().Be("Geplant · 2022");
    }

    private static IReadOnlyList<TurnierListenzeile> Zeilen(params TurnierInstanz[] turniere) =>
        TurnierGruppierung.Zeilen(turniere, vorlagen: true, suche: false, new TurnierGruppenzustand());

    private TurnierInstanz Vorlage(string name, TurnierKategorie kategorie = TurnierKategorie.Weltmeisterschaft, string variante = "") =>
        new() { Id = _naechsteId++, Name = name, Kategorie = kategorie, Variante = variante, Status = TurnierStatus.Vorlage };

    private TurnierInstanz Turnier(string name, string saison) =>
        new() { Id = _naechsteId++, Name = name, SaisonOderJahr = saison, Kategorie = TurnierKategorie.Weltmeisterschaft };
}
