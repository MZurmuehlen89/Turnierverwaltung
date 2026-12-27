using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Anzeige;
using Fussballturnierverwaltung.Web.Components.Seiten;

namespace Fussballturnierverwaltung.Tests.Zugaenge;

/// <summary>#659 K11: Die Übersicht „Was darf welche Rolle?“ zeigt jede Berechtigung genau einmal, mit denselben Werten
/// wie die Prüfung in den Diensten.</summary>
public sealed class RechteUebersichtTests
{
    private const int TURNIER = 1;

    [Fact]
    public void Rechtetabelle_HatJedeBerechtigungGenauEinmalMitAnzeigetext()
    {
        Rechtetabelle.Alle.Select(r => r.Berechtigung).Should().BeEquivalentTo(Enum.GetValues<Berechtigung>());
        Rechtetabelle.Alle.Should().OnlyContain(r => r.Modul.Trim().Length > 0 && r.Aktion.Trim().Length > 0);
    }

    [Fact]
    public void Uebersicht_ZeigtJeBerechtigungEineZeileMitDenWertenDerPruefung()
    {
        Benutzer[] spalten =
        [
            ZugangsUmgebung.Mitglied(Benutzergruppe.Zuschauer, TURNIER),
            ZugangsUmgebung.Mitglied(Benutzergruppe.Turnierhelfer, TURNIER),
            ZugangsUmgebung.Mitglied(Benutzergruppe.Turnierleitung, TURNIER),
            Benutzer.Administrator,
        ];

        var zeilen = RechteUebersichtDaten.Module.SelectMany(m => m.Zeilen.Select(z => (m.Name, z.Aktion, z.Darf))).ToList();

        RechteUebersichtDaten.Rollen.Should().HaveCount(spalten.Length);
        zeilen.Select(z => (z.Name, z.Aktion)).Should().Equal(Rechtetabelle.Alle.Select(r => (r.Modul, r.Aktion)));
        foreach (var (recht, zeile) in Rechtetabelle.Alle.Zip(zeilen))
            zeile.Darf.Should().Equal(spalten.Select(b => b.Darf(recht.Berechtigung, TURNIER)), recht.Berechtigung.ToString());
    }

    [Fact]
    public async Task Web_ZeichnetJedeZeileEinmalUndMarkiertDieGewaehlteRolle()
    {
        await using var kontext = new BunitContext();

        var uebersicht = kontext.Render<RechteUebersicht>(p => p.Add(c => c.Hervorgehoben, Benutzergruppe.Turnierhelfer));

        uebersicht.FindAll("[data-testid='Zuordnung.RechteZeile'] th").Select(z => z.TextContent)
            .Should().Equal(Rechtetabelle.Alle.Select(r => r.Aktion));
        uebersicht.FindAll("thead th.gewaehlt").Should().ContainSingle().Which.TextContent.Should().Be("Turnierhelfer");
        uebersicht.FindAll("td.gewaehlt").Should().HaveCount(Rechtetabelle.Alle.Count);
    }
}
