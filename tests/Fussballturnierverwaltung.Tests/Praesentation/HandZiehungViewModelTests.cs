using FluentAssertions;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using static Fussballturnierverwaltung.Tests.Auslosungen.AuslosungTestdaten;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Anzeige der Ziehung von Hand ohne Oberfläche (#785). Die Ziehungslogik selbst prüft
/// <c>ManuelleZiehungTests</c>, hier geht es darum, dass die Anzeige ihren Stand spiegelt.</summary>
public class HandZiehungViewModelTests
{
    private const string NICHTS_GEZOGEN = "0 von 4 Teams gezogen";

    [Fact]
    public void Zuruecknehmen_DesEinzigenZugs_StehtWiederAmAnfang()
    {
        var ziehung = Starten();
        string anfangsAnsage = ziehung.Ansage;
        ziehung.FortschrittText.Should().Be(NICHTS_GEZOGEN);
        ziehung.ZuruecknehmenCommand.CanExecute(null).Should().BeFalse("es ist noch nichts gezogen");

        ziehung.Toepfe[0].Teams.First(t => t.Wahl.IstWaehlbar).Wahl.Waehlen();

        ziehung.Ansage.Should().NotBe(anfangsAnsage, "der Zug ist angenommen");
        ziehung.FortschrittText.Should().NotBe(NICHTS_GEZOGEN);
        ziehung.ZuruecknehmenCommand.CanExecute(null).Should().BeTrue();

        ziehung.ZuruecknehmenCommand.Execute(null);

        ziehung.Ansage.Should().Be(anfangsAnsage);
        ziehung.FortschrittText.Should().Be(NICHTS_GEZOGEN);
        ziehung.Toepfe[0].Teams.Should().OnlyContain(t => !t.IstGezogen);
        ziehung.ZuruecknehmenCommand.CanExecute(null).Should().BeFalse();
    }

    private static HandZiehungViewModel Starten()
    {
        var auslosung = NeueAuslosung(Rundenart.KoRunde, Auslosungsart.Manuell, [TopfMitTeams(1, 1, 4)]);
        var regeln = new RegelKontext(false, false, false, false, false, false, false, null, false);
        var logik = ManuelleZiehung.Starten(
            auslosung,
            new LosVorbereitung(regeln, new Dictionary<int, string>(), new Dictionary<int, int>()),
            Qualifikanten.Keine);

        var anzeige = new HandZiehungViewModel();
        anzeige.Starten(auslosung.Id, logik, Qualifikanten.Keine);
        return anzeige;
    }
}
