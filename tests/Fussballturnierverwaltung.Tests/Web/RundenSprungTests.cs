using AngleSharp.Dom;
using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Abstraktionen;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Web.Components.Seiten.Turniere;
using static Fussballturnierverwaltung.Tests.Web.RundenReiterTests;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>Sprung aus der Meldungsleiste des Reiters "Runden" (#816, K8): Die Meldung wählt die Runde, öffnet Regel und
/// Klappbereich und setzt den Fokus, auch wenn vorher eine andere Runde gewählt war.</summary>
public class RundenSprungTests
{
    private const string EINTRAEGE = "[data-testid='Runden.Liste'] [role='option']";
    private const string KOPF = "[data-testid='Runden.Meldungen']";
    private const string EINTRAG = "[data-testid='Runden.Fehler']";
    private const string SPRUNG = "turnierverwaltung.fokussierenWennSichtbar";

    [Fact]
    public async Task FehlerEinerAnderenRunde_WaehltSieUndFokussiertDasFeld()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var aufruf = kontext.JSInterop.SetupVoid(SPRUNG, _ => true).SetVoidResult();
        var (reiter, vm) = await RendernAsync(kontext, Turnier(TurnierStatus.Geplant,
            Runde("Liga", 1, Rundenart.Liga, 8, 2), Runde("", 2, Rundenart.Liga, 2, 1)));
        await KlickenAsync(reiter, EINTRAEGE, 0);

        await SpringenAsync(reiter, "Zum Feld");

        await reiter.AbwartenAsync(() => aufruf.Invocations[SPRUNG].Should().ContainSingle().Which.Arguments[0].Should().Be("Runden-Name"));
        vm.AusgewaehlteRunde.Should().BeSameAs(vm.Runden[1]);
    }

    [Fact]
    public async Task Kettenfehler_FuehrtZurRunde()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (reiter, vm) = await RendernAsync(kontext, Turnier(TurnierStatus.Geplant,
            Runde("Liga", 1, Rundenart.Liga, 8, 4), Runde("Endrunde", 2, Rundenart.Liga, 2, 1)));

        await SpringenAsync(reiter, "Zur Runde");

        reiter.WaitForAssertion(() => vm.AusgewaehlteRunde.Should().NotBeNull());
    }

    [Fact]
    public async Task FehlerEinerRegel_OeffnetRegelUndBereich()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var aufruf = kontext.JSInterop.SetupVoid(SPRUNG, _ => true).SetVoidResult();
        var (reiter, vm) = await RendernAsync(kontext, Turnier(TurnierStatus.Geplant,
            Runde("Liga", 1, Rundenart.Liga, 8, 2), Runde("Endrunde", 2, Rundenart.Liga, 2, 1)));
        await KlickenAsync(reiter, EINTRAEGE, 0);
        await KlickenAsync(reiter, "[data-testid='Runden.NeueAusgehendeRegel']");
        reiter.WaitForAssertion(() => reiter.Find("[data-testid='Runden.RegelZiel']"));
        await WaehlenAsync(reiter, "Runden.RegelZiel", "Endrunde");
        await EingebenAsync(reiter, "[data-testid='Runden.RegelPlatzBis']", "99");
        await KlickenAsync(reiter, EINTRAEGE, 1);
        await KlickenAsync(reiter, "[data-testid='Runden.UebergaengeBereichKopf']");

        await SpringenAsync(reiter, "Zum Feld");

        await reiter.AbwartenAsync(() => aufruf.Invocations[SPRUNG].Should().ContainSingle()
            .Which.Arguments[0].Should().Be("Runden-RegelPlatzBis-0"));
        vm.AusgewaehlteRunde.Should().BeSameAs(vm.Runden[0]);
        reiter.Find("[data-testid='Runden.UebergaengeBereichKopf']").GetAttribute("aria-expanded").Should().Be("true");
    }

    [Fact]
    public async Task FehlerEinesTabellenbereichs_OeffnetDenBereichUndFokussiertDieZeile()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var aufruf = kontext.JSInterop.SetupVoid(SPRUNG, _ => true).SetVoidResult();
        var (reiter, vm) = await RendernAsync(kontext, Turnier(TurnierStatus.Geplant, Runde("Liga", 1, Rundenart.Liga, 8, 1)));
        await KlickenAsync(reiter, EINTRAEGE, 0);
        await KlickenAsync(reiter, "[data-testid='Runden.BereichNeu']");
        // Ohne Bezeichnung wäre schon das der erste Fehler in der Leiste
        await EingebenAsync(reiter, "[data-testid='Runden.BereichBezeichnung']", "Europapokal");
        await EingebenAsync(reiter, "[data-testid='Runden.BereichBis']", "99");
        await KlickenAsync(reiter, "[data-testid='Runden.BereicheBereichKopf']");

        await SpringenAsync(reiter, "Zum Feld");

        await reiter.AbwartenAsync(() => aufruf.Invocations[SPRUNG].Should().ContainSingle()
            .Which.Arguments[0].Should().Be("Runden-BereichBis-0"));
        reiter.Find("[data-testid='Runden.BereicheBereichKopf']").GetAttribute("aria-expanded").Should().Be("true");
        vm.RundenFehler.Should().NotBeEmpty();
    }

    [Fact]
    public async Task FehlerEinerGruppenuebergreifendenPlatzierung_FokussiertDasPlatzfeld()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var aufruf = kontext.JSInterop.SetupVoid(SPRUNG, _ => true).SetVoidResult();
        var gruppenphase = Runde("Gruppenphase", 1, Rundenart.Gruppenphase, 12, 8);
        gruppenphase.GruppenAnzahl = 3;
        var (reiter, _) = await RendernAsync(kontext, Turnier(TurnierStatus.Geplant, gruppenphase, Runde("Endrunde", 2, Rundenart.Liga, 8, 1)));
        await KlickenAsync(reiter, EINTRAEGE, 0);
        await KlickenAsync(reiter, "[data-testid='Runden.NeueAusgehendeRegel']");
        reiter.WaitForAssertion(() => reiter.Find("[data-testid='Runden.RegelZiel']"));
        await WaehlenAsync(reiter, "Runden.RegelZiel", "Endrunde");
        await KlickenAsync(reiter, "[data-testid='Runden.NeueGruppenuebergreifendeRegel']");
        await EingebenAsync(reiter, "[data-testid='Runden.RegelPlatzierung']", "99");
        await KlickenAsync(reiter, EINTRAEGE, 1);

        await SpringenAsync(reiter, "Zum Feld");

        // Drei Gruppenzeilen (0–2), die gruppenübergreifende ist die vierte
        await reiter.AbwartenAsync(() => aufruf.Invocations[SPRUNG].Should().ContainSingle()
            .Which.Arguments[0].Should().Be("Runden-RegelPlatzierung-3"));
    }

    [Fact]
    public async Task FehlerDerPunkteuebernahme_MarkiertDieAuswahl()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (reiter, vm) = await RendernAsync(kontext, Turnier(TurnierStatus.Geplant,
            Runde("Liga", 1, Rundenart.Liga, 8, 4), Runde("Endrunde", 2, Rundenart.Liga, 4, 1)));
        await KlickenAsync(reiter, EINTRAEGE, 0);
        await KlickenAsync(reiter, "[data-testid='Runden.NeueAusgehendeRegel']");
        reiter.WaitForAssertion(() => reiter.Find("[data-testid='Runden.RegelZiel']"));
        await WaehlenAsync(reiter, "Runden.RegelZiel", "Endrunde");
        await KlickenAsync(reiter, EINTRAEGE, 1);
        reiter.WaitForAssertion(() => reiter.Find("[data-testid='Runden.Punkteuebernahme']"));
        await WaehlenAsync(reiter, "Runden.Punkteuebernahme", "alle Punkte");
        // Die Meldung entsteht über die Oberfläche nicht (das ViewModel setzt den Modus sonst zurück): hier direkt gesetzt
        await reiter.InvokeAsync(() => vm.AusgewaehlteRunde!.Meldungen = [new Feldfehler("Testmeldung", "Punktevortrag", Zeile: 1)]);

        reiter.WaitForAssertion(() => reiter.Find("[data-testid='Runden.Punkteuebernahme']").GetAttribute("aria-invalid").Should().Be("true"));
    }

    [Fact]
    public async Task FehlerDesUeberraschungsfaktors_FokussiertDenRegler()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var aufruf = kontext.JSInterop.SetupVoid(SPRUNG, _ => true).SetVoidResult();
        var (reiter, vm) = await RendernAsync(kontext, Turnier(TurnierStatus.Geplant, Runde("Liga", 1, Rundenart.Liga, 8, 1)));
        await KlickenAsync(reiter, EINTRAEGE, 0);
        // Der Regler selbst lässt nur 0–100 zu; der Wert steht für Altdaten
        await reiter.InvokeAsync(() => vm.Formular.Ueberraschungsfaktor = 150);

        await SpringenAsync(reiter, "berraschungsfaktor");

        await reiter.AbwartenAsync(() => aufruf.Invocations[SPRUNG].Should().ContainSingle()
            .Which.Arguments[0].Should().Be("Runden-Ueberraschungsfaktor"));
    }

    // ── Aufbau ────────────────────────────────────────────────────────────────

    private static async Task SpringenAsync(IRenderedComponent<RundenReiter> reiter, string ziel)
    {
        await KlickenAsync(reiter, KOPF);
        reiter.WaitForAssertion(() => reiter.FindAll(EINTRAG).Should().Contain(e => e.TextContent.Contains(ziel)));
        await reiter.InvokeAsync(() => reiter.FindAll(EINTRAG).First(e => e.TextContent.Contains(ziel)).Click());
    }

    private static Task KlickenAsync(IRenderedComponent<RundenReiter> reiter, string selektor, int nummer = 0)
    {
        reiter.WaitForAssertion(() => reiter.FindAll(selektor).Count.Should().BeGreaterThan(nummer));
        return reiter.InvokeAsync(() => reiter.FindAll(selektor)[nummer].Click());
    }

    private static Task EingebenAsync(IRenderedComponent<RundenReiter> reiter, string selektor, string wert)
    {
        reiter.WaitForAssertion(() => reiter.Find(selektor));
        return reiter.InvokeAsync(() => reiter.Find(selektor).Input(wert));
    }
}
