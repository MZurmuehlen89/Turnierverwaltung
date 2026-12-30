using FluentAssertions;
using Fussballturnierverwaltung.Application.Webzugang;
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

    // ── Freigabe im Netz (#843 K8, K9, K11) ────────────────

    [Fact]
    public async Task Gesperrt_SagtNochNichtVerfuegbarUndListetNichts()
    {
        _umgebung.NetzGesperrt = true;
        var seite = Seite();
        seite.Eingeschaltet = true;

        await seite.AktivierenAsync();
        seite.Netzwerk.Freigegeben = true;

        seite.Netzwerk.Beschreibung.Should().Be("Noch nicht verfügbar.");
        seite.Netzwerk.Bedienbar.Should().BeFalse();
        seite.Netzwerk.Freigegeben.Should().BeFalse();
        seite.Netzwerk.HatHindernisse.Should().BeFalse();
        seite.Netzwerk.ZeigtInhalt.Should().BeFalse();
        _umgebung.WebServer.Netz.Should().BeNull();
    }

    [Fact]
    public async Task WebZugangAus_ZeigtNichtsZurFreigabe()
    {
        var seite = Seite();

        await seite.AktivierenAsync();

        seite.Netzwerk.Bedienbar.Should().BeFalse();
        seite.Netzwerk.ZeigtInhalt.Should().BeFalse();
    }

    [Fact]
    public async Task EtwasFehlt_ZeigtNurDasUndSperrtDenSchalter()
    {
        _umgebung.Firewall.Offen = false;
        _umgebung.Netzwerk.Verbindung = NetzwerkAttrappe.Zuhause with { Kategorie = Netzkategorie.Oeffentlich };
        var seite = Seite();
        seite.Eingeschaltet = true;

        await seite.AktivierenAsync();

        var netz = seite.Netzwerk;
        netz.Bedienbar.Should().BeFalse();
        netz.FirewallSperrt.Should().BeTrue();
        netz.NetzNichtPrivat.Should().BeTrue();
        netz.NetzartText.Should().Be("Windows behandelt „FRITZ!Box 7590“ als öffentliches Netz.");
        netz.NameFehlt.Should().BeFalse();
        netz.KeinNetz.Should().BeFalse();
        netz.ZertifikatAbgelaufen.Should().BeFalse();
        netz.Netz.Should().BeNull();
    }

    [Fact]
    public async Task KeinNetzUndAbgelaufen_StehenDa()
    {
        _umgebung.Netzwerk.Verbindung = null;
        _umgebung.Zertifikate.Stand = _umgebung.Zertifikate.Stand with
        {
            GueltigBis = new DateTime(2020, 3, 14, 0, 0, 0, DateTimeKind.Local)
        };
        var seite = Seite();
        seite.Eingeschaltet = true;

        await seite.AktivierenAsync();

        seite.Netzwerk.KeinNetz.Should().BeTrue();
        seite.Netzwerk.ZertifikatAbgelaufen.Should().BeTrue();
        seite.Netzwerk.ZertifikatText.Should().Be("Das Zertifikat ist am 14.03.2020 abgelaufen.");
    }

    [Theory]
    [InlineData(Verbindungsart.Wlan, "Netz: FRITZ!Box 7590 (WLAN)")]
    [InlineData(Verbindungsart.Kabel, "Netz: FRITZ!Box 7590 (Kabel)")]
    public async Task Freigegeben_ZeigtAdresseQrCodeUndNetz(Verbindungsart art, string netzzeile)
    {
        _umgebung.Netzwerk.Verbindung = NetzwerkAttrappe.Zuhause with { Art = art };
        var seite = Seite();
        seite.Eingeschaltet = true;
        await seite.AktivierenAsync();
        seite.Netzwerk.Bedienbar.Should().BeTrue();

        seite.Netzwerk.Freigegeben = true;

        seite.Netzwerk.Adresse.Should().Be("https://turnier.example.org:5443");
        seite.Netzwerk.QrPng.Should().NotBeNullOrEmpty();
        seite.Netzwerk.Netz.Should().Be(netzzeile);
        seite.Netzwerk.HatHindernisse.Should().BeFalse();
        seite.Adresse.Should().Be(WebServerAttrappe.ADRESSE, "am PC bleibt es localhost");
    }

    [Fact]
    public async Task NetzGewechselt_ZeigtDenGrund()
    {
        var seite = Seite();
        seite.Eingeschaltet = true;
        await seite.AktivierenAsync();
        seite.Netzwerk.Freigegeben = true;

        _umgebung.Netzwerk.Verbindung = NetzwerkAttrappe.Zuhause with { Netzname = "Gasthof Post", Router = "DDEEFF000002" };
        await seite.Netzwerk.PruefenAsync();

        seite.Netzwerk.Freigegeben.Should().BeFalse();
        seite.Netzwerk.Meldung.Should().Contain("„Gasthof Post“");
        seite.Netzwerk.QrPng.Should().BeNull();
    }

    [Fact]
    public async Task Startfehler_DerFreigabe_StehtBeiIhr()
    {
        _umgebung.WebServer.Netzfehler = "Der Port 5443 ist belegt.";
        var seite = Seite();
        seite.Eingeschaltet = true;
        await seite.AktivierenAsync();

        seite.Netzwerk.Freigegeben = true;

        seite.Netzwerk.Meldung.Should().Be("Die Freigabe startet nicht: Der Port 5443 ist belegt.");
        seite.IstBereit.Should().BeTrue();
    }

    [Fact]
    public async Task FirewallKnopf_GibtFreiUndDerPunktVerschwindet()
    {
        _umgebung.Firewall.Offen = false;
        var seite = Seite();
        seite.Eingeschaltet = true;
        await seite.AktivierenAsync();

        await seite.Netzwerk.FirewallFreigebenBefehl.ExecuteAsync(null);

        seite.Netzwerk.FirewallSperrt.Should().BeFalse();
        seite.Netzwerk.Bedienbar.Should().BeTrue();
    }

    [Fact]
    public async Task PruefungOhneAenderung_MeldetNichts()
    {
        var seite = Seite();
        seite.Eingeschaltet = true;
        await seite.AktivierenAsync();
        seite.Netzwerk.Freigegeben = true;
        var gemeldet = 0;
        seite.Netzwerk.PropertyChanged += (_, _) => gemeldet++;

        await seite.Netzwerk.PruefenAsync();

        gemeldet.Should().Be(0, "sonst flackert der QR-Code alle paar Sekunden");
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
