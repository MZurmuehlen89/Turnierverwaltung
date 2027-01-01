using AngleSharp.Dom;
using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Web.Components.Seiten;
using Fussballturnierverwaltung.Web.Components.Shell;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#799 K1/K2: Turniere im Browser – Zustände der Liste (lädt, leer, keine Treffer, nichts gewählt), der
/// Umschalter Turniere/Vorlagen und der Turnierkopf. Die Logik prüfen die ViewModel-Tests.</summary>
public class TurniereSeiteTests
{
    private const string EINTRAEGE = "[data-testid='Turniere.ListeName']";
    private const string FORMULAR_HINWEIS = "[data-testid='Turnierkopf.Formular'] .hinweis";

    [Fact]
    public void Turniere_IstAlsSeiteZugeordnet() =>
        SeitenZuordnung.Komponente(typeof(TurnierlisteViewModel)).Should().Be<TurniereSeite>();

    [Fact]
    public async Task Laedt_ZeigtPlatzhalterzeilenStattListe()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var vm = kontext.Services.GetRequiredService<TurnierlisteViewModel>();

        var seite = kontext.Render<TurniereSeite>(p => p.Add(s => s.ViewModel, vm));

        seite.FindAll(".platzhalter-zeile").Should().NotBeEmpty();
        seite.FindAll("[data-testid='Turniere.Liste']").Should().BeEmpty();
    }

    [Fact]
    public async Task Leer_ZeigtHinweisJeAnsicht()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await RendernAsync(kontext);

        seite.Find(".turniere-liste .hinweis").TextContent.Should().Contain("Noch keine Turniere");
        seite.Find(FORMULAR_HINWEIS).TextContent.Should().Be("Turnier auswählen oder „Neu“ in der Befehlsleiste klicken.");

        await seite.InvokeAsync(() => seite.Find("[data-testid='Turniere.AnsichtVorlagen']").Click());

        seite.WaitForAssertion(() => seite.Find(".turniere-liste .hinweis").TextContent.Should().Contain("Noch keine Vorlagen"));
    }

    [Fact]
    public async Task Liste_FolgtUmschalterUndSuche()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await RendernAsync(kontext, Turnier("Stadtpokal"), Turnier("Hallencup"),
            Turnier("Muster-Liga", TurnierStatus.Vorlage));

        seite.FindAll(EINTRAEGE).Select(e => e.TextContent).Should().Equal("Hallencup", "Stadtpokal");

        await seite.InvokeAsync(() => seite.Find("[data-testid='Turniere.AnsichtVorlagen']").Click());
        seite.WaitForAssertion(() => seite.FindAll(EINTRAEGE).Select(e => e.TextContent).Should().Equal("Muster-Liga"));

        await seite.InvokeAsync(() => seite.Find("[data-testid='Turniere.Suche']").Input("gibt es nicht"));
        seite.WaitForAssertion(() => seite.Find(".auswahlliste-leer").TextContent.Should().Be("Kein Turnier passt zur Suche."));
    }

    /// <summary>#551 K8: Auf- und Zuklappen per Klick auf den Kopf und per Pfeil rechts/links.</summary>
    [Fact]
    public async Task Gruppenkopf_KlapptPerKlickUndPfeiltasten()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext, Turnier("Stadtpokal"));
        IElement Kopf() => seite.Find("[data-testid='Turniere.Liste'] [role='treeitem'][aria-level='1']");
        IElement Liste() => seite.Find("[data-testid='Turniere.Liste']");
        Liste().GetAttribute("role").Should().Be("tree");
        Kopf().GetAttribute("aria-expanded").Should().Be("true");

        await seite.InvokeAsync(() => Kopf().Click());

        seite.WaitForAssertion(() => seite.FindAll(EINTRAEGE).Should().BeEmpty());
        Kopf().GetAttribute("aria-expanded").Should().Be("false");
        Kopf().GetAttribute("aria-selected").Should().Be("true");
        vm.TabKoordinator.AusgewaehlteInstanz.Should().BeNull("ein Gruppenkopf wählt kein Turnier");

        await seite.InvokeAsync(() => Liste().KeyDown("ArrowRight"));
        seite.WaitForAssertion(() => seite.FindAll(EINTRAEGE).Should().ContainSingle());

        await seite.InvokeAsync(() => Liste().KeyDown("ArrowLeft"));
        seite.WaitForAssertion(() => seite.FindAll(EINTRAEGE).Should().BeEmpty());

        await seite.InvokeAsync(() => Liste().KeyDown("Enter"));
        seite.WaitForAssertion(() => seite.FindAll(EINTRAEGE).Should().ContainSingle());
    }

    [Fact]
    public async Task Auswahl_FuelltDenTurnierkopf()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await RendernAsync(kontext, Turnier("Stadtpokal"));

        await seite.InvokeAsync(() => seite.Find("[data-testid='Turniere.Liste'] [role='treeitem'][aria-level='2']").Click());

        seite.WaitForAssertion(() => seite.Find("[data-testid='Turnierkopf.Name']").GetAttribute("value").Should().Be("Stadtpokal"));
        seite.FindAll(FORMULAR_HINWEIS).Should().BeEmpty();
        seite.FindAll("[data-testid='Turnierkopf.Meldungen']").Should().BeEmpty();
    }

    [Fact]
    public async Task Neu_InDerVorlagenAnsicht_LegtEineVorlageAnUndMeldetDenFehlendenNamen()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext);
        await seite.InvokeAsync(() => seite.Find("[data-testid='Turniere.AnsichtVorlagen']").Click());

        await seite.InvokeAsync(() => { vm.TurnierkopfVm.NeuCommand.Execute(null); });

        seite.WaitForAssertion(() => seite.Find("[data-testid='Turnierkopf.Meldungen']").TextContent.Should().Contain("Fehler"));
        vm.TurnierkopfVm.Status.Wert.Should().Be(TurnierStatus.Vorlage);
        seite.Find("[data-testid='Turnierkopf.Name']").GetAttribute("aria-invalid").Should().Be("true");
    }

    [Fact]
    public async Task TitelGastgeber_ZeilenLassenSichHinzufuegenUndEntfernen()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext);
        await seite.InvokeAsync(() => { vm.TurnierkopfVm.NeuCommand.Execute(null); });
        seite.WaitForElement("[data-testid='Turnierkopf.TitelGastgeberKopf']");
        await seite.InvokeAsync(() => seite.Find("[data-testid='Turnierkopf.TitelGastgeberKopf']").Click());

        seite.WaitForElement("[data-testid='Turnierkopf.GastgeberHinzufuegen']");
        await seite.InvokeAsync(() => seite.Find("[data-testid='Turnierkopf.GastgeberHinzufuegen']").Click());
        seite.WaitForAssertion(() => seite.FindAll("[data-testid='Turnierkopf.GastgeberAuswahl']").Should().ContainSingle());

        await seite.InvokeAsync(() => seite.Find("[data-testid='Turnierkopf.GastgeberEntfernen']").Click());
        seite.WaitForAssertion(() => seite.FindAll("[data-testid='Turnierkopf.GastgeberAuswahl']").Should().BeEmpty());
    }

    /// <summary>#856 K5: Während Speichern und Neuladen nimmt das Formular nichts an.</summary>
    [Fact]
    public async Task Eingabesperre_SperrtDieFelderDesKopfs()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext);
        await seite.InvokeAsync(() => { vm.TurnierkopfVm.NeuCommand.Execute(null); });
        seite.WaitForElement("[data-testid='Turnierkopf.Name']");

        IDisposable? sperre = null;
        await seite.InvokeAsync(() => { sperre = vm.TurnierkopfVm.EingabeSperren(); });
        seite.WaitForAssertion(() => seite.Find("[data-testid='Turnierkopf.Name']").Closest("fieldset")!
            .HasAttribute("disabled").Should().BeTrue());

        await seite.InvokeAsync(() => sperre!.Dispose());
        seite.WaitForAssertion(() => seite.Find("[data-testid='Turnierkopf.Name']").Closest("fieldset")!
            .HasAttribute("disabled").Should().BeFalse());
    }

    // ── Reiter (#816 K1) ──────────────────────────────────

    private const string RUNDEN_REITER = "[data-testid='Turniere.Reiter.Runden']";

    [Fact]
    public async Task Reiter_OhneGespeichertesTurnier_IstRundenGesperrtMitGrund()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext, Turnier("Stadtpokal"));

        seite.Find(RUNDEN_REITER).HasAttribute("disabled").Should().BeTrue();
        seite.Find("[data-testid='Turniere.Reiter.RundenGrund']").TextContent
            .Should().Be("Runden, Vorbelegung und Turnierteam gibt es, sobald das Turnier gespeichert ist.");

        await seite.InvokeAsync(() => seite.Find("[data-testid='Turniere.Liste'] [role='treeitem'][aria-level='2']").Click());
        seite.WaitForAssertion(() => seite.Find(RUNDEN_REITER).HasAttribute("disabled").Should().BeFalse());

        await seite.InvokeAsync(() => vm.TurnierkopfVm.NeuCommand.Execute(null));

        seite.WaitForAssertion(() => seite.Find(RUNDEN_REITER).HasAttribute("disabled").Should().BeTrue());
    }

    [Fact]
    public async Task Reiter_Wechsel_BehaeltDieEingaben_UndDieBefehleFolgen()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext, Turnier("Stadtpokal"));
        await seite.InvokeAsync(() => seite.Find("[data-testid='Turniere.Liste'] [role='treeitem'][aria-level='2']").Click());
        seite.WaitForAssertion(() => seite.Find("[data-testid='Turnierkopf.Name']").GetAttribute("value").Should().Be("Stadtpokal"));
        await seite.InvokeAsync(() => seite.Find("[data-testid='Turnierkopf.Name']").Input("Stadtpokal neu"));

        await seite.InvokeAsync(() => seite.Find(RUNDEN_REITER).Click());

        seite.WaitForAssertion(() => seite.FindAll("[data-testid='Turnierkopf.Name']").Should().BeEmpty());
        vm.NeuBefehl.Should().BeSameAs(vm.RundenVm.NeuBefehl);

        await seite.InvokeAsync(() => seite.Find("[data-testid='Turniere.Reiter.Turnierkopf']").Click());

        seite.WaitForAssertion(() => seite.Find("[data-testid='Turnierkopf.Name']").GetAttribute("value").Should().Be("Stadtpokal neu"));
        vm.NeuBefehl.Should().BeSameAs(vm.TurnierkopfVm.NeuBefehl);
    }

    [Fact]
    public async Task Reiter_AbwahlAufRunden_ZeigtDenHinweis()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext, Turnier("Stadtpokal"));
        await seite.InvokeAsync(() => seite.Find("[data-testid='Turniere.Liste'] [role='treeitem'][aria-level='2']").Click());
        seite.WaitForAssertion(() => seite.Find(RUNDEN_REITER).HasAttribute("disabled").Should().BeFalse());
        await seite.InvokeAsync(() => seite.Find(RUNDEN_REITER).Click());

        await seite.InvokeAsync(() => vm.TabKoordinator.AusgewaehlteInstanz = null);

        seite.WaitForAssertion(() => seite.Find("[data-testid='Runden.Formular'] .hinweis").TextContent
            .Should().Be("Bitte zuerst ein Turnier im Turnierkopf speichern."));
    }

    // ── Aufbau ────────────────────────────────────────────────────────────────

    private static TurnierInstanz Turnier(string name, TurnierStatus status = TurnierStatus.Geplant) =>
        new() { Name = name, Status = status, SaisonOderJahr = "2026" };

    private static async Task<(IRenderedComponent<TurniereSeite> Seite, TurnierlisteViewModel Vm)> RendernAsync(
        BunitContext kontext, params TurnierInstanz[] turniere)
    {
        var db = kontext.Services.GetRequiredService<TurnierverwaltungDbContext>();
        db.AddRange(turniere);
        await db.SaveChangesAsync(Xunit.TestContext.Current.CancellationToken);
        var vm = kontext.Services.GetRequiredService<TurnierlisteViewModel>();
        await vm.AktivierenAsync();
        return (kontext.Render<TurniereSeite>(p => p.Add(s => s.ViewModel, vm)), vm);
    }
}
