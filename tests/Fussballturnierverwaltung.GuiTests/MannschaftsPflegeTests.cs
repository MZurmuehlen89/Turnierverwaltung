using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Stammdatenpflege am Beispiel Mannschaft (#523): anlegen, bearbeiten, Feldmarkierung, Spielweise und
/// Löschen mit Rückfrage. Jeder Test legt seine Mannschaft unter eindeutigem Namen selbst an; der Seed bleibt
/// unverändert. Pflichtfelder, Vorgaben, Rating-Vorschlag und „geändert“ prüft <c>MannschaftenViewModelTests</c>
/// (#782).</summary>
public sealed class MannschaftsPflegeTests(TurnierverwaltungApp app) : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    private const string NAME_LEER = "Mannschaftsname darf nicht leer sein.";
    private const string KUERZEL_LEER = "Kürzel darf nicht leer sein.";

    private readonly MannschaftenSeite _seite = app.Hauptfenster.MannschaftenOeffnen();

    [Fact]
    public void Anlegen_ErscheintMitSeinenWertenInDerListe()
    {
        string name = EindeutigerName();

        _seite.Anlegen(name, "GTA", 80);

        _seite.Eintrag(name).Should().Be(new MannschaftsEintrag(name, "GTA", 80));
        _seite.FehlerAbwarten().Should().BeEmpty();
    }

    [Fact]
    public void Bearbeiten_UebernimmtDieAenderungen()
    {
        string name = EindeutigerName();
        _seite.Anlegen(name, "GTB", 80);

        _seite.Auswaehlen(name);
        _seite.KurznameEingeben("GTX");
        _seite.OffensivSetzen(55);
        _seite.Speichern();

        _seite.Eintrag(name).Should().Be(new MannschaftsEintrag(name, "GTX", 55));
        _seite.Auswaehlen(name);
        _seite.Kurzname.Should().Be("GTX");
        _seite.Protokoll.Should().StartWith("Angelegt von Administrator am ").And.Contain("Geändert von Administrator am ");
    }

    /// <summary>Feldmarkierung (#595): Der Fehler steht am Feld (HelpText), ein Klick auf ihn in der Meldungsleiste
    /// setzt den Fokus ins Feld, und sobald das Feld gültig ist, ist die Markierung weg.</summary>
    [Fact]
    public void Feldmarkierung_ZeigtDenFehlerAmFeld_UndDieLeisteSpringtHin()
    {
        _seite.Neu();
        Feldmarkierung.FehlerAbwarten(_seite.Feld("Name"), NAME_LEER).Should().Be(NAME_LEER);
        Feldmarkierung.FehlerAbwarten(_seite.Feld("Kurzname"), KUERZEL_LEER).Should().Be(KUERZEL_LEER);

        _seite.Meldungen.Anspringen(KUERZEL_LEER);
        Feldmarkierung.FokusAbwarten(_seite.Feld("Kurzname")).Should().BeTrue("der Klick springt ins Feld des Fehlers");

        _seite.NameEingeben(EindeutigerName());
        Feldmarkierung.FehlerAbwarten(_seite.Feld("Name"), "").Should().BeEmpty("der Name ist jetzt gültig");
        Feldmarkierung.FehlerAbwarten(_seite.Feld("Kurzname"), KUERZEL_LEER).Should().Be(KUERZEL_LEER);

        _seite.Abbrechen();
    }

    [Fact]
    public void Loeschen_FragtNachUndEntferntErstNachBestaetigung()
    {
        string name = EindeutigerName();
        _seite.Anlegen(name, "GTL", 70);

        _seite.Auswaehlen(name);
        _seite.Loeschen(bestaetigen: false);
        _seite.Eintrag(name).Name.Should().Be(name, "Abbrechen lässt die Mannschaft stehen");

        _seite.Auswaehlen(name);
        _seite.Loeschen(bestaetigen: true);
        _seite.NichtMehrGelistetAbwarten(name).Should().BeTrue("die Mannschaft ist gelöscht");
    }

    /// <summary>Spielweise (#667, #677, #669): Der Vorschlag aus den Ratings lässt sich übernehmen, die vier gewählten
    /// Eigenschaften stehen nach dem Speichern und erneuten Öffnen wieder da.</summary>
    [Fact]
    public void Spielweise_UebernehmenUndWaehlen_WirdGespeichertUndWiederGezeigt()
    {
        string name = EindeutigerName();
        _seite.Anlegen(name, "GTS", 74);
        _seite.Auswaehlen(name);
        _seite.SpeichernFreigabeAbwarten(false).Should().BeFalse("frisch geladen ist nichts geändert");

        _seite.VorschlagAbwarten(VORSCHLAG + "offensiv").Should().Be(VORSCHLAG + "offensiv");
        _seite.VorschlagUebernehmen();
        _seite.GrundausrichtungAbwarten("Offensiv").Should().Be("Offensiv");
        _seite.VorschlagAbwarten(PASST).Should().Be(PASST);
        _seite.UebernehmenSichtbarAbwarten(false).Should().BeFalse("ohne Abweichung gibt es nichts zu übernehmen");
        _seite.SpeichernFreigabeAbwarten(true).Should().BeTrue("die Übernahme ist eine Änderung");

        _seite.GrundausrichtungWaehlen("SehrDefensiv");
        _seite.FlexibilitaetWaehlen("Starr");
        _seite.KonditionWaehlen("Schwach");
        _seite.NervenstaerkeWaehlen("Stark");
        _seite.Speichern();

        _seite.Auswaehlen(name);
        _seite.GrundausrichtungAbwarten("SehrDefensiv").Should().Be("SehrDefensiv");
        _seite.FlexibilitaetAbwarten("Starr").Should().Be("Starr");
        _seite.KonditionAbwarten("Schwach").Should().Be("Schwach");
        _seite.NervenstaerkeAbwarten("Stark").Should().Be("Stark");
    }

    private const string VORSCHLAG = "Vorschlag aus den Ratings: ";
    private const string PASST = "Entspricht dem Vorschlag aus den Ratings.";

    public void Dispose() => app.BeiFehlschlagBelegeSichern();

    private static string EindeutigerName() => $"GuiTest {Guid.NewGuid().ToString("N")[..8]}";
}
