using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Web.Components.Formular;
using Fussballturnierverwaltung.Web.Components.Seiten.Turniere;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#816 K2/K3: Rundenliste, Zustände und Sperre im Web-Reiter „Runden“. Die Logik prüfen die ViewModel-Tests.</summary>
public class RundenReiterTests
{
    private const string NAMEN = "[data-testid='Runden.ListeName']";
    private const string EINTRAEGE = "[data-testid='Runden.Liste'] [role='option']";

    [Fact]
    public async Task Liste_ZeigtJeRundeNameArtUndAnzahlen()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (reiter, _) = await RendernAsync(kontext, Turnier(TurnierStatus.Geplant,
            Runde("Gruppenphase", 1, Rundenart.Gruppenphase, 16, 8), Runde("Viertelfinale", 2, Rundenart.KoRunde, 8, 4)));

        reiter.FindAll(NAMEN).Select(e => e.TextContent).Should().Equal("Gruppenphase", "Viertelfinale");
        reiter.FindAll(EINTRAEGE)[1].TextContent.Should().Contain("K.o.-Runde · 8→4");
        reiter.Find("[data-testid='Runden.Formular.Hinweis']").TextContent.Should()
            .Be("Runde auswählen oder „Neu“ in der Befehlsleiste klicken.");
    }

    [Fact]
    public async Task RundeMitFehler_ZeigtDieAnzahlInListeUndLeiste()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (reiter, _) = await RendernAsync(kontext, Turnier(TurnierStatus.Geplant,
            Runde("Viertelfinale", 1, Rundenart.KoRunde, 7, 3)));

        var anzahl = int.Parse(reiter.Find("[data-testid='Runden.ListeFehler']").TextContent,
            System.Globalization.CultureInfo.InvariantCulture);
        anzahl.Should().BePositive();
        reiter.Find("[data-testid='Runden.Meldungen']").TextContent.Should().Contain("Fehler");
    }

    [Fact]
    public async Task GesperrtesTurnier_ZeigtDenHinweis_AuswaehlenGeht()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (reiter, vm) = await RendernAsync(kontext, Turnier(TurnierStatus.Laufend, Runde("Finale", 1, Rundenart.Finale, 2, 1)));

        reiter.Find("[data-testid='Runden.Sperrhinweis']").TextContent.Should()
            .Be("Nur für Turniere mit Status „Geplant“ oder „Vorlage“ bearbeitbar.");
        await reiter.AusloesenAsync(EINTRAEGE, e => e.Click());

        vm.AusgewaehlteRunde!.Name.Should().Be("Finale");
        reiter.WaitForAssertion(() => reiter.FindAll("[data-testid='Runden.Formular.Hinweis']").Should().BeEmpty());
    }

    [Fact]
    public async Task OhneRunden_SagtDieListeWasZuTunIst()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (reiter, _) = await RendernAsync(kontext, Turnier(TurnierStatus.Geplant));

        reiter.Find(".auswahlliste-leer").TextContent.Should().Be("Noch keine Runden. „Neu“ legt die erste an.");
        reiter.FindAll("[data-testid='Runden.Sperrhinweis']").Should().BeEmpty();
    }

    [Fact]
    public async Task Ladeanzeige_NurBeimWechselAufEinAnderesTurnier()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var turnier = Turnier(TurnierStatus.Geplant, Runde("Liga", 1, Rundenart.Liga, 8, 1));
        var (_, vm) = await RendernAsync(kontext, turnier);
        var zweites = await SpeichernAsync(kontext, Turnier(TurnierStatus.Geplant));
        var zustaende = new List<bool>();
        vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(vm.IstLadend)) zustaende.Add(vm.IstLadend);
        };

        await vm.InstanzSetzenAsync(turnier);
        zustaende.Should().BeEmpty();
        await vm.InstanzSetzenAsync(zweites);

        zustaende.Should().Equal(true, false);
    }

    [Fact]
    public async Task Auswahlliste_MitNeuenEintraegen_SchreibtNichtZurueck()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var gemeldet = new List<string>();
        var liste = kontext.Render<AuswahlListe<string>>(p => p
            .Add(l => l.Kennung, "Runden.Liste").Add(l => l.Bezeichnung, "Runden").Add(l => l.Eintraege, ["a", "b"])
            .Add(l => l.Ausgewaehlt, "b").Add(l => l.AusgewaehltChanged, gemeldet.Add)
            .Add(l => l.EintragVorlage, e => b => b.AddContent(0, e)));

        liste.Render(p => p.Add(l => l.Eintraege, ["c", "d"]));
        liste.Render(p => p.Add(l => l.Eintraege, []));

        gemeldet.Should().BeEmpty();
    }

    // ── Formular (K4, K5) ─────────────────────────────────────────────────────

    private const string GRUPPEN = "Runden.Gruppen";
    private const string SPIELTAGE = "Runden.AnzahlSpieltage";
    private const string AUSWAERTSTOR = "Runden.AuswaertstorRegel";
    private const string BEREICHE = "Runden.BereicheBereich";
    private const string JE_TOPF = "Runden.EinGegnerJeTopf";
    private const string GASTGEBER = "Runden.GastgeberGruppen";

    [Theory]
    [InlineData(Rundenart.Liga, new[] { BEREICHE })]
    [InlineData(Rundenart.Gruppenphase, new[] { GRUPPEN, BEREICHE, GASTGEBER })]
    [InlineData(Rundenart.TopfLiga, new[] { BEREICHE, JE_TOPF })]
    [InlineData(Rundenart.SchweizerSystem, new[] { SPIELTAGE, BEREICHE })]
    [InlineData(Rundenart.KoRunde, new[] { AUSWAERTSTOR })]
    [InlineData(Rundenart.Finale, new[] { AUSWAERTSTOR })]
    public async Task Formular_ZeigtDieFelderDerRundenart(Rundenart art, string[] erwartet)
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (reiter, _) = await RendernAsync(kontext, Turnier(TurnierStatus.Geplant, Runde("Runde", 1, art, 16, 8)));

        await reiter.AusloesenAsync(EINTRAEGE, e => e.Click());

        reiter.WaitForAssertion(() => reiter.Find("[data-testid='Runden.Name']").GetAttribute("value").Should().Be("Runde"));
        string[] alle = [GRUPPEN, SPIELTAGE, AUSWAERTSTOR, BEREICHE, JE_TOPF, GASTGEBER];
        alle.Where(k => reiter.FindAll($"[data-testid='{k}']").Count > 0).Should().BeEquivalentTo(erwartet);
    }

    [Fact]
    public async Task Gruppenanzahl_AusDemVorschlag_SetztDenWert()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var popover = kontext.Render<MudPopoverProvider>();
        var (reiter, vm) = await RendernAsync(kontext, Turnier(TurnierStatus.Geplant, Runde("Gruppenphase", 1, Rundenart.Gruppenphase, 16, 8)));
        await reiter.AusloesenAsync(EINTRAEGE, e => e.Click());

        await reiter.AusloesenAsync(".gruppen-feld button", e => e.Click());
        popover.WaitForAssertion(() => popover.FindAll(".mud-menu-item").Should().NotBeEmpty());
        await popover.AusloesenAsync(() => popover.FindAll(".mud-menu-item").First(e => e.TextContent.Trim() == "4 × 4"), e => e.Click());

        reiter.WaitForAssertion(() => reiter.Find("[data-testid='Runden.Gruppen']").GetAttribute("value").Should().Be("4"));
        vm.AusgewaehlteRunde!.GruppenAnzahl.Should().Be(4);
    }

    [Fact]
    public async Task Ansehen_AendertNichts_UndJedesAuswahlfeldZeigtDenWert()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (reiter, vm) = await RendernAsync(kontext, Turnier(TurnierStatus.Geplant,
            Runde("Gruppenphase", 1, Rundenart.Gruppenphase, 16, 8), Runde("Viertelfinale", 2, Rundenart.KoRunde, 8, 4)));

        foreach (var eintrag in new[] { 0, 1, 0 })
            await reiter.InvokeAsync(() => reiter.FindAll(EINTRAEGE)[eintrag].Click());

        reiter.WaitForAssertion(() => reiter.Find("[data-testid='Runden.Name']").GetAttribute("value").Should().Be("Gruppenphase"));
        reiter.FindAll("select").Should().NotBeEmpty().And.OnlyContain(s => s.GetAttribute("value") != "-1");
        vm.IsDirty.Should().BeFalse();
        vm.SpeichernCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task WechselAufKo_SetztEinRegelwerkOhneVerfahrenSichtbarZurueck()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var ohneVerfahren = new Regelwerk { Name = "Nur Punkte" };
        var mitVerfahren = new Regelwerk
        {
            Name = "Pokal", Entscheidungsverfahren = [new() { Reihenfolge = 1, VerfahrenArt = VerfahrenArt.Elfmeterschiessen }],
        };
        var runde = Runde("Runde", 1, Rundenart.Liga, 8, 4);
        runde.Regelwerk = ohneVerfahren;
        var turnier = Turnier(TurnierStatus.Geplant, runde);
        turnier.StandardRegelwerk = mitVerfahren;
        var (reiter, _) = await RendernAsync(kontext, turnier);
        await reiter.AusloesenAsync(EINTRAEGE, e => e.Click());
        reiter.WaitForAssertion(() => Angezeigt(reiter, "Runden.Regelwerk").Should().Be("Nur Punkte"));

        await WaehlenAsync(reiter, "Runden.Rundenart", "K.o.-Runde");

        reiter.WaitForAssertion(() => Angezeigt(reiter, "Runden.Regelwerk").Should().Be("— Turnierstandard —"));
    }

    [Fact]
    public async Task NachDemSpeichern_ZeigtDasFormularDieGespeichertenWerte()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (reiter, vm) = await RendernAsync(kontext, Turnier(TurnierStatus.Geplant, Runde("Liga", 1, Rundenart.Liga, 8, 1)));
        await reiter.AusloesenAsync(EINTRAEGE, e => e.Click());
        reiter.WaitForAssertion(() => reiter.Find("[data-testid='Runden.Name']").GetAttribute("value").Should().Be("Liga"));

        await reiter.AusloesenAsync("[data-testid='Runden.Name']", e => e.Input("Ligaphase"));
        await WaehlenAsync(reiter, "Runden.Rundenart", "Topf-Liga (Swiss-Modell)");
        await reiter.AusloesenAsync($"[data-testid='{JE_TOPF}']", e => e.Change(true));
        await reiter.InvokeAsync(() => vm.SpeichernCommand.ExecuteAsync(null));

        reiter.WaitForAssertion(() => vm.IsDirty.Should().BeFalse());
        reiter.Find("[data-testid='Runden.Name']").GetAttribute("value").Should().Be("Ligaphase");
        Angezeigt(reiter, "Runden.Rundenart").Should().Be("Topf-Liga (Swiss-Modell)");
        reiter.Find($"[data-testid='{JE_TOPF}']").HasAttribute("checked").Should().BeTrue();
    }

    [Theory]
    [InlineData(Rundenart.Gruppenphase)]
    [InlineData(Rundenart.KoRunde)]
    public async Task GesperrtesTurnier_JedesFeldDesFormularsIstGesperrt(Rundenart art)
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        kontext.Render<MudPopoverProvider>();
        var (reiter, _) = await RendernAsync(kontext, Turnier(TurnierStatus.Laufend, Runde("Runde", 1, art, 16, 8)));

        await reiter.AusloesenAsync(EINTRAEGE, e => e.Click());

        reiter.WaitForAssertion(() => reiter.Find("[data-testid='Runden.Name']").GetAttribute("value").Should().Be("Runde"));
        var bedienbar = reiter.FindAll(".runden-formular input, .runden-formular select, .runden-formular button:not(.klappbereich-kopf)");
        bedienbar.Should().NotBeEmpty().And.OnlyContain(e => e.HasAttribute("disabled") || e.Closest("fieldset[disabled]") != null);
    }

    [Fact]
    public async Task Tabellenbereich_LaesstSichAnlegenUndEntfernen()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (reiter, vm) = await RendernAsync(kontext, Turnier(TurnierStatus.Geplant, Runde("Liga", 1, Rundenart.Liga, 8, 1)));
        await reiter.AusloesenAsync(EINTRAEGE, e => e.Click());

        await reiter.AusloesenAsync("[data-testid='Runden.BereichNeu']", e => e.Click());
        await reiter.AusloesenAsync("[data-testid='Runden.BereichBezeichnung']", e => e.Input("Europapokal"));

        reiter.WaitForAssertion(() => reiter.Find("[data-testid='Runden.BereicheBereichZusammenfassung']").TextContent
            .Should().Be("1 Europapokal"));
        vm.AusgewaehlteRunde!.TabellenBereiche.Should().ContainSingle().Which.Bezeichnung.Should().Be("Europapokal");

        await reiter.AusloesenAsync("[aria-label='Bereich entfernen']", e => e.Click());

        reiter.WaitForAssertion(() => vm.AusgewaehlteRunde.TabellenBereiche.Should().BeEmpty());
    }

    internal static string Angezeigt(IRenderedComponent<RundenReiter> reiter, string kennung)
    {
        var feld = reiter.Find($"[data-testid='{kennung}']");
        return feld.QuerySelector($"option[value='{feld.GetAttribute("value")}']")?.TextContent ?? "";
    }

    // Suchen und Auslösen in einem Zug auf dem Renderer: dazwischen zeichnet sonst die VmKomponente neu
    internal static Task WaehlenAsync(IRenderedComponent<RundenReiter> reiter, string kennung, string text) => reiter.InvokeAsync(() =>
    {
        var feld = reiter.Find($"[data-testid='{kennung}']");
        feld.Change(feld.QuerySelectorAll("option").Single(o => o.TextContent == text).GetAttribute("value"));
    });

    // ── Aufbau ────────────────────────────────────────────────────────────────

    internal static TurnierRunde Runde(string name, int reihenfolge, Rundenart art, int eingang, int ausgang) => new()
    {
        Name = name, Reihenfolge = reihenfolge, Rundenart = art,
        EingangsMannschaftsanzahl = eingang, AusgangsMannschaftsanzahl = ausgang,
    };

    internal static TurnierInstanz Turnier(TurnierStatus status, params TurnierRunde[] runden) =>
        new() { Name = "Testpokal", Status = status, SaisonOderJahr = "2026", Runden = [.. runden] };

    internal static async Task<TurnierInstanz> SpeichernAsync(BunitContext kontext, TurnierInstanz turnier)
    {
        var db = kontext.Services.GetRequiredService<TurnierverwaltungDbContext>();
        db.Add(turnier);
        await db.SaveChangesAsync(Xunit.TestContext.Current.CancellationToken);
        return turnier;
    }

    internal static async Task<(IRenderedComponent<RundenReiter> Reiter, RundenViewModel Vm)> RendernAsync(
        BunitContext kontext, TurnierInstanz turnier)
    {
        await SpeichernAsync(kontext, turnier);
        var vm = kontext.Services.GetRequiredService<RundenViewModel>();
        await vm.InstanzSetzenAsync(turnier);
        return (kontext.Render<RundenReiter>(p => p.Add(r => r.ViewModel, vm)), vm);
    }
}
