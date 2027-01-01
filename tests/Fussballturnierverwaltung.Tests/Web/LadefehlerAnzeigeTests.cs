using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Tests.Praesentation;
using Fussballturnierverwaltung.Web.Components.Seiten.Turniere;
using Microsoft.Extensions.DependencyInjection;
using static Fussballturnierverwaltung.Tests.Web.RundenReiterTests;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#835 K3: Nach einem gescheiterten Laden steht in „Runden“ und „Turnierkopf“ nur die Meldung.</summary>
public class LadefehlerAnzeigeTests
{
    [Fact]
    public async Task Runden_ZeigtNurDieMeldung()
    {
        await using var kontext = Umgebung();

        var (reiter, _) = await RendernAsync(kontext, Turnier(Domain.Enums.TurnierStatus.Geplant));

        reiter.Markup.Should().Contain(Nutzermeldung.UNERWARTET).And.NotContain("Noch keine Runden");
        reiter.FindAll("[data-testid='Runden.Liste']").Should().BeEmpty();
    }

    [Fact]
    public async Task Turnierkopf_ZeigtNurDieMeldung()
    {
        await using var kontext = Umgebung();
        var turnier = await SpeichernAsync(kontext, Turnier(Domain.Enums.TurnierStatus.Geplant));
        var vm = kontext.Services.GetRequiredService<TurnierkopfViewModel>();
        await vm.InstanzSetzenAsync(turnier);

        var formular = kontext.Render<TurnierkopfFormular>(p => p.Add(r => r.ViewModel, vm));

        formular.Markup.Should().Contain(Nutzermeldung.UNERWARTET).And.NotContain("Turnier auswählen");
        formular.FindAll("[data-testid='Turnierkopf.Name']").Should().BeEmpty();
    }

    private static BunitContext Umgebung() => KomponentenUmgebung.Erstellen(dienste =>
        dienste.AddScoped(_ => AusfallendeAbfrage.Als<ITurnierInstanzRepository>()));
}
