using FluentAssertions;
using Fussballturnierverwaltung.Web.Sitzung;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#794 K1: Was in WinUI ein Singleton ist, gilt im Web je Sitzung, und eine Seite bekommt die Dienste ihrer
/// eigenen Sitzung. Gegenprobe: mit den Registrierungen von WinUI (Singletons) werden die ersten beiden Tests rot.</summary>
public class SitzungsDiensteTests
{
    public static TheoryData<Type> Sitzungsdienste() => [.. SitzungsDienste.TYPEN];

    [Theory]
    [MemberData(nameof(Sitzungsdienste))]
    public async Task ZweiSitzungen_HabenJeEigeneInstanz(Type typ)
    {
        await using var umgebung = new WebUmgebung();
        await using var a = umgebung.SitzungOeffnen();
        await using var b = umgebung.SitzungOeffnen();

        a.ServiceProvider.GetRequiredService(typ).Should().NotBeSameAs(b.ServiceProvider.GetRequiredService(typ));
    }

    [Theory]
    [MemberData(nameof(Sitzungsdienste))]
    public async Task Seite_BekommtDieInstanzIhrerSitzung(Type typ)
    {
        await using var umgebung = new WebUmgebung(d => d.AddSondenSeite());
        await using var a = umgebung.SitzungOeffnen();
        await using var b = umgebung.SitzungOeffnen();

        var seiteA = await a.SondenSeiteOeffnenAsync();
        var seiteB = await b.SondenSeiteOeffnenAsync();

        seiteA.Seite.GetRequiredService(typ).Should().BeSameAs(a.ServiceProvider.GetRequiredService(typ));
        seiteB.Seite.GetRequiredService(typ).Should().BeSameAs(b.ServiceProvider.GetRequiredService(typ));
    }

    [Theory]
    [MemberData(nameof(Sitzungsdienste))]
    public async Task Sitzungsdienst_IstNichtFreigebbar(Type typ)
    {
        // Ein Seiten-Scope gäbe ihn sonst beim Seitenwechsel frei (Klassenkommentar von SitzungsDienste)
        await using var umgebung = new WebUmgebung();
        await using var sitzung = umgebung.SitzungOeffnen();

        var dienst = sitzung.ServiceProvider.GetRequiredService(typ);

        dienst.Should().NotBeAssignableTo<IDisposable>().And.NotBeAssignableTo<IAsyncDisposable>();
    }

    [Fact]
    public async Task Seitenwechsel_GibtDieVorigeSeiteFrei_UndBehaeltDieSitzungsdienste()
    {
        await using var umgebung = new WebUmgebung(d => d.AddSondenSeite());
        await using var sitzung = umgebung.SitzungOeffnen();
        var erste = await sitzung.SondenSeiteOeffnenAsync();
        var dienste = SitzungsDienste.TYPEN.Select(sitzung.ServiceProvider.GetRequiredService).ToList();

        var zweite = await sitzung.SondenSeiteOeffnenAsync();

        erste.Sonde.Freigegeben.Should().BeTrue();
        zweite.Sonde.Freigegeben.Should().BeFalse();
        SitzungsDienste.TYPEN.Select(zweite.Seite.GetRequiredService).Should().Equal(dienste, ReferenceEquals);
    }

    [Fact]
    public async Task SitzungsEnde_GibtDieOffeneSeiteFrei()
    {
        await using var umgebung = new WebUmgebung(d => d.AddSondenSeite());
        var sitzung = umgebung.SitzungOeffnen();
        var seite = await sitzung.SondenSeiteOeffnenAsync();

        await sitzung.DisposeAsync();

        seite.Sonde.Freigegeben.Should().BeTrue();
    }
}
