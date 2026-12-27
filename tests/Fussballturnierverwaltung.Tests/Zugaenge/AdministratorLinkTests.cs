using FluentAssertions;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Infrastructure.Zugaenge;
using Microsoft.AspNetCore.DataProtection;

namespace Fussballturnierverwaltung.Tests.Zugaenge;

/// <summary>#658 K3: Der Einmal-Link gilt einmal, kurz und nur für den Serverlauf, vor dem er entstand.</summary>
public class AdministratorLinkTests
{
    private static readonly Uri _server = new("http://localhost:5080");

    private readonly StellbareZeit _zeit = new();
    private readonly GeheimnisSchutz _schutz = new(new EphemeralDataProtectionProvider());

    /// <summary>App und Server sind eigene Programme mit demselben Schlüsselring.</summary>
    private AdministratorLink Programm() => new(_schutz, _zeit);

    private static string Code(Uri link) => link.Fragment[1..];

    [Fact]
    public void Link_GiltGenauEinmal()
    {
        var server = Programm();
        var code = Code(Programm().Ausstellen(_server));

        server.Einloesen(code).Should().BeTrue();
        server.Einloesen(code).Should().BeFalse();
        server.Einloesen(Code(Programm().Ausstellen(_server))).Should().BeTrue("der nächste ist ein neuer");
    }

    [Fact]
    public void Link_LaeuftAb()
    {
        var server = Programm();
        var code = Code(Programm().Ausstellen(_server));

        _zeit.Weiter(AdministratorLink.GUELTIG);

        server.Einloesen(code).Should().BeFalse();
    }

    [Fact]
    public void Link_GiltNachEinemNeustartDesServersNicht()
    {
        var code = Code(Programm().Ausstellen(_server));
        _zeit.Weiter(TimeSpan.FromSeconds(1));

        Programm().Einloesen(code).Should().BeFalse("der neue Lauf weiß nicht, ob er schon benutzt ist");
    }

    [Theory]
    [InlineData("")]
    [InlineData("quatsch")]
    public void FremderText_GiltNicht(string code) => Programm().Einloesen(code).Should().BeFalse();

    [Fact]
    public void AndererZweckOderSchluesselring_GiltNicht()
    {
        var server = Programm();

        server.Einloesen(_schutz.Schuetzen("Anderer Zweck", $"x|{_zeit.Jetzt.Ticks}")).Should().BeFalse();
        server.Einloesen(Code(new AdministratorLink(new GeheimnisSchutz(new EphemeralDataProtectionProvider()), _zeit)
            .Ausstellen(_server))).Should().BeFalse();
    }
}
