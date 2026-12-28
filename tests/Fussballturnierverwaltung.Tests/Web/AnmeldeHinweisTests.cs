using FluentAssertions;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Web.Anmeldung;

namespace Fussballturnierverwaltung.Tests.Web;

public class AnmeldeHinweisTests
{
    private static readonly TimeZoneInfo _zone = TimeZoneInfo.CreateCustomTimeZone("Test", TimeSpan.FromHours(1), "Test", "Test");

    [Fact]
    public void AbgelaufenerZugang_NenntDasEndeInOrtszeit()
    {
        var adresse = AnmeldeHinweis.Adresse(ZugangsFehler.Abgelaufen, new DateTime(2026, 12, 27, 22, 59, 0, DateTimeKind.Utc));

        adresse.Should().Be("/anmelden?grund=abgelaufen&bis=1798412340");
        AnmeldeHinweis.Text("abgelaufen", "1798412340", _zone).Should()
            .StartWith("Dieser Zugang ist am 27.12.2026 um 23:59 Uhr abgelaufen.");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("morgen")]
    [InlineData("-5")]
    [InlineData("99999999999999999")]
    public void UnlesbaresEnde_BleibtBeiDerAllgemeinenMeldung(string? ende) =>
        AnmeldeHinweis.Text("abgelaufen", ende, _zone).Should().Be(ZugangsFehler.Abgelaufen.Meldung());

    [Fact]
    public void AndererGrund_NenntKeinEnde() =>
        AnmeldeHinweis.Text("deaktiviert", "1798412340", _zone).Should().Be(ZugangsFehler.Deaktiviert.Meldung());
}
