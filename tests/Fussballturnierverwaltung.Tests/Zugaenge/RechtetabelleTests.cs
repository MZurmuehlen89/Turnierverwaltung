using FluentAssertions;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Tests.Zugaenge;

/// <summary>#659 K1, K6, K11: wer was darf, je Gruppe und je Turnier.</summary>
public class RechtetabelleTests
{
    private const int SOMMER = 1;
    private const int WINTER = 2;

    /// <summary>Die Tabelle aus dem Issue noch einmal, unabhängig vom Code.</summary>
    private static readonly Dictionary<Benutzergruppe, Berechtigung[]> _zusaetzlichJeGruppe = new()
    {
        [Benutzergruppe.Zuschauer] = [Berechtigung.TurniereAnsehen, Berechtigung.AuslosungAnsehen, Berechtigung.SpielplanAnsehen],
        [Benutzergruppe.Turnierhelfer] = [Berechtigung.ErgebnisseEintragen],
        [Benutzergruppe.Turnierleitung] =
        [
            Berechtigung.TurniereBearbeiten, Berechtigung.AuslosungDurchfuehren, Berechtigung.SpielplanErzeugen,
            Berechtigung.ErgebnisseLoeschen, Berechtigung.SimulationAusfuehren, Berechtigung.TurniereExportieren,
            Berechtigung.HelferZuordnen
        ],
    };

    [Theory]
    [InlineData(Benutzergruppe.Zuschauer)]
    [InlineData(Benutzergruppe.Turnierhelfer)]
    [InlineData(Benutzergruppe.Turnierleitung)]
    public void JedeGruppe_DarfGenauDasAusDemIssue(Benutzergruppe gruppe)
    {
        var benutzer = ZugangsUmgebung.Mitglied(gruppe, SOMMER);
        var erwartet = _zusaetzlichJeGruppe.Where(g => g.Key <= gruppe).SelectMany(g => g.Value);

        Enum.GetValues<Berechtigung>().Where(b => benutzer.Darf(b, SOMMER)).Should().BeEquivalentTo(erwartet);
        Enum.GetValues<Berechtigung>().Where(b => benutzer.DarfIrgendwo(b)).Should().BeEquivalentTo(erwartet);
        Enum.GetValues<Berechtigung>().Where(b => benutzer.Darf(b, WINTER)).Should().BeEmpty("dort ist er nicht zugeordnet");
    }

    [Fact]
    public void AppAdministrator_DarfUeberallAlles_DerServerNichts()
    {
        Enum.GetValues<Berechtigung>().Should().OnlyContain(b => Benutzer.Administrator.Darf(b, SOMMER) && Benutzer.Administrator.DarfIrgendwo(b));
        Enum.GetValues<Berechtigung>().Should().NotContain(b => Benutzer.Server.Darf(b, SOMMER) || Benutzer.Server.DarfIrgendwo(b));
    }

    [Fact]
    public void RechteGeltenJeTurnier()
    {
        var benutzer = ZugangsUmgebung.Mitglied((SOMMER, Benutzergruppe.Turnierleitung), (WINTER, Benutzergruppe.Zuschauer));

        benutzer.Darf(Berechtigung.SpielplanErzeugen, SOMMER).Should().BeTrue();
        benutzer.Darf(Berechtigung.SpielplanErzeugen, WINTER).Should().BeFalse();
        benutzer.Darf(Berechtigung.SpielplanAnsehen, WINTER).Should().BeTrue();
    }

    [Fact]
    public void JedeBerechtigung_StehtGenauEinmalInDerTabelle_MitAnzeigetext()
    {
        Rechtetabelle.Alle.Select(r => r.Berechtigung).Should().BeEquivalentTo(Enum.GetValues<Berechtigung>());
        Rechtetabelle.Alle.Should().OnlyContain(r => r.Modul.Length > 0 && r.Aktion.Length > 0);
        Rechtetabelle.Alle.Select(r => (r.Modul, r.Aktion)).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Ansehen_GiltFuerAlle_WeilNurZuordnungUndFreigabeDasPruefen() =>
        Rechtetabelle.Alle.Where(r => r.Aktion == "ansehen").Should().HaveCount(3)
            .And.OnlyContain(r => r.Ab == Benutzergruppe.Zuschauer);

    [Fact]
    public void NurLesen_WerNirgendsErgebnisseEintragenDarf()
    {
        ZugangsUmgebung.Mitglied(Benutzergruppe.Zuschauer, SOMMER).NurLesen.Should().BeTrue();
        ZugangsUmgebung.Mitglied((SOMMER, Benutzergruppe.Zuschauer), (WINTER, Benutzergruppe.Turnierhelfer)).NurLesen.Should().BeFalse();
        ZugangsUmgebung.Mitglied(Benutzergruppe.Turnierleitung, SOMMER).NurLesen.Should().BeFalse();
    }

    // ── Offene Seiten ──────────────────────────────

    [Fact]
    public void OffeneSeiten_PassenWeiter_SolangeNurEinTurnierDazukommt()
    {
        var bisher = ZugangsUmgebung.Mitglied(Benutzergruppe.Turnierhelfer, SOMMER);

        ZugangsUmgebung.Mitglied((SOMMER, Benutzergruppe.Turnierhelfer), (WINTER, Benutzergruppe.Zuschauer))
            .PasstZuSeitenVon(bisher).Should().BeTrue();
        ZugangsUmgebung.Mitglied((SOMMER, Benutzergruppe.Turnierhelfer), (WINTER, Benutzergruppe.Turnierleitung))
            .PasstZuSeitenVon(bisher).Should().BeFalse("dem Menü fehlten sonst Einzelspiel und Import/Export");
        (bisher with { Anzeigename = "Umbenannt" }).PasstZuSeitenVon(bisher).Should().BeTrue();
        ZugangsUmgebung.Mitglied(Benutzergruppe.Turnierleitung, SOMMER).PasstZuSeitenVon(bisher).Should().BeFalse("die Gruppe ist eine andere");
        ZugangsUmgebung.Mitglied().PasstZuSeitenVon(bisher).Should().BeFalse("das Turnier ist weggefallen");
    }

    [Fact]
    public void OffeneSeiten_MitNurLeseVerbindung_PassenNichtMehr_WennErSchreibenDarf() =>
        ZugangsUmgebung.Mitglied((SOMMER, Benutzergruppe.Zuschauer), (WINTER, Benutzergruppe.Turnierhelfer))
            .PasstZuSeitenVon(ZugangsUmgebung.Mitglied(Benutzergruppe.Zuschauer, SOMMER)).Should().BeFalse();

    [Fact]
    public void Freigegeben_IstSichtbar_AberOhneRechte()
    {
        var zugang = new Turnierzugang(new Dictionary<int, Benutzergruppe> { [SOMMER] = Benutzergruppe.Turnierleitung }, [WINTER, SOMMER]);

        zugang.Sichtbare.Should().Equal(SOMMER, WINTER);
        zugang.Darf(Rechtetabelle.Zu(Berechtigung.ErgebnisseEintragen), WINTER).Should().BeFalse();
        zugang.Should().Be(new Turnierzugang(new Dictionary<int, Benutzergruppe> { [SOMMER] = Benutzergruppe.Turnierleitung }, [WINTER]));
        zugang.Should().NotBe(new Turnierzugang(new Dictionary<int, Benutzergruppe> { [SOMMER] = Benutzergruppe.Turnierleitung }, []));
    }
}
