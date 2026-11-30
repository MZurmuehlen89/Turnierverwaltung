using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;
using static Fussballturnierverwaltung.GuiTests.HandTurnier;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>#709: Die Standardregelwerk-Auswahl des Turnierkopfs folgt den gespeicherten Runden, ohne das Turnier neu zu
/// laden. Eigene Klasse und damit eigene App-Sitzung (mit <see cref="KoRegelwerkAuswahlTests"/> in einer Sitzung blieb
/// dort die Auswahl der Rundenart leer).</summary>
public sealed class TurnierkopfStandardRegelwerkTests(TurnierverwaltungApp app) : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    [Fact]
    public void Turnierkopf_StandardAuswahlFolgtDenRunden_OhneNeuladen()
    {
        const string KEIN_STANDARD = "— Kein Standard —";
        string ohneVerfahren = EindeutigerName();
        app.Hauptfenster.RegelwerkeOeffnen().Anlegen(ohneVerfahren, new Punkte(3, 1, 0));

        var turniere = app.Hauptfenster.TurniereOeffnen();
        turniere.Anlegen(EindeutigerName(), "2027", TEAMS, REGELWERK);

        // Zustand davor: ohne K.-o.-Runde bietet der Turnierkopf jedes Regelwerk und „Kein Standard“ an.
        var kopf = turniere.Kopf();
        kopf.AuswahlAngebot("StandardRegelwerk").Should().Contain(ohneVerfahren).And.Contain(KEIN_STANDARD);

        // K.-o.-Runde im Turnierstandard hinzufügen und speichern – ohne das Turnier neu zu laden.
        var runden = turniere.Runden();
        runden.Anlegen(HALBFINALE, "K.o.-Runde", 4, 2);
        runden.Speichern();

        // Danach kommen nur noch Regelwerke mit Verfahren in Frage, und „Kein Standard“ entfällt.
        var angebot = turniere.Kopf().AuswahlAngebot("StandardRegelwerk");
        angebot.Should().NotContain(ohneVerfahren).And.NotContain(KEIN_STANDARD).And.Contain(REGELWERK);
    }

    public void Dispose() => app.BeiFehlschlagBelegeSichern();
}
