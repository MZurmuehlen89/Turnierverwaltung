using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Praesentation;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Rauchtest der Testumgebung (#782): belegt die DI-Verdrahtung der ViewModels, die bisher nur der
/// GUI-Start zeigte.</summary>
public class ViewModelUmgebungTests
{
    /// <summary>Alle in <c>AddPraesentation</c> registrierten Typen — so fällt ein neues ViewModel ohne
    /// Registrierung in der Umgebung hier auf, nicht erst im GUI-Test.</summary>
    public static TheoryData<Type> RegistrierteViewModels()
    {
        var daten = new TheoryData<Type>();
        foreach (var beschreibung in new ServiceCollection().AddPraesentation())
            daten.Add(beschreibung.ServiceType);
        return daten;
    }

    [Theory]
    [MemberData(nameof(RegistrierteViewModels))]
    public void JedesRegistrierteViewModel_LaesstSichErzeugen(Type typ)
    {
        using var kontext = new SammelKontext();
        using var umgebung = new ViewModelUmgebung();

        var viewModel = umgebung.Erzeugen(typ);

        viewModel.Should().BeOfType(typ);
    }

    [Fact]
    public void Vorbereiten_LegtDatenAnUndDasViewModelLaedtSieNeu()
    {
        using var umgebung = new ViewModelUmgebung();

        umgebung.Vorbereiten(ctx => ctx.Regelwerke.Add(new Regelwerk { Name = "Liga" }));

        umgebung.Kontext.ChangeTracker.Entries().Should().BeEmpty("das ViewModel soll die Daten laden, nicht schon vorfinden");
        umgebung.Kontext.Regelwerke.Single().Name.Should().Be("Liga");
    }

    [Fact]
    public void ZweiViewModels_TeilenSichDenKontextDerUmgebung()
    {
        using var umgebung = new ViewModelUmgebung();

        umgebung.Erzeugen<RundenViewModel>().Should().BeSameAs(umgebung.Erzeugen<RundenViewModel>(),
            "RundenViewModel ist Scoped, damit Turnierliste und Runden dieselbe Instanz sehen");
    }
}
