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

/// <summary>Web-Seite „Benutzer“ (#847): Verdrahtung mit dem ViewModel. Die Logik prüfen die ViewModel-Tests.</summary>
public sealed class BenutzerSeiteTests
{
    [Fact]
    public async Task NeuerBenutzer_ErscheintInDerListe_LaesstSichZuordnen_UndZeigtPinAufWunsch()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        using (var scope = kontext.Services.CreateScope())
        {
            var daten = scope.ServiceProvider.GetRequiredService<TurnierverwaltungDbContext>();
            daten.Add(new TurnierInstanz { Id = 1, Name = "Sommerturnier", SaisonOderJahr = "2027" });
            await daten.SaveChangesAsync();
        }
        var viewModel = kontext.Services.GetRequiredService<BenutzerViewModel>();
        await viewModel.AktivierenAsync();
        var seite = kontext.Render<BenutzerSeite>(p => p.Add(s => s.ViewModel, viewModel));

        await seite.InvokeAsync(async () =>
        {
            await viewModel.NeuCommand.ExecuteAsync(null);
            viewModel.Formular.Name = "Anna Becker";
            await viewModel.SpeichernCommand.ExecuteAsync(null);
        });

        seite.WaitForAssertion(() => seite.Find("[data-testid='Benutzer.ListeName']").TextContent.Should().Be("Anna Becker"));
        seite.FindAll("[data-testid='Benutzer.Pin']").Should().BeEmpty("erst auf Wunsch");

        // Die Zuordnung steht in einem Kind-ViewModel: Die Seite muss auch dessen Änderungen zeichnen
        seite.WaitForAssertion(() => seite.Find("[data-testid='Zuordnung.Kandidat']"));
        await seite.InvokeAsync(() => seite.Find("[data-testid='Zuordnung.Kandidat']").Change(true));
        await seite.InvokeAsync(() => seite.Find("[data-testid='Zuordnung.Hinzufuegen']").Click());

        seite.WaitForAssertion(() => seite.Find("[data-testid='Zuordnung.Name']").TextContent.Should().Be("Sommerturnier 2027"));

        await seite.InvokeAsync(() => viewModel.CodeZeigenCommand.ExecuteAsync(null));

        seite.WaitForAssertion(() =>
        {
            (seite.Find("[data-testid='Benutzer.Pin']").TextContent.Length == ZugangsGeheimnisse.PIN_LAENGE)
                .Should().BeTrue();
            seite.Find("[data-testid='Benutzer.QrCode']").GetAttribute("src")!.StartsWith("data:image/png;base64,")
                .Should().BeTrue();
        });
        SeitenZuordnung.Komponente(typeof(BenutzerViewModel)).Should().Be(typeof(BenutzerSeite));
    }
}
