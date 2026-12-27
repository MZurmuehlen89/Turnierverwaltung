using FluentAssertions;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Tests.Webzugang;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Seite „Web-Zugang“ (#52, K3): was sie je Zustand zeigt.</summary>
public sealed class WebZugangViewModelTests : IDisposable
{
    private readonly ViewModelUmgebung _umgebung = new();

    private WebZugangViewModel Seite() => _umgebung.Erzeugen<WebZugangViewModel>();

    public void Dispose() => _umgebung.Dispose();

    [Fact]
    public void Ausgeschaltet_ZeigtWederAdresseNochFehler()
    {
        var seite = Seite();

        seite.Eingeschaltet.Should().BeFalse();
        seite.Startet.Should().BeFalse();
        seite.IstBereit.Should().BeFalse();
        seite.Adresse.Should().BeNull();
        seite.NeuerAnmeldelink().Should().BeNull();
        seite.Fehlermeldung.Should().BeNull();
    }

    [Fact]
    public void Einschalten_ZeigtErstDenStartUndErstDanachDieAdresse()
    {
        var antwort = new TaskCompletionSource();
        _umgebung.WebServer.Antwort = antwort.Task;
        var seite = Seite();

        seite.Eingeschaltet = true;

        seite.Eingeschaltet.Should().BeTrue();
        seite.Startet.Should().BeTrue();
        seite.Adresse.Should().BeNull("er antwortet noch nicht");
    }

    [Fact]
    public void Bereit_ZeigtDieAdresse_UndAusschaltenNimmtSieWeg()
    {
        var seite = Seite();
        var gemeldet = 0;
        seite.PropertyChanged += (_, _) => gemeldet++;

        seite.Eingeschaltet = true;

        seite.IstBereit.Should().BeTrue();
        seite.Adresse.Should().Be(WebServerAttrappe.ADRESSE);
        gemeldet.Should().BePositive("die Ansicht muss nachziehen");

        seite.Eingeschaltet = false;

        seite.IstBereit.Should().BeFalse();
        seite.Adresse.Should().BeNull();
        _umgebung.WebServer.Laeuft.Should().BeFalse();
    }

    [Fact]
    public void Anmeldelink_FuehrtZumServer_UndIstJedesMalNeu()
    {
        var seite = Seite();
        seite.Eingeschaltet = true;

        var link = seite.NeuerAnmeldelink()!;

        link.GetLeftPart(UriPartial.Path).Should().Be(WebServerAttrappe.ADRESSE + "/administrator");
        link.Fragment.Length.Should().BeGreaterThan(20);
        (link.Fragment == seite.NeuerAnmeldelink()!.Fragment).Should().BeFalse("er gilt nur einmal");
    }

    [Fact]
    public void Startfehler_ZeigtDieUrsacheUndDerSchalterStehtAufAus()
    {
        _umgebung.WebServer.Startfehler = "Der Port 5080 ist belegt.";
        var seite = Seite();

        seite.Eingeschaltet = true;

        seite.Fehlermeldung.Should().Be("Der Port 5080 ist belegt.");
        seite.Eingeschaltet.Should().BeFalse();
        seite.IstBereit.Should().BeFalse();
    }

    [Fact]
    public void ErneutesOeffnenDerSeite_ZeigtDenLaufendenServerOhneNeuenStart()
    {
        Seite().Eingeschaltet = true;

        var seite = Seite();
        seite.Eingeschaltet = true; // Der Schalter meldet seine Stellung zurück

        seite.IstBereit.Should().BeTrue();
        _umgebung.WebServer.Starts.Should().Be(1);
    }

    [Fact]
    public void Verworfen_MeldetNichtMehr()
    {
        var seite = Seite();
        var gemeldet = 0;
        seite.PropertyChanged += (_, _) => gemeldet++;

        seite.Dispose();
        seite.Eingeschaltet = true;

        gemeldet.Should().Be(0);
    }
}
