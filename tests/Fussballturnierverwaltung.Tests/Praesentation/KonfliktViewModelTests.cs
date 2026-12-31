using FluentAssertions;
using Fussballturnierverwaltung.Application.Konflikte;
using Fussballturnierverwaltung.Domain.Entitaeten;
using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;
using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Wortlaut und Knöpfe der Konfliktmeldung (#656, K2, K4).</summary>
public sealed class KonfliktViewModelTests
{
    private static readonly DateTime _heute = DateTime.Today.AddHours(14).AddMinutes(32);
    private static readonly Spielstand _stand = new(1, 2, 3, null);

    public static TheoryData<Konflikt, string> Texte => new()
    {
        { new(Konfliktgegenstand.Ergebnis) { VonNummer = 7, Am = _heute.ToUniversalTime(), Stand = "2:1" },
            "Anna hat um 14:32 bereits 2:1 eingetragen." },
        { new(Konfliktgegenstand.Ergebnis) { VonNummer = 7, Am = new DateTime(2026, 3, 5, 14, 32, 0, DateTimeKind.Local).ToUniversalTime(), Stand = "2:1" },
            "Anna hat am 05.03.2026 um 14:32 bereits 2:1 eingetragen." },
        { new(Konfliktgegenstand.Ergebnis) { VonNummer = 99, Am = _heute.ToUniversalTime(), Stand = "2:1" },
            "Anonymisiert #99 hat um 14:32 bereits 2:1 eingetragen." },
        { new(Konfliktgegenstand.Ergebnis) { Stand = "2:1" }, "Inzwischen ist 2:1 eingetragen." },
        { new(Konfliktgegenstand.Ergebnis, Geloescht: true), "Das Ergebnis wurde inzwischen gelöscht." },
        { new(Konfliktgegenstand.Spiel) { Stand = "SV Nord – FC West" }, "Die Paarung hat sich inzwischen geändert: SV Nord – FC West." },
        { new(Konfliktgegenstand.Spiel, Geloescht: true), "Das Spiel gibt es nicht mehr." },
        { new(Konfliktgegenstand.Turnier) { VonNummer = ProtokollierteEntitaet.ADMINISTRATOR_NUMMER, Am = _heute.ToUniversalTime() },
            "Administrator hat dieses Turnier um 14:32 geändert." },
        { new(Konfliktgegenstand.Turnier), "Dieses Turnier wurde inzwischen geändert." },
        { new(Konfliktgegenstand.Auslosung) { VonNummer = 7, Am = _heute.ToUniversalTime() }, "Anna hat diese Auslosung um 14:32 geändert." },
        { new(Konfliktgegenstand.Auslosung, Geloescht: true), "Diese Auslosung wurde inzwischen gelöscht." },
    };

    [Theory]
    [MemberData(nameof(Texte), DisableDiscoveryEnumeration = true)]
    public async Task Meldung_nennt_Person_Zeit_und_Stand(Konflikt konflikt, string erwartet)
    {
        using var umgebung = new ViewModelUmgebung();
        umgebung.Vorbereiten(ctx => ctx.Add(new Benutzerkonto { Id = 7, Name = "Anna" }));
        var meldung = umgebung.Erzeugen<KonfliktViewModel>();

        await meldung.ZeigenAsync(konflikt, "Folge.");

        meldung.Text.Should().Be($"{erwartet} Folge.");
        meldung.IstOffen.Should().BeTrue();
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public async Task Trotzdem_speichern_nur_wo_es_erlaubt_ist_und_einen_Stand_gibt(bool eingerichtet, bool mitStand, bool erwartet)
    {
        using var umgebung = new ViewModelUmgebung();
        var meldung = umgebung.Erzeugen<KonfliktViewModel>();
        Spielstand? uebergeben = null;
        meldung.Einrichten(() => Task.CompletedTask, eingerichtet ? s => { uebergeben = s; return Task.CompletedTask; } : null);

        await meldung.ZeigenAsync(new(Konfliktgegenstand.Ergebnis) { Stand = "2:1", Aktuell = mitStand ? _stand : null }, "");

        meldung.KannTrotzdemSpeichern.Should().Be(erwartet);
        meldung.TrotzdemSpeichernBefehl.CanExecute(null).Should().Be(erwartet);
        if (!erwartet) return;
        await meldung.TrotzdemSpeichernBefehl.ExecuteAsync(null);
        uebergeben.Should().Be(_stand);

        meldung.Schliessen();
        meldung.TrotzdemSpeichernBefehl.CanExecute(null).Should().BeFalse();
    }
}
