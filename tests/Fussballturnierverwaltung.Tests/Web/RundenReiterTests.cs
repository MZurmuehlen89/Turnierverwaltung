using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Web.Components.Formular;
using Fussballturnierverwaltung.Web.Components.Seiten.Turniere;
using Microsoft.Extensions.DependencyInjection;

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
        reiter.Find(EINTRAEGE).Click();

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

    // ── Aufbau ────────────────────────────────────────────────────────────────

    private static TurnierRunde Runde(string name, int reihenfolge, Rundenart art, int eingang, int ausgang) => new()
    {
        Name = name, Reihenfolge = reihenfolge, Rundenart = art,
        EingangsMannschaftsanzahl = eingang, AusgangsMannschaftsanzahl = ausgang,
    };

    private static TurnierInstanz Turnier(TurnierStatus status, params TurnierRunde[] runden) =>
        new() { Name = "Testpokal", Status = status, SaisonOderJahr = "2026", Runden = [.. runden] };

    private static async Task<TurnierInstanz> SpeichernAsync(BunitContext kontext, TurnierInstanz turnier)
    {
        var db = kontext.Services.GetRequiredService<TurnierverwaltungDbContext>();
        db.Add(turnier);
        await db.SaveChangesAsync(Xunit.TestContext.Current.CancellationToken);
        return turnier;
    }

    private static async Task<(IRenderedComponent<RundenReiter> Reiter, RundenViewModel Vm)> RendernAsync(
        BunitContext kontext, TurnierInstanz turnier)
    {
        await SpeichernAsync(kontext, turnier);
        var vm = kontext.Services.GetRequiredService<RundenViewModel>();
        await vm.InstanzSetzenAsync(turnier);
        return (kontext.Render<RundenReiter>(p => p.Add(r => r.ViewModel, vm)), vm);
    }
}
