using System.Text.RegularExpressions;
using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;
using GuiTest.Framework;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>„Ergebnis löschen“ im Spielmenü (#662, K3): die Rückfrage mit Hinweis auf die Folgerunde und was bestätigt
/// bzw. abgelehnt daraus folgt. Die Kaskade selbst prüfen die Unit-Tests (<c>PlatzhalterKaskadeServiceTests</c>); hier
/// geht es nur um die Verdrahtung des Menüs. Eigene Klasse und damit eigene App-Sitzung, siehe <see cref="HandTurnier"/>.</summary>
public sealed partial class SpielKontextmenueLoeschenTests(TurnierverwaltungApp app) : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    private SpielMenue? _offenesMenue;

    /// <summary>K3: „Ergebnis löschen“ an einem Gruppenspiel, aus dessen Tabelle die Paarungen des gespielten Halbfinales
    /// stammen, fragt mit Hinweis auf die Folgerunde nach. Abgelehnt bleibt alles; bestätigt ist das Ergebnis weg und die
    /// betroffenen Halbfinals stehen wieder ohne Ergebnis mit Platzhaltern da. Die Zahl der betroffenen Spiele nennt die
    /// Rückfrage selbst; das Mini-Turnier hat Platzhalter aus der Auslosung, die Vorbelegung des Handturniers nicht.</summary>
    [Fact]
    public void ErgebnisLoeschen_MitFolgerunde_FragtNachUndSetztDenPlatzhalterZurueck()
    {
        var (turnier, auslosung) = MiniTurnier.GruppenauslosungVorbereiten(app.Hauptfenster);
        auslosung.Durchfuehren();
        turnier.RundeSimulieren(MiniTurnier.GRUPPENPHASE, MiniTurnier.SPIELE_GRUPPENPHASE);
        var koAuslosung = turnier.Auslosung();
        koAuslosung.Anlegen(MiniTurnier.HALBFINALE);
        koAuslosung.ToepfeAutomatischBefuellen();
        koAuslosung.Durchfuehren();
        var halbfinaleVorher = turnier.RundeSimulieren(MiniTurnier.HALBFINALE, 2);
        halbfinaleVorher.Should().OnlyContain(s => s.IstGespielt);

        var spielplan = turnier.Spielplan();
        spielplan.RundeWaehlen(MiniTurnier.GRUPPENPHASE);
        var spiel = spielplan.Spiele()[0];
        int vorher = spielplan.Fortschritt.Gespielt;

        // abgelehnt
        var menue = _offenesMenue = spielplan.Kontextmenue(spiel.Heim, spiel.Auswaerts);
        menue.Waehlen(SpielMenue.ERGEBNIS_LOESCHEN);
        var dialog = spielplan.LoeschenRueckfrage();
        var texte = dialog.Element.FindAllDescendants().Select(e => e.NameOrEmpty()).Where(t => t.Length > 0).ToList();
        var hinweis = texte.Select(t => HinweisMuster().Match(t)).FirstOrDefault(m => m.Success);
        hinweis.Should().NotBeNull($"die Rückfrage nennt die Auswirkung auf die Folgerunde, sie lautet: {string.Join(" | ", texte)}");
        int betroffen = int.Parse(hinweis!.Groups[1].Value);
        betroffen.Should().BePositive();
        dialog.Close();
        app.Hauptfenster.WarteBisRuhig();
        spielplan.Fortschritt.Gespielt.Should().Be(vorher, "abgelehnt bleibt alles unverändert");

        // bestätigt
        menue = _offenesMenue = spielplan.Kontextmenue(spiel.Heim, spiel.Auswaerts);
        menue.Waehlen(SpielMenue.ERGEBNIS_LOESCHEN);
        spielplan.LoeschenRueckfrage().Confirm();
        Wait.Until(() => spielplan.Fortschritt.Gespielt == vorher - 1 - betroffen, Wait.DefaultTimeout,
            $"das Gruppenspiel und {betroffen} Folgespiel(e) ohne Ergebnis");
        app.Hauptfenster.WarteBisRuhig();
        spielplan.Spiele().Single(s => s.Heim == spiel.Heim && s.Auswaerts == spiel.Auswaerts).IstGespielt.Should().BeFalse();

        spielplan.RundeWaehlen(MiniTurnier.HALBFINALE);
        var halbfinaleNachher = spielplan.Spiele();
        halbfinaleNachher.Count(s => !s.IstGespielt).Should().Be(betroffen);
        halbfinaleNachher.Where(s => !s.IstGespielt).Should().OnlyContain(
            s => !halbfinaleVorher.Any(v => v.Heim == s.Heim && v.Auswaerts == s.Auswaerts),
            "ein zurückgesetztes Halbfinale zeigt wieder die Platzhalter statt der Mannschaften");
    }

    [GeneratedRegex(@"Zusätzlich werden dadurch (\d+) Ergebnis")]
    private static partial Regex HinweisMuster();

    public void Dispose()
    {
        _offenesMenue?.Schliessen();
        app.BeiFehlschlagBelegeSichern();
    }
}
