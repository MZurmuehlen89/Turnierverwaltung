using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Tests.Praesentation;
using Fussballturnierverwaltung.Web.Components.Seiten.Turnierdurchfuehrung;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>Die Web-Seite „Turnierdurchführung“ über einem Turnier mit Gruppenphase, für die Komponententests zur
/// Auslosung (#801). Die Daten entstehen in einem eigenen Scope, damit das ViewModel sie laden muss.</summary>
internal static class AuslosungWebAufbau
{
    public const string PLATZHALTER = ".platzhalter-zeile";
    public const string EINTRAEGE = "[data-testid='Auslosung.Liste'] [role='option']";
    public const string KOPFZEILE = "[data-testid='Auslosung.Kopfzeile']";

    /// <param name="art">Legt eine Auslosung mit zwei Töpfen an; <c>null</c> = keine.</param>
    /// <param name="anpassen">Ändert die angelegte Auslosung (Id) vor dem Öffnen, z. B. Status oder Ergebnisse.</param>
    public static async Task<(IRenderedComponent<TurnierdurchfuehrungSeite> Seite, TurnierdurchfuehrungViewModel Vm)> SeiteAsync(
        BunitContext kontext, Auslosungsart? art, bool quote = false,
        Action<TurnierverwaltungDbContext, int>? anpassen = null)
    {
        using (var scope = kontext.Services.CreateScope())
        {
            var daten = scope.ServiceProvider.GetRequiredService<TurnierverwaltungDbContext>();
            AuslosungTestaufbau.Befuellen(daten, quote);
            await daten.SaveChangesAsync(Xunit.TestContext.Current.CancellationToken);
            if (art is { } auslosungsart)
            {
                var (_, auslosung) = await AuslosungTestaufbau.AuslosungAnlegenAsync(
                    daten, scope.ServiceProvider.GetRequiredService<AuslosungService>(), auslosungsart);
                if (anpassen is not null)
                {
                    anpassen(daten, auslosung.Id);
                    await daten.SaveChangesAsync(Xunit.TestContext.Current.CancellationToken);
                }
            }
        }

        var vm = kontext.Services.GetRequiredService<TurnierdurchfuehrungViewModel>();
        await vm.AktivierenAsync();
        if (vm.TabKoordinator.AusgewaehlteInstanz is null)
            vm.TabKoordinator.AusgewaehlteInstanz = vm.TabKoordinator.InstanzenGefiltert.First();
        var seite = kontext.Render<TurnierdurchfuehrungSeite>(p => p.Add(s => s.ViewModel, vm));
        seite.WaitForAssertion(() => vm.AuslosungTab.KeinTurnierGewaehlt.Should().BeFalse(), TimeSpan.FromSeconds(10));
        seite.WaitForAssertion(() => seite.FindAll(PLATZHALTER).Should().BeEmpty(), TimeSpan.FromSeconds(10));
        return (seite, vm);
    }

    /// <summary>Macht die Gruppenphase zur K.-o.-Runde für 7 Teams mit Freilos (#802): eines bekommt das Freilos.</summary>
    public static void KoRundeMitFreilos(TurnierverwaltungDbContext daten, int auslosungId)
    {
        var runde = daten.TurnierRunden.Single(r => r.Name == "Gruppenphase");
        runde.Rundenart = Rundenart.KoRunde;
        runde.EingangsMannschaftsanzahl = 7;
        runde.GruppenAnzahl = null;
        runde.AusgangsMannschaftsanzahl = 4;
        daten.Add(new AuslosungsRegel { AuslosungId = auslosungId, Regelart = AuslosungsRegelArt.FreilosMoeglich, IstAktiv = true });
    }

    /// <summary>Macht die Gruppenphase zum Schweizer System für 7 Teams: Am ersten Spieltag setzt eines aus (Freilos).
    /// Die automatische K.-o.-Auslosung kennt kein Freilos (<c>KoRundeGenerator</c> verlangt eine gerade Zahl).</summary>
    public static void SchweizerSystemMitFreilos(TurnierverwaltungDbContext daten, int auslosungId)
    {
        var runde = daten.TurnierRunden.Single(r => r.Name == "Gruppenphase");
        runde.Rundenart = Rundenart.SchweizerSystem;
        runde.GruppenAnzahl = null;
        runde.EingangsMannschaftsanzahl = 7;
        runde.AusgangsMannschaftsanzahl = 4;
    }

    /// <summary>Vier Gruppen zu zwei: Die zwei Töpfe zu vier gehen „Nach Töpfen“ auf (ein Team je Gruppe und Topf).</summary>
    public static void VierGruppen(TurnierverwaltungDbContext daten, int auslosungId) =>
        daten.TurnierRunden.Single(r => r.Name == "Gruppenphase").GruppenAnzahl = 4;

    /// <summary>Macht die Gruppenphase zur Liga mit einer Teilnehmerliste.</summary>
    public static void Liga(TurnierverwaltungDbContext daten, int auslosungId)
    {
        var runde = daten.TurnierRunden.Single(r => r.Name == "Gruppenphase");
        runde.Rundenart = Rundenart.Liga;
        runde.GruppenAnzahl = null;
        runde.AusgangsMannschaftsanzahl = 1;
    }

    /// <summary>Legt das erste Team des letzten Topfs zurück zu den verfügbaren: 7 statt 8 Teams.</summary>
    public static async Task EinTeamHerausnehmenAsync(AuslosungViewModel auslosung)
    {
        var letzter = auslosung.Arbeitsbereich.Lostoepfe.OrderBy(t => t.Reihenfolge).Last();
        await auslosung.Arbeitsbereich.VerschiebenAsync([letzter.Teilnehmer[0]], letzter.Id, nachTopfId: null);
    }

    public static async Task OeffnenAsync(IRenderedComponent<TurnierdurchfuehrungSeite> seite)
    {
        await seite.InvokeAsync(() => seite.Find(EINTRAEGE).Click());
        seite.WaitForAssertion(() => seite.FindAll(KOPFZEILE).Should().ContainSingle(), TimeSpan.FromSeconds(10));
    }
}
