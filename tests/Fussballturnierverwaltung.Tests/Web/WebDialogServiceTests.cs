using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Web.Sitzung;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#794: Rückfrage und Bestätigung im Browser; ein offener Dialog hält das Ende der Sitzung nicht auf.</summary>
public class WebDialogServiceTests
{
    [Fact]
    public async Task Bestaetigen_Ja_LiefertTrue()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var anbieter = kontext.Render<MudDialogProvider>();
        var dienst = kontext.Services.GetRequiredService<WebDialogService>();
        Task<bool>? frage = null;

        // Anweisung statt Ausdruck: InvokeAsync wartete sonst auf die Antwort
        await anbieter.InvokeAsync(() => { frage = dienst.BestaetigenAsync("Regelwerk löschen?", "Wirklich?"); });
        anbieter.WaitForElement("[data-testid='Dialog.Primaer']").Click();

        (await frage!.WaitAsync(TimeSpan.FromSeconds(5))).Should().BeTrue();
    }

    [Fact]
    public async Task SitzungEndetMitOffenemDialog_RueckfrageGiltAlsAbgebrochen()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var anbieter = kontext.Render<MudDialogProvider>();
        var dienst = kontext.Services.GetRequiredService<WebDialogService>();
        Task<UngespeichertAntwort>? frage = null;
        await anbieter.InvokeAsync(() => { frage = dienst.UngespeicherteAenderungenAbfragenAsync(); });
        anbieter.WaitForElement("[data-testid='Dialog']");

        await kontext.Services.GetRequiredService<SitzungsAblauf>().OnCircuitClosedAsync(null!, CancellationToken.None);

        (await frage!.WaitAsync(TimeSpan.FromSeconds(5))).Should().Be(UngespeichertAntwort.Abbrechen);
    }
}
