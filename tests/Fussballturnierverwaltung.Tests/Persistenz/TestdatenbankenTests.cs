using FluentAssertions;
using Npgsql;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>#787: Die PostgreSQL-Tests lassen keine Datenbanken zurück – weder nach einem abgebrochenen <c>DROP</c>
/// noch nach gescheiterter Anlage oder einem abgebrochenen Testprozess.</summary>
public sealed class TestdatenbankenTests(PostgresDatenbank datenbank) : IClassFixture<PostgresDatenbank>
{
    private static readonly DateTime _jetzt = new(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);

    // ── Namen (ohne PostgreSQL) ────────────────────────

    [Fact]
    public void NeuerName_PasstInEinenBezeichnerUndTraegtDenZeitpunkt()
    {
        var name = Testdatenbanken.NeuerName(Testdatenbanken.UNITTEST, _jetzt);

        name.Should().StartWith("turnierverwaltung_unittest_20261213120000_");
        name.Length.Should().BeLessThanOrEqualTo(63, "PostgreSQL kürzt längere Bezeichner");
    }

    [Theory]
    [InlineData(Testdatenbanken.UNITTEST, 3, true)]
    [InlineData(Testdatenbanken.FREMD, 3, true)]
    [InlineData(Testdatenbanken.UNITTEST, 1, false)]
    [InlineData("tv_wiederherstellung_", 3, false)]
    [InlineData("tv_vor_wiederherstellung_", 3, false)]
    public void IstAlterRest_NurEigeneTestdatenbankenUeberDemRestalter(string praefix, int stundenAlt, bool erwartet) =>
        Testdatenbanken.IstAlterRest(Testdatenbanken.NeuerName(praefix, _jetzt.AddHours(-stundenAlt)), _jetzt)
            .Should().Be(erwartet);

    [Theory]
    [InlineData("turnierverwaltung")]
    [InlineData("turnierverwaltung_spike")]
    [InlineData("turnierverwaltung_unittest_0123456789abcdef0123456789abcdef")]
    [InlineData("tv_fremd_0123456789abcdef0123456789abcdef")]
    public void IstAlterRest_NamenOhneZeitstempelNie(string name) =>
        Testdatenbanken.IstAlterRest(name, _jetzt).Should().BeFalse();

    // ── K1: Löschen wartet über das Zeitlimit hinaus ───

    [Fact]
    public async Task Loeschen_WartetLaengerAlsDasZeitlimitDerVerbindung()
    {
        datenbank.VerfuegbarOderUeberspringen();
        var name = Testdatenbanken.NeuerName(Testdatenbanken.UNITTEST, DateTime.UtcNow);
        await AnlegenAsync(name);
        try
        {
            Task loeschen;
            await using (var sperre = await DatenbankSperre.SetzenAsync(datenbank.Grundverbindung, name))
            {
                loeschen = Testdatenbanken.LoeschenAsync(KurzesZeitlimit(), name);
                await sperre.WartenBisBlockiertAsync("DROP DATABASE");
                await Task.Delay(TimeSpan.FromSeconds(2));
            }

            await loeschen;
            (await Testdatenbanken.GibtEsAsync(datenbank.Grundverbindung, name)).Should().BeFalse();
        }
        finally
        {
            await Testdatenbanken.LoeschenAsync(datenbank.Grundverbindung, name);
        }
    }

    // ── K3: gescheiterte Anlage ────────────────────────

    [Fact]
    public async Task DisposeAsync_NachGescheiterterAnlage_LoeschtDieDatenbank()
    {
        datenbank.VerfuegbarOderUeberspringen();
        var gescheitert = new PostgresDatenbank();
        await AnlegenAsync(gescheitert.Name);
        try
        {
            gescheitert.Verfuegbar.Should().BeFalse("die Initialisierung lief nie durch");

            await gescheitert.DisposeAsync();

            (await Testdatenbanken.GibtEsAsync(datenbank.Grundverbindung, gescheitert.Name)).Should().BeFalse();
        }
        finally
        {
            await Testdatenbanken.LoeschenAsync(datenbank.Grundverbindung, gescheitert.Name);
        }
    }

    // ── K4: Reste abgebrochener Läufe ──────────────────

    [Fact]
    public async Task AlteResteLoeschen_LoeschtNurAlteUnbenutzte()
    {
        datenbank.VerfuegbarOderUeberspringen();
        var jetzt = DateTime.UtcNow;
        var alt = Testdatenbanken.NeuerName(Testdatenbanken.UNITTEST, jetzt.AddHours(-3));
        var altBenutzt = Testdatenbanken.NeuerName(Testdatenbanken.FREMD, jetzt.AddHours(-3));
        var jung = Testdatenbanken.NeuerName(Testdatenbanken.UNITTEST, jetzt.AddMinutes(-10));
        string[] alle = [alt, altBenutzt, jung];
        foreach (var name in alle)
            await AnlegenAsync(name);
        try
        {
            await using (var offen = new NpgsqlConnection(Verbindung(altBenutzt)))
            {
                await offen.OpenAsync();
                await Testdatenbanken.AlteResteLoeschenAsync(datenbank.Grundverbindung, jetzt);
            }

            (await Testdatenbanken.GibtEsAsync(datenbank.Grundverbindung, alt)).Should().BeFalse();
            (await Testdatenbanken.GibtEsAsync(datenbank.Grundverbindung, altBenutzt)).Should().BeTrue("mit ihr ist noch jemand verbunden");
            (await Testdatenbanken.GibtEsAsync(datenbank.Grundverbindung, jung)).Should().BeTrue("ein laufender Test kann sie noch brauchen");
        }
        finally
        {
            foreach (var name in alle)
                await Testdatenbanken.LoeschenAsync(datenbank.Grundverbindung, name);
        }
    }

    // ── Hilfen ─────────────────────────────────────────

    private string KurzesZeitlimit() =>
        new NpgsqlConnectionStringBuilder(datenbank.Grundverbindung) { CommandTimeout = 1 }.ConnectionString;

    private string Verbindung(string name) =>
        new NpgsqlConnectionStringBuilder(datenbank.Grundverbindung) { Database = name, Pooling = false }.ConnectionString;

    private async Task AnlegenAsync(string name)
    {
        await using var verbindung = new NpgsqlConnection(Verbindung("postgres"));
        await verbindung.OpenAsync();
        await using var befehl = new NpgsqlCommand($"CREATE DATABASE \"{name}\"", verbindung);
        await befehl.ExecuteNonQueryAsync();
    }
}
