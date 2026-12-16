using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Web.Components.Shell;
using Fussballturnierverwaltung.Web.Sitzung;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Components.Forms;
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

    // ── Bild wählen (#797, K3) ─────────────────────────────

    [Fact]
    public async Task BildWaehlen_Datei_LiefertDieBytes()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var anbieter = kontext.Render<MudDialogProvider>();
        var dienst = kontext.Services.GetRequiredService<WebDialogService>();
        Task<byte[]?>? wahl = null;
        await anbieter.InvokeAsync(() => { wahl = dienst.BilddateiWaehlenAsync(); });

        anbieter.WaitForElement("[data-testid='BildAuswahl.Datei']");
        anbieter.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary([0x89, 0x50, 0x4E, 0x47, 7], "wappen.png", contentType: "image/png"));

        (await wahl!.WaitAsync(TimeSpan.FromSeconds(5))).Should().Equal([0x89, 0x50, 0x4E, 0x47, 7]);
    }

    [Fact]
    public async Task BildWaehlen_Abbrechen_LiefertNull()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var anbieter = kontext.Render<MudDialogProvider>();
        var dienst = kontext.Services.GetRequiredService<WebDialogService>();
        Task<byte[]?>? wahl = null;
        await anbieter.InvokeAsync(() => { wahl = dienst.BilddateiWaehlenAsync(); });

        anbieter.WaitForElement("[data-testid='BildAuswahl.Abbrechen']").Click();

        (await wahl!.WaitAsync(TimeSpan.FromSeconds(5))).Should().BeNull();
    }

    [Fact]
    public async Task BildWaehlen_UeberDerTransportgrenze_ZeigtMeldungUndBleibtOffen()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var anbieter = kontext.Render<MudDialogProvider>();
        var dienst = kontext.Services.GetRequiredService<WebDialogService>();
        Task<byte[]?>? wahl = null;
        await anbieter.InvokeAsync(() => { wahl = dienst.BilddateiWaehlenAsync(); });
        var gross = new byte[BildAuswahlDialog.TRANSPORTGRENZE + 1];

        anbieter.WaitForElement("[data-testid='BildAuswahl.Datei']");
        anbieter.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary(gross, "riesig.png", contentType: "image/png"));

        anbieter.WaitForElement("[data-testid='BildAuswahl.Fehler']").TextContent.Should().Contain("riesig.png").And.Contain("10 MB");
        wahl!.IsCompleted.Should().BeFalse();
    }

    [Fact]
    public async Task BildWaehlen_SitzungEndet_GiltAlsAbgebrochen()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var anbieter = kontext.Render<MudDialogProvider>();
        var dienst = kontext.Services.GetRequiredService<WebDialogService>();
        Task<byte[]?>? wahl = null;
        await anbieter.InvokeAsync(() => { wahl = dienst.BilddateiWaehlenAsync(); });
        anbieter.WaitForElement("[data-testid='BildAuswahl']");

        await kontext.Services.GetRequiredService<SitzungsAblauf>().OnCircuitClosedAsync(null!, CancellationToken.None);

        (await wahl!.WaitAsync(TimeSpan.FromSeconds(5))).Should().BeNull();
    }
}
