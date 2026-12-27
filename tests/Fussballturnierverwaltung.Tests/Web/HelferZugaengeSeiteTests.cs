using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Web.Components.Seiten;
using Fussballturnierverwaltung.Web.Components.Shell;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>Web-Seite „Helfer-Zugänge“ (#658): Verdrahtung mit dem ViewModel. Die Logik prüfen die ViewModel-Tests.</summary>
public sealed class HelferZugaengeSeiteTests
{
    [Fact]
    public async Task NeuerZugang_ErscheintInDerListe_UndZeigtQrCodeUndPinAufWunsch()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        using (var scope = kontext.Services.CreateScope())
        {
            var daten = scope.ServiceProvider.GetRequiredService<TurnierverwaltungDbContext>();
            daten.Add(new TurnierInstanz { Id = 1, Name = "Sommerturnier", SaisonOderJahr = "2027" });
            await daten.SaveChangesAsync();
        }
        var viewModel = kontext.Services.GetRequiredService<HelferZugaengeViewModel>();
        await viewModel.AktivierenAsync();
        var seite = kontext.Render<HelferZugaengeSeite>(p => p.Add(s => s.ViewModel, viewModel));

        await seite.InvokeAsync(async () =>
        {
            await viewModel.NeuCommand.ExecuteAsync(null);
            viewModel.Formular.Bezeichnung = "Feld 1 – Anna";
            await viewModel.SpeichernCommand.ExecuteAsync(null);
        });

        seite.WaitForAssertion(() => seite.Find("[data-testid='HelferZugaenge.ListeName']")
            .TextContent.Should().Be("Feld 1 – Anna"));
        seite.FindAll("[data-testid='HelferZugaenge.Pin']").Should().BeEmpty("erst auf Wunsch");

        await seite.InvokeAsync(() => viewModel.CodeZeigenCommand.ExecuteAsync(null));

        seite.WaitForAssertion(() =>
        {
            (seite.Find("[data-testid='HelferZugaenge.Pin']").TextContent.Length == ZugangsGeheimnisse.PIN_LAENGE)
                .Should().BeTrue();
            seite.Find("[data-testid='HelferZugaenge.QrCode']").GetAttribute("src")!.StartsWith("data:image/png;base64,")
                .Should().BeTrue();
        });
        SeitenZuordnung.Komponente(typeof(HelferZugaengeViewModel)).Should().Be(typeof(HelferZugaengeSeite));
    }
}
