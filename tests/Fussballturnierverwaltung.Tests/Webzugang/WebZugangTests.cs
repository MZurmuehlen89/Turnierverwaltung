using FluentAssertions;
using Fussballturnierverwaltung.Application.Webzugang;

namespace Fussballturnierverwaltung.Tests.Webzugang;

/// <summary>Zustände des Schalters „Web-Zugang“ (#52, K3 und K5) mit einem Server, den der Test steuert.</summary>
public sealed class WebZugangTests : IDisposable
{
    private readonly WebZugangUmgebung _umgebung = new();

    private WebZugang Zugang => _umgebung.Zugang;
    private WebServerAttrappe Server => _umgebung.Server;

    public void Dispose() => _umgebung.Dispose();

    [Fact]
    public async Task Einschalten_IstErstBereitWennDerServerAntwortet_UndBleibtGespeichert()
    {
        var antwort = new TaskCompletionSource();
        Server.Antwort = antwort.Task;

        var einschalten = Zugang.EinschaltenAsync();

        Zugang.Zustand.Should().Be(WebZugangZustand.Startet);
        Zugang.Adresse.Should().BeNull();
        antwort.SetResult();
        await einschalten;
        Zugang.Zustand.Should().Be(WebZugangZustand.Bereit);
        Zugang.Adresse.Should().Be(WebServerAttrappe.ADRESSE);
        var naechsterStart = _umgebung.Neu();
        await naechsterStart.BeimStartAsync();
        naechsterStart.IstEingeschaltet.Should().BeTrue("der Schalter gilt auch beim nächsten Programmstart");
    }

    [Fact]
    public async Task ScheitertEineZweiteInstanz_BleibtDerZugangDerErstenBestehen()
    {
        await Zugang.EinschaltenAsync();
        var zweite = _umgebung.Neu();
        Server.Startfehler = "Der Port 5080 ist belegt.";

        await zweite.BeimStartAsync();

        zweite.IstEingeschaltet.Should().BeFalse();
        Zugang.IstEingeschaltet.Should().BeTrue("der Server der ersten Instanz läuft weiter");
        Server.Startfehler = null;
        var naechsterStart = _umgebung.Neu();
        await naechsterStart.BeimStartAsync();
        naechsterStart.IstEingeschaltet.Should().BeTrue("ein gescheiterter Start verstellt nichts Gespeichertes");
    }

    [Fact]
    public async Task BeimStart_StartetNurMitGespeichertemSchalter()
    {
        await Zugang.BeimStartAsync();
        Server.Starts.Should().Be(0);

        await Zugang.EinschaltenAsync();
        await Zugang.AnhaltenAsync();

        await _umgebung.Neu().BeimStartAsync();

        Server.Starts.Should().Be(2);
    }

    [Fact]
    public async Task Ausschalten_BeendetDenServerUndSpeichertAus()
    {
        await Zugang.EinschaltenAsync();

        await Zugang.AusschaltenAsync();

        Server.Laeuft.Should().BeFalse();
        Zugang.Zustand.Should().Be(WebZugangZustand.Aus);
        Zugang.Adresse.Should().BeNull();
        Zugang.IstEingeschaltet.Should().BeFalse();
    }

    [Fact]
    public async Task AusschaltenWaehrendDesStarts_MeldetKeinenFehler()
    {
        Server.Antwort = new TaskCompletionSource().Task;
        var einschalten = Zugang.EinschaltenAsync();

        await Zugang.AusschaltenAsync();
        await einschalten;

        Zugang.Zustand.Should().Be(WebZugangZustand.Aus);
        Zugang.Fehlermeldung.Should().BeNull();
        Zugang.IstEingeschaltet.Should().BeFalse();
    }

    [Fact]
    public async Task Startfehler_ZeigtDieUrsacheUndStelltDenSchalterAufAus()
    {
        Server.Startfehler = "Der Port 5080 ist belegt.";

        await Zugang.EinschaltenAsync();

        Zugang.Zustand.Should().Be(WebZugangZustand.Aus);
        Zugang.Fehlermeldung.Should().Be("Der Port 5080 ist belegt.");
        Zugang.IstEingeschaltet.Should().BeFalse();

        // Der nächste Versuch räumt die alte Meldung weg
        Server.Startfehler = null;
        await Zugang.EinschaltenAsync();
        Zugang.Fehlermeldung.Should().BeNull();
    }

    [Fact]
    public async Task EndetDerServerVonSichAus_StehtDieUrsacheDaUndDerSchalterAufAus()
    {
        await Zugang.EinschaltenAsync();
        var geaendert = 0;
        Zugang.Geaendert += (_, _) => geaendert++;

        Server.EndetVonSichAus("abgestürzt");
        await _umgebung.AbwartenAsync(() => Zugang.Zustand == WebZugangZustand.Aus);

        Zugang.Fehlermeldung.Should().Be("abgestürzt");
        Zugang.IstEingeschaltet.Should().BeFalse();
        geaendert.Should().Be(1);
    }

    [Fact]
    public async Task WaehrendAngehalten_RuhtDerServerUndLaeuftDanachWieder()
    {
        await Zugang.EinschaltenAsync();
        var liefDabei = true;

        await Zugang.WaehrendAngehaltenAsync(() =>
        {
            liefDabei = Server.Laeuft;
            return Task.CompletedTask;
        });

        liefDabei.Should().BeFalse();
        Server.Laeuft.Should().BeTrue();
        Zugang.Zustand.Should().Be(WebZugangZustand.Bereit);
    }

    [Fact]
    public async Task EinschaltenWaehrendAngehalten_StartetErstDanach()
    {
        var vorgang = new TaskCompletionSource();
        var angehalten = Zugang.WaehrendAngehaltenAsync(() => vorgang.Task);

        await Zugang.EinschaltenAsync();

        Zugang.IstEingeschaltet.Should().BeTrue();
        Server.Starts.Should().Be(0, "der Server darf dem Vorgang nicht in die Datenbank greifen");
        vorgang.SetResult();
        await angehalten;
        Zugang.Zustand.Should().Be(WebZugangZustand.Bereit);
        Server.Starts.Should().Be(1);
    }

    [Fact]
    public async Task WaehrendAngehalten_AuchBeiEinemFehlerLaeuftErWieder()
    {
        await Zugang.EinschaltenAsync();

        var vorgang = () => Zugang.WaehrendAngehaltenAsync(() => throw new InvalidOperationException("kaputt"));

        await vorgang.Should().ThrowAsync<InvalidOperationException>();
        Server.Laeuft.Should().BeTrue();
    }

    [Fact]
    public async Task WaehrendAngehalten_OhneEingeschaltetenZugang_StartetNichts()
    {
        await Zugang.WaehrendAngehaltenAsync(() => Task.CompletedTask);

        Server.Starts.Should().Be(0);
    }
}
