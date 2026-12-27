using FluentAssertions;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Web.Sitzung;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#658: Der Benutzer einer Browser-Sitzung gilt auch auf ihren Seiten; ohne Anmeldung gibt es keinen.</summary>
public class SitzungsBenutzerTests
{
    [Fact]
    public async Task OhneAnmeldung_GibtEsKeinenBenutzer()
    {
        await using var umgebung = new WebUmgebung();
        await using var sitzung = umgebung.SitzungOhneAnmeldung();

        var lesen = () => sitzung.ServiceProvider.GetRequiredService<IAktuellerBenutzer>().Aktuell;

        lesen.Should().Throw<NichtAngemeldetException>();
    }

    [Fact]
    public async Task Seite_SiehtDenBenutzerIhrerSitzung_AuchNachDemAbmelden()
    {
        await using var umgebung = new WebUmgebung(d => d.AddSondenSeite());
        await using var anna = umgebung.SitzungOeffnen(Benutzer.Helfer(1, "Feld 1 – Anna"));
        await using var host = umgebung.SitzungOeffnen();
        var seiteAnna = (await anna.SondenSeiteOeffnenAsync()).Seite.GetRequiredService<IAktuellerBenutzer>();
        var seiteHost = (await host.SondenSeiteOeffnenAsync()).Seite.GetRequiredService<IAktuellerBenutzer>();

        seiteAnna.Aktuell.Should().Be(Benutzer.Helfer(1, "Feld 1 – Anna"));
        seiteHost.Aktuell.IstAdministrator.Should().BeTrue();

        anna.ServiceProvider.GetRequiredService<SitzungsBenutzer>().Abmelden();

        FluentActions.Invoking(() => seiteAnna.Aktuell).Should().Throw<NichtAngemeldetException>();
        seiteHost.Aktuell.IstAdministrator.Should().BeTrue("andere Sitzungen bleiben angemeldet");
    }

    [Fact]
    public void NurEinHelferDarfNurLesen()
    {
        Benutzer.Helfer(1, "Anna").NurLesen.Should().BeTrue();
        Benutzer.Helfer(1, "Anna").IstAdministrator.Should().BeFalse();
        Benutzer.Administrator.NurLesen.Should().BeFalse();
        Benutzer.Server.NurLesen.Should().BeFalse();
        Benutzer.Server.IstAdministrator.Should().BeFalse();
        new HostBenutzer().Aktuell.Should().Be(Benutzer.Administrator, "WinUI auf dem Host ist immer Administrator (K1)");
    }
}
