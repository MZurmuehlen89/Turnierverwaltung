using FluentAssertions;
using Fussballturnierverwaltung.Web.Bilder;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#797 K4: Der Schlüssel ist der SHA-256 des Inhalts (base64url). #814: Die Ablage hält ein Bild nur,
/// solange es angemeldet ist.</summary>
public class BildAblageTests
{
    private static readonly byte[] _png = [0x89, 0x50, 0x4E, 0x47, 1, 2, 3];

    [Fact]
    public void GleicherInhalt_GibtGleichenSchluessel_AuchBeiAndererInstanz()
    {
        var ablage = new BildAblage();

        ablage.Anmelden(_png).Should().Be(ablage.Anmelden((byte[])_png.Clone()));
    }

    [Fact]
    public void AndererInhalt_GibtAndernSchluessel()
    {
        var ablage = new BildAblage();

        ablage.Anmelden(_png).Should().NotBe(ablage.Anmelden([0x89, 0x50, 0x4E, 0x47, 9]));
    }

    [Fact]
    public void Schluessel_IstBase64UrlOhneFuellzeichen()
    {
        var schluessel = new BildAblage().Anmelden(_png);

        schluessel.Should().MatchRegex("^[A-Za-z0-9_-]{43}$");
    }

    [Fact]
    public void Holen_LiefertDenInhaltZumSchluessel_UnbekanntesNicht()
    {
        var ablage = new BildAblage();
        var schluessel = ablage.Anmelden(_png);

        ablage.Holen(schluessel, out var inhalt).Should().BeTrue();
        inhalt.Should().Equal(_png);
        ablage.Holen("unbekannt", out _).Should().BeFalse();
    }

    [Fact]
    public void ZweiteAnfrageDerselbenInstanz_HashtNichtNeu()
    {
        var ablage = new BildAblage();
        var inhalt = (byte[])_png.Clone();
        var schluessel = ablage.Anmelden(inhalt);

        // Der Inhalt ändert sich nach dem ersten Aufruf: Nur ein gemerkter Schlüssel liefert noch den alten Wert.
        inhalt[4] = 99;

        ablage.Anmelden(inhalt).Should().Be(schluessel);
    }

    [Fact]
    public void LetzteAbmeldung_EntferntDasBild()
    {
        var ablage = new BildAblage();
        var schluessel = ablage.Anmelden(_png);

        ablage.Abmelden(schluessel);

        ablage.Holen(schluessel, out _).Should().BeFalse();
    }

    [Fact]
    public void ZweimalAngemeldet_BleibtBisZurZweitenAbmeldung()
    {
        var ablage = new BildAblage();
        var schluessel = ablage.Anmelden(_png);
        ablage.Anmelden((byte[])_png.Clone());

        ablage.Abmelden(schluessel);

        ablage.Holen(schluessel, out var inhalt).Should().BeTrue();
        inhalt.Should().Equal(_png);
    }

    [Fact]
    public void ErneuteAnmeldungNachDemEntfernen_LiefertDasBildWieder()
    {
        var ablage = new BildAblage();
        ablage.Abmelden(ablage.Anmelden(_png));

        var schluessel = ablage.Anmelden(_png);

        ablage.Holen(schluessel, out _).Should().BeTrue();
    }

    [Theory]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0 }, "image/png")]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }, "image/jpeg")]
    [InlineData(new byte[] { 1, 2, 3 }, "application/octet-stream")]
    [InlineData(new byte[0], "application/octet-stream")]
    public void ContentType_KommtAusDerDateisignatur(byte[] inhalt, string erwartet) =>
        BildAblage.ContentType(inhalt).Should().Be(erwartet);
}
