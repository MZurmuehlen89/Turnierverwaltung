using FluentAssertions;
using Fussballturnierverwaltung.Application.Ranglisten.Eingaben;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Tests.Validierung;

public class RanglisteValidatorTests
{
    private readonly RanglisteValidator _validator = new();

    private static RanglisteErstellenEingabe GueltigeEingabe(
        IReadOnlyList<RanglistenEintragEingabe>? eintraege = null) =>
        new("FIFA-Weltrangliste", new DateOnly(2026, 1, 1), "Manuell",
            eintraege ??
            [
                new RanglistenEintragEingabe(1, 1, 100),
                new RanglistenEintragEingabe(2, 2, 90)
            ]);

    [Fact]
    public void GueltigeEingabe_IstGueltig()
    {
        _validator.Validieren(GueltigeEingabe()).IstGueltig.Should().BeTrue();
    }

    [Fact]
    public void LeererName_IstUngueltig()
    {
        var eingabe = new RanglisteErstellenEingabe("", new DateOnly(2026, 1, 1), "Manuell", []);
        _validator.Validieren(eingabe).IstUngueltig.Should().BeTrue();
    }

    [Fact]
    public void OhneEintraege_IstGueltig()
    {
        // Eine leere Rangliste ist ein gültiger Zwischenstand (z.B. direkt nach dem Anlegen)
        _validator.Validieren(GueltigeEingabe(eintraege: [])).IstGueltig.Should().BeTrue();
    }

    [Fact]
    public void DoppelteMannschaft_IstUngueltig()
    {
        var ergebnis = _validator.Validieren(GueltigeEingabe(eintraege:
        [
            new RanglistenEintragEingabe(1, 1, 100),
            new RanglistenEintragEingabe(1, 2, 90)
        ]));

        ergebnis.IstUngueltig.Should().BeTrue();
        ergebnis.Fehler.Should().ContainMatch("*mehrfach*");
    }

    [Fact]
    public void DoppelterRang_IstUngueltig()
    {
        var ergebnis = _validator.Validieren(GueltigeEingabe(eintraege:
        [
            new RanglistenEintragEingabe(1, 1, 100),
            new RanglistenEintragEingabe(2, 1, 90)
        ]));

        ergebnis.IstUngueltig.Should().BeTrue();
        ergebnis.Fehler.Should().ContainMatch("*Rang*mehrfach*");
    }

    [Fact]
    public void RangKleinerEins_IstUngueltig()
    {
        var ergebnis = _validator.Validieren(GueltigeEingabe(eintraege:
        [
            new RanglistenEintragEingabe(1, 0, 100)
        ]));

        ergebnis.IstUngueltig.Should().BeTrue();
    }

    [Fact]
    public void NegativePunkte_IstUngueltig()
    {
        var ergebnis = _validator.Validieren(GueltigeEingabe(eintraege:
        [
            new RanglistenEintragEingabe(1, 1, -5)
        ]));

        ergebnis.IstUngueltig.Should().BeTrue();
    }

    [Fact]
    public void PunkteOhneWert_IstGueltig()
    {
        // Punkte sind optional (z.B. reine Rang-Rangliste ohne Punktesystem)
        _validator.Validieren(GueltigeEingabe(eintraege:
        [
            new RanglistenEintragEingabe(1, 1, null),
            new RanglistenEintragEingabe(2, 2, null)
        ])).IstGueltig.Should().BeTrue();
    }

    // Profigrenze der Ligapyramide (#393): leer erlaubt, sonst mindestens Spielklasse 1.
    [Theory]
    [InlineData(null, true)]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public void Profigrenze_LeerOderMindestensEins(int? profigrenze, bool gueltig) =>
        _validator.Validieren(GueltigeEingabe() with { ProfigrenzeSpielklasse = profigrenze }).IstGueltig.Should().Be(gueltig);

    // ── Länder-Ranglisten (#729) ─────────────────────────────────────────────

    private static RanglisteErstellenEingabe LaenderEingabe(params LandRanglistenEintragEingabe[] eintraege) =>
        new("UEFA-Länderwertung", new DateOnly(2026, 1, 1), "Kassies", [], Art: RanglistenArt.Laender, LandEintraege: eintraege);

    [Fact]
    public void Laender_GueltigMitDreiNachkommastellen() =>
        _validator.Validieren(LaenderEingabe(new LandRanglistenEintragEingabe(1, 1, 119.519m), new LandRanglistenEintragEingabe(2, 2, 99.946m))).IstGueltig.Should().BeTrue();

    [Fact]
    public void Laender_LeereListe_IstGueltig() =>
        _validator.Validieren(LaenderEingabe()).IstGueltig.Should().BeTrue();

    [Fact]
    public void Laender_DoppeltesLand_IstUngueltig() =>
        _validator.Validieren(LaenderEingabe(new LandRanglistenEintragEingabe(1, 1, 1m), new LandRanglistenEintragEingabe(1, 2, 1m))).IstUngueltig.Should().BeTrue();

    [Fact]
    public void Laender_DoppelterRang_IstUngueltig() =>
        _validator.Validieren(LaenderEingabe(new LandRanglistenEintragEingabe(1, 1, 1m), new LandRanglistenEintragEingabe(2, 1, 1m))).IstUngueltig.Should().BeTrue();

    [Fact]
    public void Laender_RangUnterEins_IstUngueltig() =>
        _validator.Validieren(LaenderEingabe(new LandRanglistenEintragEingabe(1, 0, 1m))).IstUngueltig.Should().BeTrue();

    [Fact]
    public void Laender_NegativePunkte_IstUngueltig() =>
        _validator.Validieren(LaenderEingabe(new LandRanglistenEintragEingabe(1, 1, -0.5m))).IstUngueltig.Should().BeTrue();

    [Fact]
    public void Laender_VierNachkommastellen_IstUngueltig() =>
        _validator.Validieren(LaenderEingabe(new LandRanglistenEintragEingabe(1, 1, 1.2345m))).IstUngueltig.Should().BeTrue();

    [Theory]
    [InlineData(999999.999, true)]
    [InlineData(1000000, false)]
    public void Laender_PunkteObergrenzeDerSpalte(double punkte, bool gueltig) =>
        _validator.Validieren(LaenderEingabe(new LandRanglistenEintragEingabe(1, 1, (decimal)punkte))).IstGueltig.Should().Be(gueltig);

    [Fact]
    public void Laender_MitMannschaftsEintraegen_IstUngueltig() =>
        _validator.Validieren(LaenderEingabe() with { Eintraege = [new RanglistenEintragEingabe(1, 1, 5)] })
            .IstUngueltig.Should().BeTrue();

    [Fact]
    public void Mannschaften_MitLandEintraegen_IstUngueltig() =>
        _validator.Validieren(GueltigeEingabe() with { LandEintraege = [new(1, 1, 1m)] }).IstUngueltig.Should().BeTrue();

    [Fact]
    public void Laender_MitAbschnittenProfigrenzeOderPokalsieger_IstUngueltig()
    {
        _validator.Validieren(LaenderEingabe() with { Abschnitte = [new(null, "Liga", 1, 18)] }).IstUngueltig.Should().BeTrue();
        _validator.Validieren(LaenderEingabe() with { ProfigrenzeSpielklasse = 2 }).IstUngueltig.Should().BeTrue();
        _validator.Validieren(LaenderEingabe() with { PokalsiegerId = 3 }).IstUngueltig.Should().BeTrue();
    }

    [Fact]
    public void Aktualisieren_PruefenachGespeicherterArt()
    {
        var eingabe = new RanglisteAktualisierenEingabe("X", new DateOnly(2026, 1, 1), "", [], LandEintraege: [new(1, 1, 1m)]);
        _validator.Validieren(eingabe, RanglistenArt.Laender).IstGueltig.Should().BeTrue();
        _validator.Validieren(eingabe, RanglistenArt.Mannschaften).IstUngueltig.Should().BeTrue();
    }

    [Fact]
    public void Aktualisieren_PruefAuchPokalsieger()
    {
        var eingabe = new RanglisteAktualisierenEingabe("X", new DateOnly(2026, 1, 1), "", [], PokalsiegerId: 3);
        _validator.Validieren(eingabe, RanglistenArt.Laender).IstUngueltig.Should().BeTrue();
        _validator.Validieren(eingabe, RanglistenArt.Mannschaften).IstGueltig.Should().BeTrue();
    }
}
