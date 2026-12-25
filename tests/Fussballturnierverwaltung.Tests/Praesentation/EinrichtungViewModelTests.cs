using FluentAssertions;
using Fussballturnierverwaltung.Application.Einstellungen;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Ablauf des Startfensters (#52): wann die Auswahl erscheint, Fortschritt, Fehler, Wiederholen, Abbrechen.</summary>
public sealed class EinrichtungViewModelTests
{
    private readonly EinrichtungAttrappe _einrichtung = new();

    // ── Womit das Fenster beginnt ────────────────────────

    [Fact]
    public void Voreinstellung_MitProgrammen_ZeigtAuswahlOhneUrsache()
    {
        var vm = Begonnen(new DatenbankVerbindung());

        vm.Ansicht.Should().Be(EinrichtungsAnsicht.Auswahl);
        vm.Ursache.Should().BeNull("auf einem frischen PC ist „keine Verbindung“ kein Fehler");
        vm.ZeigtZurueck.Should().BeFalse();
    }

    [Fact]
    public void Voreinstellung_OhneProgramme_ZeigtFormularOhneZurueck()
    {
        _einrichtung.IstMoeglich = false;

        var vm = Begonnen(new DatenbankVerbindung());

        vm.Ansicht.Should().Be(EinrichtungsAnsicht.VorhandenerServer);
        vm.ZeigtZurueck.Should().BeFalse("ohne Programme gibt es keine Auswahl");
    }

    // Jede Zeile weicht in genau einem Feld von der Voreinstellung ab
    [Theory]
    [InlineData("turnierlaptop", 5432, "turnierverwaltung", "turnierverwaltung", null)]
    [InlineData("localhost", 1, "turnierverwaltung", "turnierverwaltung", null)]
    [InlineData("localhost", 5432, "andere", "turnierverwaltung", null)]
    [InlineData("localhost", 5432, "turnierverwaltung", "jemand", null)]
    [InlineData("localhost", 5432, "turnierverwaltung", "turnierverwaltung", "AAAA")]
    public void EingestellteVerbindung_ZeigtFormular_ZurueckFuehrtZurAuswahl(
        string server, int port, string datenbank, string benutzer, string? verschluesselt)
    {
        var vm = Begonnen(new DatenbankVerbindung
        {
            Server = server,
            Port = port,
            Datenbank = datenbank,
            Benutzer = benutzer,
            KennwortVerschluesselt = verschluesselt
        });

        vm.Ansicht.Should().Be(EinrichtungsAnsicht.VorhandenerServer);
        vm.ZeigtZurueck.Should().BeTrue();
        vm.Zurueck();
        vm.Ansicht.Should().Be(EinrichtungsAnsicht.Auswahl);
    }

    [Fact]
    public void EigenerServer_ZeigtUrsacheUndErneutVersuchen()
    {
        var vm = Begonnen(new DatenbankVerbindung { EigenerServer = true, Port = 5433 });

        vm.Ansicht.Should().Be(EinrichtungsAnsicht.EigenerServer);
        vm.Ursache.Should().Be("Ursache");
        vm.ZeigtErneut.Should().BeTrue();
        vm.ZeigtZurueck.Should().BeTrue();
    }

    [Fact]
    public void EigenerServerOhneProgramme_ZurueckFuehrtZumFormular()
    {
        _einrichtung.IstMoeglich = false;
        var vm = Begonnen(new DatenbankVerbindung { EigenerServer = true });

        vm.Zurueck();

        vm.Ansicht.Should().Be(EinrichtungsAnsicht.VorhandenerServer);
        vm.Ursache.Should().BeNull();
    }

    // ── Einrichten ────────────────────────

    [Fact]
    public async Task Einrichten_Erfolg_LiefertWahr()
    {
        var vm = Begonnen(new DatenbankVerbindung());

        var bereit = await vm.EinrichtenAsync();

        bereit.Should().BeTrue();
        vm.Ursache.Should().BeNull();
    }

    [Fact]
    public async Task Einrichten_Fehler_MarkiertDenSchrittUndZeigtDieUrsache()
    {
        _einrichtung.Ablauf = (fortschritt, _) =>
        {
            fortschritt.Report(EinrichtungsSchritt.Datenbankordner);
            fortschritt.Report(EinrichtungsSchritt.ServerStart);
            throw new DatenbankEinrichtungException("Port belegt");
        };
        var vm = Begonnen(new DatenbankVerbindung());

        var bereit = await MitSofortKontext(vm.EinrichtenAsync);

        bereit.Should().BeFalse();
        vm.Ansicht.Should().Be(EinrichtungsAnsicht.Fehler);
        vm.Ursache.Should().Be("Port belegt");
        vm.Schritte.Select(z => z.Zustand).Should().Equal(
            SchrittZustand.Fertig, SchrittZustand.Fehlgeschlagen, SchrittZustand.Offen, SchrittZustand.Offen);
    }

    [Fact]
    public async Task ErneutVersuchen_NachFehler_BeginntVonVorn()
    {
        _einrichtung.Ablauf = (fortschritt, _) =>
        {
            fortschritt.Report(EinrichtungsSchritt.Datenbank);
            throw new InvalidOperationException("außen", new InvalidOperationException("innen"));
        };
        var vm = Begonnen(new DatenbankVerbindung());
        await MitSofortKontext(vm.EinrichtenAsync);
        vm.Ursache.Should().Be("innen");
        _einrichtung.Ablauf = (_, _) => Task.CompletedTask;

        var bereit = await MitSofortKontext(vm.EinrichtenAsync);

        bereit.Should().BeTrue();
        vm.Ursache.Should().BeNull();
        vm.Schritte.Should().OnlyContain(z => z.Zustand == SchrittZustand.Offen);
    }

    [Fact]
    public async Task ZweiterKlickWaehrendDesLaufs_RichtetNichtNochmalEin()
    {
        var weiter = new TaskCompletionSource();
        _einrichtung.Ablauf = (_, _) => weiter.Task;
        var vm = Begonnen(new DatenbankVerbindung());

        var erster = vm.EinrichtenAsync();
        var zweiter = vm.EinrichtenAsync();
        vm.Ansicht.Should().Be(EinrichtungsAnsicht.Einrichtung);
        weiter.SetResult();

        (await erster).Should().BeTrue();
        zweiter.Should().BeSameAs(erster);
        _einrichtung.Aufrufe.Should().Be(1);
    }

    [Fact]
    public async Task Abbrechen_BrichtDenLaufAbUndWartetDarauf()
    {
        var beendet = false;
        var gestartet = new TaskCompletionSource();
        _einrichtung.Ablauf = async (_, ct) =>
        {
            gestartet.SetResult();
            try
            {
                await Task.Delay(Timeout.Infinite, ct);
            }
            finally
            {
                beendet = true;
            }
        };
        var vm = Begonnen(new DatenbankVerbindung());
        var lauf = vm.EinrichtenAsync();
        // Sonst könnte das Abbrechen dem Start auf dem Hintergrund-Thread zuvorkommen
        await gestartet.Task;

        await vm.AbbrechenAsync();

        (await lauf).Should().BeFalse();
        beendet.Should().BeTrue();
        vm.Ansicht.Should().NotBe(EinrichtungsAnsicht.Fehler, "Abbrechen ist kein Fehler");
    }

    [Fact]
    public async Task Abbrechen_OhneLauf_TutNichts()
    {
        var vm = Begonnen(new DatenbankVerbindung());

        await vm.AbbrechenAsync();

        vm.Ansicht.Should().Be(EinrichtungsAnsicht.Auswahl);
    }

    private EinrichtungViewModel Begonnen(DatenbankVerbindung gespeichert)
    {
        var vm = new EinrichtungViewModel(_einrichtung, NullLogger<EinrichtungViewModel>.Instance);
        vm.Beginnen(gespeichert, "Ursache");
        return vm;
    }

    /// <summary>Der Fortschritt geht an den Kontext der Oberfläche; hier läuft er sofort, damit die Reihenfolge wie dort
    /// feststeht.</summary>
#pragma warning disable RCS1229 // Der Kontext zählt nur beim Start; nach einem await liefe finally auf einem anderen Thread
    private static Task<bool> MitSofortKontext(Func<Task<bool>> aktion)
    {
        var vorher = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new SofortKontext());
        try
        {
            return aktion();
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(vorher);
        }
    }
#pragma warning restore RCS1229

    private sealed class SofortKontext : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object? state) => d(state);
    }
}
