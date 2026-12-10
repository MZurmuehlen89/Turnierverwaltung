using FluentAssertions;

namespace GuiTest.Framework.Tests;

public class ItemMatcherTests
{
    private const string TYPNAME = "Fussballturnierverwaltung.Domain.Entitaeten.Turniere.TurnierInstanz";

    [Fact]
    public void Matches_AlleTexteExaktAngezeigt_Trifft()
    {
        ItemMatcher.Matches(TYPNAME, ["Mini-Turnier", "8 Teams"], ["Mini-Turnier", "8 Teams"]).Should().BeTrue();
    }

    [Fact]
    public void Matches_TeilstringReichtNicht()
    {
        ItemMatcher.Matches(TYPNAME, ["FIFA WM", "48 Teams"], ["8 Teams"]).Should().BeFalse();
    }

    [Fact]
    public void Matches_EinTextFehlt_TrifftNicht()
    {
        ItemMatcher.Matches(TYPNAME, ["Mini-Turnier", "4 Teams"], ["Mini-Turnier", "8 Teams"]).Should().BeFalse();
    }

    [Fact]
    public void Matches_EinzelnerTextGleichDemNamen_Trifft()
    {
        ItemMatcher.Matches("Halbfinale", [], ["Halbfinale"]).Should().BeTrue();
    }

    [Fact]
    public void Matches_AngezeigterTextMitLeerzeichenAmEnde_Trifft()
    {
        ItemMatcher.Matches(TYPNAME, ["Bayern München "], ["Bayern München"]).Should().BeTrue();
    }

    [Fact]
    public void Matches_OhneGesuchteTexte_TrifftNie()
    {
        ItemMatcher.Matches("", [], []).Should().BeFalse();
    }

    // ── Suche über den UIA-Namen (#778) ───────────────────────────────────

    [Fact]
    public void NameKey_EinTextBleibtUnveraendert() =>
        ItemMatcher.NameKey(["Spanien"]).Should().Be("Spanien");

    [Fact]
    public void NameKey_MehrereTexteMitLeerzeichenVerbunden() =>
        ItemMatcher.NameKey(["Mini-Turnier", "8 Teams"]).Should().Be("Mini-Turnier 8 Teams");

    [Fact]
    public void NameReflectsDisplay_NameIstDerAnzeigetext_Ja() =>
        ItemMatcher.NameReflectsDisplay("Spanien", ["Spanien"], "Spanien").Should().BeTrue();

    [Fact]
    public void NameReflectsDisplay_NameIstDieVerbundenenAnzeigetexte_Ja() =>
        ItemMatcher.NameReflectsDisplay("Mini-Turnier 8 Teams", ["Mini-Turnier", " 8 Teams "], "").Should().BeTrue();

    [Fact]
    public void NameReflectsDisplay_NameIstNurDerTypname_Nein() =>
        ItemMatcher.NameReflectsDisplay(TYPNAME, ["Mini-Turnier", "8 Teams"], TYPNAME).Should().BeFalse();

    [Fact]
    public void NameReflectsDisplay_OhneTextelementeZaehltDerNameNachDemRealisieren_Ja() =>
        ItemMatcher.NameReflectsDisplay("Afghanistan", [], "Afghanistan").Should().BeTrue();

    [Fact]
    public void NameReflectsDisplay_OhneTextelementeUndNameVorherAnders_Nein() =>
        ItemMatcher.NameReflectsDisplay(TYPNAME, [], "Afghanistan").Should().BeFalse();

    [Fact]
    public void NameReflectsDisplay_EintragZeigtNichts_Nein() =>
        ItemMatcher.NameReflectsDisplay("", [], "").Should().BeFalse();
}
