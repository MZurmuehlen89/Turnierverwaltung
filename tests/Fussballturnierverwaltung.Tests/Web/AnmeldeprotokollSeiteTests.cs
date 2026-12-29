using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Web.Components.Seiten;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>Web-Seite „Anmeldeprotokoll“ (#846): Verdrahtung mit dem ViewModel.</summary>
public sealed class AnmeldeprotokollSeiteTests
{
    [Fact]
    public async Task AeltereLaden_HaengtDieNaechstenEintraegeAn()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        using (var scope = kontext.Services.CreateScope())
        {
            var daten = scope.ServiceProvider.GetRequiredService<TurnierverwaltungDbContext>();
            for (int i = 0; i <= AnmeldeprotokollService.JE_SEITE; i++)
                daten.Add(new Anmeldeeintrag { ZeitUtc = DateTime.UtcNow, Ereignis = AnmeldeEreignis.Angemeldet });
            await daten.SaveChangesAsync(Xunit.TestContext.Current.CancellationToken);
        }
        var viewModel = kontext.Services.GetRequiredService<AnmeldeprotokollViewModel>();
        await viewModel.AktivierenAsync();
        var seite = kontext.Render<AnmeldeprotokollSeite>(p => p.Add(s => s.ViewModel, viewModel));

        await seite.InvokeAsync(() => seite.FindComponent<MudButton>().Instance.OnClick.InvokeAsync());

        seite.WaitForAssertion(() => seite.FindAll("li").Should().HaveCount(AnmeldeprotokollService.JE_SEITE + 1));
        seite.FindComponents<MudButton>().Should().BeEmpty();
    }
}
