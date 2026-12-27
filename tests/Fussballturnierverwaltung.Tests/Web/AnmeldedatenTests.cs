using System.Security.Claims;
using FluentAssertions;
using Fussballturnierverwaltung.Web.Anmeldung;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>Inhalt des Anmelde-Cookies (#658, #847).</summary>
public class AnmeldedatenTests
{
    /// <summary>#847 K4: So hat #658 das Cookie eines Helfers ausgestellt; er bleibt nach dem Update angemeldet.</summary>
    [Fact]
    public void CookieEinesHelferZugangs_GiltAlsBenutzerWeiter()
    {
        var cookie = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("art", "Helfer"), new Claim("kennung", "geraet-anna"), new Claim("zugang", "11")], "Anmeldung"));

        Anmeldedaten.Aus(cookie).Should().Be(new Anmeldedaten("geraet-anna", 11));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(7)]
    public void HinUndZurueck_BleibtGleich(int? kontoId)
    {
        var daten = new Anmeldedaten("kennung", kontoId);

        Anmeldedaten.Aus(daten.AlsPrincipal()).Should().Be(daten);
    }

    [Fact]
    public void NiemandAngemeldet_IstNull() => Anmeldedaten.Aus(new ClaimsPrincipal()).Should().BeNull();
}
