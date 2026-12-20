using AngleSharp.Dom;
using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Web.Components.Seiten.Turniere;
using Microsoft.Extensions.DependencyInjection;
using static Fussballturnierverwaltung.Tests.Web.RundenReiterTests;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>Bereich "Übergänge" des Reiters "Runden" (#816, K6/K7).</summary>
public class RundenUebergaengeTests
{
    private const string EINTRAEGE = "[data-testid='Runden.Liste'] [role='option']";
    private const string REGEL = "[data-testid='Runden.RegelAuswaehlen']";
    private const string QUELLE = "Runden.RegelQuelle";
    private const string ZIEL = "Runden.RegelZiel";
    private const string VON = "[data-testid='Runden.RegelPlatzVon']";
    private const string SIEGER = "[data-testid='Runden.RegelSieger']";
    private const string VERLIERER = "[data-testid='Runden.RegelVerlierer']";

    // ── Regeln anlegen, bearbeiten, löschen (K6) ──────────────────────────────

    [Fact]
    public async Task AusgehendeRegel_AnlegenZielWaehlenUndLoeschen()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (reiter, vm) = await RendernAsync(kontext, Turnier(TurnierStatus.Geplant,
            Runde("Liga", 1, Rundenart.Liga, 8, 2), Runde("Finale", 2, Rundenart.Finale, 2, 1)));
        await OeffnenAsync(reiter, 0);

        await KlickenAsync(reiter, "[data-testid='Runden.NeueAusgehendeRegel']");
        reiter.WaitForAssertion(() => Angezeigt(reiter, QUELLE).Should().Be("Liga"));
        Angezeigt(reiter, ZIEL).Should().BeEmpty("eine neue Regel hat noch kein Ziel");
        await WaehlenAsync(reiter, ZIEL, "Finale");

        reiter.WaitForAssertion(() => reiter.Find(REGEL).TextContent.Should().Contain("Liga → Finale").And.Contain("1 Einträge"));
        vm.UebergangsregelnZuEingaben().Should().ContainSingle();

        await KlickenAsync(reiter, "[data-testid='Runden.RegelLoeschen']");

        reiter.WaitForAssertion(() => reiter.FindAll(REGEL).Should().BeEmpty());
        reiter.FindAll($"[data-testid='{ZIEL}']").Should().BeEmpty("ohne Regel gibt es kein Formular");
    }

    [Fact]
    public async Task LeererEintragBeiQuelleUndZiel_SchreibtNichts()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (reiter, vm) = await RendernAsync(kontext, Turnier(TurnierStatus.Geplant, Runde("Liga", 1, Rundenart.Liga, 8, 2)));
        await OeffnenAsync(reiter, 0);
        await KlickenAsync(reiter, "[data-testid='Runden.NeueEingehendeRegel']");
        reiter.WaitForAssertion(() => Angezeigt(reiter, ZIEL).Should().Be("Liga"));

        await AendernAsync(reiter, $"[data-testid='{QUELLE}']", "-1");

        vm.UebergangsregelEditor.RegelQuelle.Should().BeNull();
        vm.UebergangsregelEditor.ZeigeRegelformular.Should().BeTrue();
    }

    [Theory]
    [InlineData(Rundenart.Gruppenphase, 2, 0)]
    [InlineData(Rundenart.KoRunde, 0, 4)]
    [InlineData(Rundenart.Liga, 1, 0)]
    public async Task Regelzeilen_FolgenDerQuellrunde(Rundenart art, int platzZeilen, int spielZeilen)
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var quelle = Runde("Quelle", 1, art, 8, 4);
        quelle.GruppenAnzahl = art == Rundenart.Gruppenphase ? 2 : null;
        var (reiter, _) = await RendernAsync(kontext, Turnier(TurnierStatus.Geplant, quelle, Runde("Danach", 2, Rundenart.Liga, 4, 1)));
        await OeffnenAsync(reiter, 0);

        await KlickenAsync(reiter, "[data-testid='Runden.NeueAusgehendeRegel']");

        reiter.WaitForAssertion(() => reiter.FindAll($"[data-testid='{QUELLE}']").Should().ContainSingle());
        reiter.FindAll(VON).Should().HaveCount(platzZeilen);
        reiter.FindAll(SIEGER).Should().HaveCount(spielZeilen);
        reiter.FindAll("[data-testid='Runden.NeueGruppenuebergreifendeRegel']")
            .Should().HaveCount(art == Rundenart.Gruppenphase ? 1 : 0);
    }

    [Fact]
    public async Task SiegerOderVerlierer_BleibtGenauEinerGesetzt()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (reiter, vm) = await RendernAsync(kontext, Turnier(TurnierStatus.Geplant,
            Runde("Halbfinale", 1, Rundenart.KoRunde, 2, 1), Runde("Finale", 2, Rundenart.Finale, 2, 1)));
        await OeffnenAsync(reiter, 0);
        await KlickenAsync(reiter, "[data-testid='Runden.NeueAusgehendeRegel']");
        reiter.WaitForAssertion(() => reiter.Find(SIEGER).HasAttribute("checked").Should().BeTrue());
        var zeile = vm.UebergangsregelEditor.RegelZeilen.Single();

        await AendernAsync(reiter, SIEGER, false);
        zeile.IstSieger.Should().BeTrue("abwählen ohne Gegenauswahl geht nicht");
        reiter.WaitForAssertion(() => reiter.Find(SIEGER).HasAttribute("checked").Should().BeTrue());

        await AendernAsync(reiter, VERLIERER, true);

        reiter.WaitForAssertion(() => reiter.Find(SIEGER).HasAttribute("checked").Should().BeFalse());
        reiter.Find(VERLIERER).HasAttribute("checked").Should().BeTrue();
        zeile.IstVerlierer.Should().BeTrue();
    }

    [Fact]
    public async Task PlatzVonBis_BleibtNachDemSpeichernErhalten()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        // Zwei Ligen: eine K.-o.-Runde ließe sich ohne Regelwerk nicht speichern (#624)
        var (reiter, vm) = await RendernAsync(kontext, Turnier(TurnierStatus.Geplant,
            Runde("Liga", 1, Rundenart.Liga, 8, 2), Runde("Endrunde", 2, Rundenart.Liga, 2, 1)));
        await OeffnenAsync(reiter, 0);
        await KlickenAsync(reiter, "[data-testid='Runden.NeueAusgehendeRegel']");
        reiter.WaitForAssertion(() => reiter.Find($"[data-testid='{ZIEL}']"));
        await WaehlenAsync(reiter, ZIEL, "Endrunde");

        await EingebenAsync(reiter, "[data-testid='Runden.RegelPlatzBis']", "2");
        await reiter.InvokeAsync(() => vm.SpeichernCommand.ExecuteAsync(null));
        reiter.WaitForAssertion(() => vm.IsDirty.Should().BeFalse());

        await OeffnenAsync(reiter, 0);
        await KlickenAsync(reiter, REGEL);
        reiter.WaitForAssertion(() => reiter.Find(VON).GetAttribute("value").Should().Be("1"));
        reiter.Find("[data-testid='Runden.RegelPlatzBis']").GetAttribute("value").Should().Be("2");
    }

    [Fact]
    public async Task GruppenuebergreifendeRegel_AnlegenAendernEntfernen()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var gruppenphase = Runde("Gruppenphase", 1, Rundenart.Gruppenphase, 12, 8);
        gruppenphase.GruppenAnzahl = 3;
        var (reiter, vm) = await RendernAsync(kontext, Turnier(TurnierStatus.Geplant, gruppenphase, Runde("Viertelfinale", 2, Rundenart.KoRunde, 8, 4)));
        await OeffnenAsync(reiter, 0);
        await KlickenAsync(reiter, "[data-testid='Runden.NeueAusgehendeRegel']");
        await KlickenAsync(reiter, "[data-testid='Runden.NeueGruppenuebergreifendeRegel']");

        await EingebenAsync(reiter, "[data-testid='Runden.RegelAnzahlBeste']", "2");
        await EingebenAsync(reiter, "[data-testid='Runden.RegelPlatzierung']", "3");

        var zeile = vm.UebergangsregelEditor.GruppenuebergreifendeZeilen.Single();
        (zeile.AnzahlBeste, zeile.PlatzierungVon, zeile.PlatzierungBis).Should().Be((2, 3, 3));

        await KlickenAsync(reiter, "[data-testid='Runden.RegelZeileEntfernen']");

        reiter.WaitForAssertion(() => reiter.FindAll("[data-testid='Runden.RegelAnzahlBeste']").Should().BeEmpty());
        vm.UebergangsregelEditor.GruppenuebergreifendeZeilen.Should().BeEmpty();
    }

    // ── Vorschlag (K7) ────────────────────────────────────────────────────────

    [Fact]
    public async Task Vorschlag_KlapptDenBereichAuf_UndUebernehmenLegtDieRegelAn()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (reiter, vm) = await RendernAsync(kontext, TurnierMitVorschlag(TurnierStatus.Geplant));

        await OeffnenAsync(reiter, 1);

        reiter.WaitForAssertion(() => reiter.Find("[data-testid='Runden.VorschlagText']").TextContent.Should().Contain("Gruppenphase"));
        reiter.Find("[data-testid='Runden.VorschlagHerkunft']").TextContent.Should().StartWith("nach ");
        reiter.Find("[data-testid='Runden.UebergaengeBereichKopf']").GetAttribute("aria-expanded").Should().Be("true");
        vm.UebergangsregelEditor.ZeigeRegelformular.Should().BeFalse("nichts ist vorgewählt");

        await KlickenAsync(reiter, "[data-testid='Runden.VorschlagUebernehmen']");

        reiter.WaitForAssertion(() => reiter.FindAll("[data-testid='Runden.VorschlagText']").Should().BeEmpty());
        reiter.Find(REGEL).TextContent.Should().Contain("Gruppenphase → Halbfinale");
        vm.Vorschlag.UebernehmenAllerCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task Vorschlag_SelbstAnlegen_OeffnetEineRegelOhneQuelle()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (reiter, _) = await RendernAsync(kontext, TurnierMitVorschlag(TurnierStatus.Geplant));
        await OeffnenAsync(reiter, 1);

        await KlickenAsync(reiter, "[data-testid='Runden.VorschlagSelbstAnlegen']");

        reiter.WaitForAssertion(() => Angezeigt(reiter, ZIEL).Should().Be("Halbfinale"));
        Angezeigt(reiter, QUELLE).Should().BeEmpty();
        reiter.FindAll("[data-testid='Runden.VorschlagText']").Should().ContainSingle("der Vorschlag bleibt stehen");
    }

    // ── Sperre (K3) ───────────────────────────────────────────────────────────

    [Fact]
    public async Task GesperrtesTurnier_RegelLaesstSichAnsehenAberNichtAendern()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var liga = Runde("Liga", 1, Rundenart.Liga, 8, 2);
        var finale = Runde("Finale", 2, Rundenart.Finale, 2, 1);
        var turnier = await SpeichernAsync(kontext, Turnier(TurnierStatus.Laufend, liga, finale));
        var db = kontext.Services.GetRequiredService<TurnierverwaltungDbContext>();
        db.Add(new Uebergangsregel { QuellRunde = liga, ZielRunde = finale, PlatzierungVon = 1, PlatzierungBis = 2 });
        await db.SaveChangesAsync(Xunit.TestContext.Current.CancellationToken);
        var vm = kontext.Services.GetRequiredService<RundenViewModel>();
        await vm.InstanzSetzenAsync(turnier);
        var reiter = kontext.Render<RundenReiter>(p => p.Add(r => r.ViewModel, vm));
        await OeffnenAsync(reiter, 0);

        await KlickenAsync(reiter, REGEL);

        reiter.WaitForAssertion(() => reiter.Find(VON).Closest("fieldset[disabled]").Should().NotBeNull());
        reiter.Find("[data-testid='Runden.RegelLoeschen']").HasAttribute("disabled").Should().BeTrue();
        reiter.Find("[data-testid='Runden.NeueAusgehendeRegel']").HasAttribute("disabled").Should().BeTrue();
        reiter.Find("[data-testid='Runden.RegelSchliessen']").Closest("fieldset[disabled]").Should().BeNull();
    }

    // ── Aufbau ────────────────────────────────────────────────────────────────

    private static TurnierInstanz TurnierMitVorschlag(TurnierStatus status)
    {
        var gruppenphase = Runde("Gruppenphase", 1, Rundenart.Gruppenphase, 8, 4);
        gruppenphase.GruppenAnzahl = 2;
        return Turnier(status, gruppenphase, Runde("Halbfinale", 2, Rundenart.KoRunde, 4, 2));
    }

    private static Task KlickenAsync(IRenderedComponent<RundenReiter> reiter, string selektor) =>
        AusloesenAsync(reiter, selektor, e => e.Click());

    private static Task EingebenAsync(IRenderedComponent<RundenReiter> reiter, string selektor, string wert) =>
        AusloesenAsync(reiter, selektor, e => e.Input(wert));

    private static Task AendernAsync(IRenderedComponent<RundenReiter> reiter, string selektor, object wert) =>
        AusloesenAsync(reiter, selektor, e => e.Change(wert));

    private static Task AusloesenAsync(IRenderedComponent<RundenReiter> reiter, string selektor, Action<IElement> ereignis)
    {
        reiter.WaitForAssertion(() => reiter.Find(selektor));
        return reiter.InvokeAsync(() => ereignis(reiter.Find(selektor)));
    }

    private static Task OeffnenAsync(IRenderedComponent<RundenReiter> reiter, int runde)
    {
        reiter.WaitForAssertion(() => reiter.FindAll(EINTRAEGE).Count.Should().BeGreaterThan(runde));
        return reiter.InvokeAsync(() => reiter.FindAll(EINTRAEGE)[runde].Click());
    }
}
