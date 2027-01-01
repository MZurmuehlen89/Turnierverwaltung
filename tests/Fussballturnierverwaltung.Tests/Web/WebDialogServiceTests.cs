using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Web.Components.Shell;
using Fussballturnierverwaltung.Web.Sitzung;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Components.Forms;
using MudBlazor;
using System.Reflection;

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
        await anbieter.AusloesenAsync("[data-testid='Dialog.Primaer']", e => e.Click());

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
        await anbieter.AusloesenAsync("[data-testid='AusVorlage.Abbrechen']", e => e.Click());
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

        await anbieter.AusloesenAsync("[data-testid='AusVorlage.Saison']", e => e.Input("2027"));
        anbieter.WaitForAssertion(() => anbieter.Find("[data-testid='AusVorlage.Erstellen']").HasAttribute("disabled").Should().BeFalse());
        await anbieter.AusloesenAsync("[data-testid='AusVorlage.Erstellen']", e => e.Click());

        await dialog!.WaitAsync(TimeSpan.FromSeconds(5));
        vm.ErstellteInstanz!.Name.Should().Be("Stadtpokal 2027");
        anbieter.WaitForAssertion(() => anbieter.FindAll("[data-testid='AusVorlage.Erstellen']").Should().BeEmpty());
    }

    /// <summary>Solange erstellt wird, schließt auch Escape den Dialog nicht: Die Seite wäre sonst wieder bedienbar, während
    /// das Kopieren noch auf ihrem DbContext läuft. Scheitert das Erstellen, gilt Escape wieder.</summary>
    [Fact]
    public async Task AusVorlage_WaehrendDesErstellens_SchliesstAuchEscapeNicht()
    {
        var speichern = new TaskCompletionSource();
        await using var kontext = KomponentenUmgebung.Erstellen(dienste => dienste.AddScoped(sp => BremsendesRepository.Um(
            new TurnierInstanzRepository(sp.GetRequiredService<TurnierverwaltungDbContext>()), speichern.Task)));
        var db = kontext.Services.GetRequiredService<TurnierverwaltungDbContext>();
        db.Add(new TurnierInstanz { Name = "Stadtpokal", Status = TurnierStatus.Vorlage });
        await db.SaveChangesAsync(Xunit.TestContext.Current.CancellationToken);
        var anbieter = kontext.Render<MudDialogProvider>();
        var vm = VorlagenViewModel(kontext);
        await anbieter.InvokeAsync(() => { _ = kontext.Services.GetRequiredService<WebDialogService>().AusVorlageErstellenAnzeigenAsync(vm); });
        await anbieter.AusloesenAsync("[data-testid='AusVorlage.Saison']", e => e.Input("2027"));
        await anbieter.WaitForAssertionAsync(() => anbieter.Find("[data-testid='AusVorlage.Erstellen']").HasAttribute("disabled").Should().BeFalse());
        DialogOptions Optionen() => ((IMudDialogInstance)anbieter.FindComponent<MudDialogContainer>().Instance).Options;

        await anbieter.AusloesenAsync("[data-testid='AusVorlage.Erstellen']", e => e.Click());

        await anbieter.WaitForAssertionAsync(() => Optionen().CloseOnEscapeKey.Should().BeFalse());

        speichern.SetException(new InvalidOperationException("Speichern gescheitert"));

        await anbieter.WaitForAssertionAsync(() =>
        {
            anbieter.Find("[data-testid='AusVorlage.Fehler']").TextContent.Should().Contain(Nutzermeldung.UNERWARTET);
            Optionen().CloseOnEscapeKey.Should().BeTrue();
        });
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

        await anbieter.AusloesenAsync("[data-testid='BildAuswahl.Abbrechen']", e => e.Click());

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
        var gross = new byte[DateiAuswahlDialog.TRANSPORTGRENZE + 1];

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

    // ── CSV-Datei und Download (#807, K6, K8) ──────────────

    [Fact]
    public async Task CsvDateiOeffnen_Datei_LiefertDieBytesAlsQuelle()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var anbieter = kontext.Render<MudDialogProvider>();
        var wahl = await CsvWahlOeffnen(kontext, anbieter);

        anbieter.WaitForElement("[data-testid='CsvAuswahl.Datei']").GetAttribute("accept").Should().Be(".csv");
        anbieter.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary([1, 2, 3], "m.csv", contentType: "text/csv"));

        var quelle = await wahl.WaitAsync(TimeSpan.FromSeconds(5));
        using var inhalt = quelle!.Oeffnen();
        using var puffer = new MemoryStream();
        await inhalt.CopyToAsync(puffer, Xunit.TestContext.Current.CancellationToken);
        puffer.ToArray().Should().Equal(1, 2, 3);
    }

    [Theory]
    [InlineData("abbrechen")]
    [InlineData("escape")]
    [InlineData("sitzungsende")]
    public async Task CsvDateiOeffnen_Abbruch_LiefertNull(string art)
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var anbieter = kontext.Render<MudDialogProvider>();
        var wahl = await CsvWahlOeffnen(kontext, anbieter);
        anbieter.WaitForElement("[data-testid='CsvAuswahl']");

        if (art == "abbrechen")
            await anbieter.AusloesenAsync("[data-testid='CsvAuswahl.Abbrechen']", e => e.Click());
        else if (art == "escape")
        {
            // Die Taste fängt MudBlazor im Browser ab (bUnit kann sie nicht auslösen): Sie muss gelten und bricht ab
            var dialog = (IMudDialogInstance)anbieter.FindComponent<MudDialogContainer>().Instance;
            dialog.Options.CloseOnEscapeKey.Should().BeTrue();
            await anbieter.InvokeAsync(dialog.Cancel);
        }
        else
            await kontext.Services.GetRequiredService<SitzungsAblauf>().OnCircuitClosedAsync(null!, CancellationToken.None);

        (await wahl.WaitAsync(TimeSpan.FromSeconds(5))).Should().BeNull();
    }

    [Fact]
    public async Task DateiSpeichernUnter_StehtSofortFest_UndLaedtErstBeimSchreibenHerunter()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var dienst = kontext.Services.GetRequiredService<WebDialogService>();

        var ziel = await dienst.DateiSpeichernUnterAsync("Spielplan_Über_2026.csv", "csv", "CSV-Datei");

        ziel!.Bezeichnung.Should().Be("Spielplan_Über_2026.csv");
        kontext.JSInterop.Invocations["turnierverwaltung.dateiHerunterladen"].Should().BeEmpty();
        await ziel.SchreibenAsync(new MemoryStream([1]));
        kontext.JSInterop.Invocations["turnierverwaltung.dateiHerunterladen"].Should().ContainSingle()
            .Which.Arguments[0].Should().Be("Spielplan_Über_2026.csv");
    }

    [Fact]
    public async Task DateiSpeichernUnter_WaehrendEinerUebertragung_ScheitertMitMeldung()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var dienst = kontext.Services.GetRequiredService<WebDialogService>();
        var ziel = await dienst.DateiSpeichernUnterAsync("Spielplan.csv", "csv", "CSV-Datei");
        var laufend = new TaskCompletionSource();
        var erste = kontext.Services.GetRequiredService<DateiUebertragung>().AusfuehrenAsync(() => laufend.Task);

        await ziel!.Invoking(z => z.SchreibenAsync(new MemoryStream([1])))
            .Should().ThrowAsync<FachlicheException>().WithMessage(DateiUebertragung.LAEUFT_SCHON);

        kontext.JSInterop.Invocations["turnierverwaltung.dateiHerunterladen"].Should().BeEmpty();
        laufend.SetResult();
        await erste;
    }

    private static async Task<Task<DateiQuelle?>> CsvWahlOeffnen(BunitContext kontext, IRenderedComponent<MudDialogProvider> anbieter)
    {
        var dienst = kontext.Services.GetRequiredService<WebDialogService>();
        Task<DateiQuelle?>? wahl = null;
        await anbieter.InvokeAsync(() => { wahl = dienst.CsvDateiOeffnenAsync(); });
        return wahl!;
    }
}

/// <summary>Das echte Turnier-Repository, nur <c>HinzufuegenAsync</c> liefert die Freigabe des Tests: ein langsames
/// Speichern, das der Test beendet.</summary>
public class BremsendesRepository : DispatchProxy
{
    private ITurnierInstanzRepository _echt = null!;
    private Task _freigabe = Task.CompletedTask;

    public static ITurnierInstanzRepository Um(ITurnierInstanzRepository echt, Task freigabe)
    {
        var proxy = Create<ITurnierInstanzRepository, BremsendesRepository>();
        var bremse = (BremsendesRepository)(object)proxy;
        (bremse._echt, bremse._freigabe) = (echt, freigabe);
        return proxy;
    }

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
        targetMethod!.Name == nameof(ITurnierInstanzRepository.HinzufuegenAsync) ? _freigabe : targetMethod.Invoke(_echt, args);
}
