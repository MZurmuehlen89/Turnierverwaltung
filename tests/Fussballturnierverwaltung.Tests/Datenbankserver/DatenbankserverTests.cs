using FluentAssertions;
using Fussballturnierverwaltung.Application.Einstellungen;
using Fussballturnierverwaltung.Infrastructure.Datenbankserver;
using Fussballturnierverwaltung.Infrastructure.Erweiterungen;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Wartung;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Datenbankserver;

/// <summary>Was am eigenen Datenbankserver (#52) ohne PostgreSQL prüfbar ist: Ablage, Programmsuche, Portwahl und das
/// Kennzeichen an der gespeicherten Verbindung.</summary>
public sealed class DatenbankserverTests : IDisposable
{
    private readonly string _ordner = Directory.CreateDirectory(
        Path.Combine(Path.GetTempPath(), $"tv_servertest_{Guid.NewGuid():N}")).FullName;

    // ── Ablage und Programme ───────────────────────

    [Fact]
    public void Ablage_LiegtUnterDenLokalenAnwendungsdatenBzwUnterDemUmgelenktenDatenpfad()
    {
        var lokal = Path.Combine(_ordner, "Local");
        var lauf = Path.Combine(_ordner, "Lauf");

        Datenpfade.DatenbankserverErmitteln(null, lokal)
            .Should().Be(Path.Combine(lokal, "Turnierverwaltung", "datenbankserver"));
        Datenpfade.DatenbankserverErmitteln(lauf, lokal).Should().Be(Path.Combine(lauf, "datenbankserver"));
    }

    [Fact]
    public void Programme_NebenDerAppGehenVorDerKonfiguration()
    {
        var nebenDerApp = MitPgCtl("app");
        var konfiguriert = MitPgCtl("konfiguriert");
        var leer = Directory.CreateDirectory(Path.Combine(_ordner, "leer")).FullName;

        DatenbankserverProgramme.Finden(nebenDerApp, konfiguriert).Should().Be(nebenDerApp);
        DatenbankserverProgramme.Finden(leer, konfiguriert).Should().Be(konfiguriert);
        DatenbankserverProgramme.Finden(leer, null).Should().BeNull();
        DatenbankserverProgramme.Finden(leer, leer).Should().BeNull();
    }

    [Fact]
    public void Werkzeugsuche_EigenerProgrammordnerZuerstSonstWieBisher()
    {
        string[] installationen = ["installiert"];
        string[] pfad = ["im Pfad"];

        PostgresWerkzeuge.Suchreihenfolge("eigen", installationen, pfad).Should().Equal("eigen", "installiert", "im Pfad");
        PostgresWerkzeuge.Suchreihenfolge(null, installationen, pfad).Should().Equal("installiert", "im Pfad");
    }

    // ── Port ───────────────────────────────────────

    [Theory]
    [InlineData(null, new int[0], 5433)]
    [InlineData(null, new[] { 5433, 5434 }, 5435)]
    [InlineData(5440, new int[0], 5440)]
    [InlineData(5440, new[] { 5440 }, 5433)]
    public void Port_DerGespeicherteSonstDerErsteFreie(int? gespeichert, int[] belegt, int erwartet) =>
        PortSuche.Waehlen(gespeichert, port => !belegt.Contains(port)).Should().Be(erwartet);

    // ── Kennzeichen „eigener Server“ ───────────────

    [Theory]
    [InlineData("localhost", 5433, true)]
    [InlineData(" LOCALHOST ", 5433, true)]
    [InlineData("localhost", 5432, false)]
    [InlineData("anderer-pc", 5433, false)]
    public void Formular_BehaeltDasKennzeichenNurBeimSelbenServer(string server, int port, bool eigen)
    {
        var einstellungen = new EinstellungenService(Path.Combine(_ordner, "einstellungen.json"));
        var einstellung = new Verbindungseinstellung(einstellungen, new ConfigurationBuilder().Build());
        einstellung.Speichern(
            new DatenbankVerbindung { Server = "localhost", Port = 5433, EigenerServer = true }, null);

        // Das Formular kennt das Kennzeichen nicht
        einstellung.Speichern(new DatenbankVerbindungEingabe(server, $"{port}", "db", "nutzer").AlsVerbindung(), null);

        einstellungen.Laden().Datenbank.EigenerServer.Should().Be(eigen);
    }

    [Fact]
    public void Kennzeichen_IstOhneEinrichtungAus() => new DatenbankVerbindung().EigenerServer.Should().BeFalse();

    // ── Registrierung ──────────────────────────────

    [Fact]
    public void Registrierung_LiefertDieEinrichtungMitDemKonfiguriertenProgrammordner()
    {
        var programme = MitPgCtl("registriert");
        var konfiguration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [DatenbankserverProgramme.SCHLUESSEL] = programme })
            .Build();
        using var dienste = new ServiceCollection().AddLogging().AddInfrastruktur(konfiguration).BuildServiceProvider();

        dienste.GetRequiredService<IDatenbankEinrichtung>().IstMoeglich.Should().BeTrue();
    }

    private string MitPgCtl(string name)
    {
        var ordner = Directory.CreateDirectory(Path.Combine(_ordner, name)).FullName;
        File.WriteAllText(Path.Combine(ordner, OperatingSystem.IsWindows() ? "pg_ctl.exe" : "pg_ctl"), "");
        return ordner;
    }

    public void Dispose() => Directory.Delete(_ordner, recursive: true);
}
