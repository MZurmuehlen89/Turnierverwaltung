using System.Net;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Webzugang;
using Fussballturnierverwaltung.Infrastructure.Erweiterungen;
using Fussballturnierverwaltung.Tests.Praesentation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Webzugang;

/// <summary>#843 K8, K11, K17: die Zustände der Freigabe mit nachgestelltem Netz und Web-Server.</summary>
public sealed class NetzfreigabeTests : IDisposable
{
    private static readonly IPAddress NeueAdresse = IPAddress.Parse("192.168.1.77");

    private readonly WebZugangUmgebung _umgebung = new();
    private readonly NetzwerkAttrappe _netz = new();
    private readonly FirewallAttrappe _firewall = new();
    private readonly AblageAttrappe _ablage = new();
    private readonly Netzuhr _uhr = new();
    private readonly Netzfreigabe _freigabe;

    public NetzfreigabeTests() => _freigabe = Neu(gesperrt: false);

    private WebServerAttrappe Server => _umgebung.Server;
    private WebZugang Zugang => _umgebung.Zugang;

    public void Dispose()
    {
        _freigabe.Dispose();
        _umgebung.Dispose();
    }

    // ── Sperre (K11) ───────────────────────────────────────

    [Fact]
    public async Task Gesperrt_LaesstSichNichtEinschaltenUndPrueftNichts()
    {
        using var gesperrt = Neu(gesperrt: true);
        await Zugang.EinschaltenAsync();

        await gesperrt.PruefenAsync();
        await gesperrt.EinschaltenAsync();
        _firewall.Offen = false;
        await gesperrt.FirewallFreigebenAsync();

        gesperrt.IstFreigegeben.Should().BeFalse();
        _firewall.Offen.Should().BeFalse("gesperrt wird auch keine Regel angelegt");
        Server.Starts.Should().Be(1);
        _firewall.Gelesen.Should().Be(0);
    }

    [Fact]
    public void InDerApp_IstDieFreigabeGesperrt()
    {
        var dienste = new ServiceCollection().AddInfrastruktur(new ConfigurationBuilder().Build());

        using var anbieter = dienste.BuildServiceProvider();

        anbieter.GetRequiredService<Freigabesperre>().Aktiv.Should().BeTrue("Name und Zertifikat fehlen noch (Teil B)");
    }

    // ── Was fehlt ──────────────────────────────────────────

    [Fact]
    public async Task Pruefen_OhneMangel_FehltNichts()
    {
        await _freigabe.PruefenAsync();

        _freigabe.Hindernisse.Should().BeEmpty();
        _freigabe.Verbindung.Should().Be(NetzwerkAttrappe.Zuhause);
    }

    [Fact]
    public async Task Pruefen_NenntAllesWasFehlt()
    {
        _ablage.Stand = new Zertifikatsstand(null, "", null);
        _netz.Verbindung = null;
        _firewall.Offen = false;

        await _freigabe.PruefenAsync();

        _freigabe.Hindernisse.Should().Equal(
            Hindernis.NameUndZertifikatFehlen, Hindernis.KeinNetz, Hindernis.FirewallSperrt);
    }

    [Theory]
    [InlineData(Netzkategorie.Oeffentlich)]
    [InlineData(Netzkategorie.Domaene)]
    public async Task Pruefen_NurEinPrivatesNetzGenuegt(Netzkategorie kategorie)
    {
        _netz.Verbindung = NetzwerkAttrappe.Zuhause with { Kategorie = kategorie };

        await _freigabe.PruefenAsync();

        _freigabe.Hindernisse.Should().Equal(Hindernis.NetzNichtPrivat);
    }

    [Fact]
    public async Task Pruefen_AbgelaufenesZertifikat()
    {
        _ablage.Stand = _ablage.Stand with { GueltigBis = new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Local) };

        await _freigabe.PruefenAsync();

        _freigabe.Hindernisse.Should().Equal(Hindernis.ZertifikatAbgelaufen);
    }

    [Fact]
    public async Task FirewallFreigeben_PrueftDanachNeu()
    {
        _firewall.Offen = false;
        await _freigabe.PruefenAsync();

        await _freigabe.FirewallFreigebenAsync();

        _freigabe.Hindernisse.Should().BeEmpty();
    }

    // ── Ein und aus ────────────────────────────────────────

    [Fact]
    public async Task Einschalten_StartetDenServerMitFreigabeNeu()
    {
        await FreigebenAsync();

        _freigabe.IstFreigegeben.Should().BeTrue();
        _freigabe.Adresse.Should().Be(new Uri("https://turnier.example.org:5443"));
        Server.Netz.Should().Be(new Netzzugang(
            AblageAttrappe.NAME, NetzwerkAttrappe.Zuhause.Adresse, 5443, "zertifikate"));
        _uhr.LaufendeTakte.Should().Be(1);
    }

    [Fact]
    public async Task Einschalten_NichtOhneWebZugangUndNichtWennEtwasFehlt()
    {
        await _freigabe.EinschaltenAsync();
        _freigabe.IstFreigegeben.Should().BeFalse("der Web-Zugang ist aus");

        await Zugang.EinschaltenAsync();
        _firewall.Offen = false;
        await _freigabe.EinschaltenAsync();

        _freigabe.IstFreigegeben.Should().BeFalse();
        Server.Netz.Should().BeNull();
        Server.Starts.Should().Be(1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AusschaltenWaehrendDerPruefung_GibtNichtFrei(bool ueberDenWebZugang)
    {
        await Zugang.EinschaltenAsync();
        var antwort = new TaskCompletionSource();
        _firewall.Antwort = antwort.Task;
        var einschalten = _freigabe.EinschaltenAsync();
        _freigabe.IstEingeschaltet.Should().BeTrue("der Schalter bleibt auf Ein");

        if (ueberDenWebZugang) await Zugang.AusschaltenAsync();
        else await _freigabe.AusschaltenAsync();
        antwort.SetResult();
        await einschalten;

        _freigabe.IstEingeschaltet.Should().BeFalse();
        Server.Netz.Should().BeNull();
        await Zugang.EinschaltenAsync();
        Server.Netz.Should().BeNull();
    }

    [Fact]
    public async Task Ausschalten_LaesstDenWebZugangFuerDiesenPcLaufen()
    {
        await FreigebenAsync();

        await _freigabe.AusschaltenAsync();

        _freigabe.IstFreigegeben.Should().BeFalse();
        _freigabe.Adresse.Should().BeNull();
        Server.Netz.Should().BeNull();
        Server.Laeuft.Should().BeTrue();
        _uhr.LaufendeTakte.Should().Be(0);
    }

    [Fact]
    public async Task WebZugangAus_BeendetAuchDieFreigabe_UndSieKommtNichtVonSelbstWieder()
    {
        await FreigebenAsync();

        await Zugang.AusschaltenAsync();
        await Zugang.EinschaltenAsync();

        _freigabe.IstFreigegeben.Should().BeFalse();
        Server.Netz.Should().BeNull();
    }

    [Fact]
    public async Task ServerEndetVonSichAus_BeendetDieFreigabe()
    {
        await FreigebenAsync();

        Server.EndetVonSichAus("abgestürzt");
        await _umgebung.AbwartenAsync(() => !_freigabe.IstFreigegeben);

        _freigabe.IstFreigegeben.Should().BeFalse();
        _uhr.LaufendeTakte.Should().Be(0);
    }

    [Fact]
    public async Task StartScheitertMitFreigabe_MeldetDieUrsacheUndLaeuftOhneSieWeiter()
    {
        await Zugang.EinschaltenAsync();
        Server.Netzfehler = "Der Port 5443 ist belegt.";

        await _freigabe.EinschaltenAsync();

        _freigabe.IstFreigegeben.Should().BeFalse();
        _freigabe.Meldung.Should().Be("Die Freigabe startet nicht: Der Port 5443 ist belegt.");
        Zugang.Zustand.Should().Be(WebZugangZustand.Bereit);
        Zugang.IstEingeschaltet.Should().BeTrue();
        Zugang.Fehlermeldung.Should().BeNull();
        Server.Netz.Should().BeNull();
    }

    // ── Netzwechsel (K17) ──────────────────────────────────

    [Fact]
    public async Task OeffentlichesNetz_BeendetDieFreigabeSofort()
    {
        await FreigebenAsync();

        await WechselnAsync(NetzwerkAttrappe.Zuhause with { Kategorie = Netzkategorie.Oeffentlich });

        _freigabe.IstFreigegeben.Should().BeFalse();
        _freigabe.Meldung.Should().Contain("privates Netz");
        Server.Netz.Should().BeNull();
    }

    [Fact]
    public async Task AnderesNetz_BeendetDieFreigabeUndNenntEs()
    {
        await FreigebenAsync();

        await WechselnAsync(NetzwerkAttrappe.Zuhause with { Netzname = "Gasthof Post", Router = "DDEEFF000002" });

        _freigabe.IstFreigegeben.Should().BeFalse();
        _freigabe.Meldung.Should().Contain("anderen Netz").And.Contain("„Gasthof Post“");
    }

    [Fact]
    public async Task KabelStattWlanAmSelbenRouter_ZiehtAufDieNeueAdresseUm()
    {
        await FreigebenAsync();

        await WechselnAsync(NetzwerkAttrappe.Zuhause with
        {
            Netzname = "Netzwerk 2", Art = Verbindungsart.Kabel, Adresse = NeueAdresse
        });

        _freigabe.IstFreigegeben.Should().BeTrue();
        _freigabe.Meldung.Should().BeNull();
        Server.Netz!.Adresse.Should().Be(NeueAdresse);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OhneNetzOderOhneRouterangabe_ErstNachDerBedenkzeitBeendet(bool nurRouterUnbekannt)
    {
        await FreigebenAsync();
        var unklar = nurRouterUnbekannt
            ? NetzwerkAttrappe.Zuhause with { Router = null, Adresse = NeueAdresse }
            : null;

        await WechselnAsync(unklar);
        _uhr.Jetzt += TimeSpan.FromSeconds(9);
        await _freigabe.NetzPruefenAsync();
        _freigabe.IstFreigegeben.Should().BeTrue();

        _uhr.Jetzt += TimeSpan.FromSeconds(1);
        await _freigabe.NetzPruefenAsync();

        _freigabe.IstFreigegeben.Should().BeFalse();
        _freigabe.Meldung.Should().Contain("keinem Netz");
    }

    [Fact]
    public async Task KurzOhneNetz_ZaehltDanachWiederVonVorn()
    {
        await FreigebenAsync();
        await WechselnAsync(null);
        _uhr.Jetzt += TimeSpan.FromSeconds(9);
        await WechselnAsync(NetzwerkAttrappe.Zuhause);

        await WechselnAsync(null);
        _uhr.Jetzt += TimeSpan.FromSeconds(9);
        await _freigabe.NetzPruefenAsync();

        _freigabe.IstFreigegeben.Should().BeTrue();
    }

    [Fact]
    public async Task OhneRouterangabeVonAnfangAn_ZaehlenAdresseUndName()
    {
        _netz.Verbindung = NetzwerkAttrappe.Zuhause with { Router = null };
        await FreigebenAsync();

        await _freigabe.NetzPruefenAsync();
        _freigabe.IstFreigegeben.Should().BeTrue();

        await WechselnAsync(_netz.Verbindung with { Adresse = NeueAdresse });
        _freigabe.IstFreigegeben.Should().BeFalse();
    }

    /// <summary>Ohne offene Seite: Windows meldet die Änderung oder der Takt findet sie.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Netzwechsel_WirktOhneZutun(bool gemeldet)
    {
        using var oberflaeche = new SammelKontext();
        await FreigebenAsync();
        _netz.Verbindung = NetzwerkAttrappe.Zuhause with { Kategorie = Netzkategorie.Oeffentlich };

        if (gemeldet) _netz.Melden();
        else _uhr.Takt();
        oberflaeche.AllesAusfuehren();

        _freigabe.IstFreigegeben.Should().BeFalse();
    }

    // ── Hilfen ─────────────────────────────────────────────

    private Netzfreigabe Neu(bool gesperrt) => new(Zugang, _netz,
        new Freigabevoraussetzungen(_firewall, _ablage, _uhr), _uhr, new Freigabesperre(gesperrt));

    private async Task FreigebenAsync()
    {
        await Zugang.EinschaltenAsync();
        await _freigabe.EinschaltenAsync();
    }

    private Task WechselnAsync(Netzverbindung? verbindung)
    {
        _netz.Verbindung = verbindung;
        return _freigabe.NetzPruefenAsync();
    }
}
