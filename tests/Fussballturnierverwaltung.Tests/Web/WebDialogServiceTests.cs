using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.ViewModels;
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

    // ── Aus Vorlage (#799, K5) ─────────────────────────────

    [Fact]
    public async Task AusVorlage_OhneVorlagen_ZeigtHinweisUndErstellenBleibtGesperrt()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var anbieter = kontext.Render<MudDialogProvider>();
        var vm = VorlagenViewModel(kontext);
        Task? dialog = null;

        await anbieter.InvokeAsync(() => { dialog = kontext.Services.GetRequiredService<WebDialogService>().AusVorlageErstellenAnzeigenAsync(vm); });

        anbieter.WaitForElement("[data-testid='AusVorlage.KeineVorlagen']");
        anbieter.Find("[data-testid='AusVorlage.Erstellen']").HasAttribute("disabled").Should().BeTrue();
        anbieter.Find("[data-testid='AusVorlage.Abbrechen']").Click();
        await dialog!.WaitAsync(TimeSpan.FromSeconds(5));
        vm.ErstellteInstanz.Should().BeNull();
    }

    [Fact]
    public async Task AusVorlage_MitSaison_ErstelltDasTurnierUndSchliesst()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var db = kontext.Services.GetRequiredService<TurnierverwaltungDbContext>();
        db.Add(new TurnierInstanz { Name = "Stadtpokal", Variante = "8 Teams", Status = TurnierStatus.Vorlage });
        await db.SaveChangesAsync(Xunit.TestContext.Current.CancellationToken);
        var anbieter = kontext.Render<MudDialogProvider>();
        var vm = VorlagenViewModel(kontext);
        Task? dialog = null;
        await anbieter.InvokeAsync(() => { dialog = kontext.Services.GetRequiredService<WebDialogService>().AusVorlageErstellenAnzeigenAsync(vm); });

        anbieter.WaitForElement("[data-testid='AusVorlage.Saison']").Input("2027");
        anbieter.WaitForAssertion(() => anbieter.Find("[data-testid='AusVorlage.Erstellen']").HasAttribute("disabled").Should().BeFalse());
        anbieter.Find("[data-testid='AusVorlage.Erstellen']").Click();

        await dialog!.WaitAsync(TimeSpan.FromSeconds(5));
        vm.ErstellteInstanz!.Name.Should().Be("Stadtpokal 2027");
        anbieter.WaitForAssertion(() => anbieter.FindAll("[data-testid='AusVorlage.Erstellen']").Should().BeEmpty());
    }

    private static AusVorlageErstellenViewModel VorlagenViewModel(BunitContext kontext) => new(
        kontext.Services.GetRequiredService<TurnierInstanzService>(), kontext.Services.GetRequiredService<TurnierKlonService>());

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
