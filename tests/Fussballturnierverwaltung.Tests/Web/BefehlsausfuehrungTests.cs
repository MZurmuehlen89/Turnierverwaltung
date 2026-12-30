using CommunityToolkit.Mvvm.Input;
using FluentAssertions;
using Fussballturnierverwaltung.Web.Components.Shell;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#794: Ein fehlgeschlagener Befehl der Shell beendet nicht die Sitzung, sondern steht als Meldung über der
/// Seite; das Laden einer Seite lässt sich wiederholen.</summary>
public class BefehlsausfuehrungTests
{
    private readonly Befehlsausfuehrung _ausfuehrung = new(NullLogger.Instance);

    [Fact]
    public async Task Fehler_WirdZurMeldung()
    {
        var gemeldet = 0;
        _ausfuehrung.Geaendert += () => gemeldet++;

        await _ausfuehrung.AusfuehrenAsync(new AsyncRelayCommand(() => throw new InvalidOperationException("Datenbank weg")), "Regelwerke");

        _ausfuehrung.Meldung!.Text.Should().StartWith("„Regelwerke“ ist fehlgeschlagen.")
            .And.NotContain("Datenbank weg", "Technisches bleibt im Log (#843 K10)");
        _ausfuehrung.Meldung.Wiederholen.Should().BeNull();
        gemeldet.Should().Be(1);
    }

    [Fact]
    public async Task Wiederholbar_ErneutLadenFuehrtDenBefehlAusUndRaeumtDieMeldungWeg()
    {
        var versuche = 0;
        var befehl = new AsyncRelayCommand(() => ++versuche == 1 ? throw new InvalidOperationException("weg") : Task.CompletedTask);
        await _ausfuehrung.AusfuehrenAsync(befehl, "Regelwerke", wiederholbar: true);

        await _ausfuehrung.Meldung!.Wiederholen!();

        versuche.Should().Be(2);
        _ausfuehrung.Meldung.Should().BeNull();
    }

    [Fact]
    public async Task NichtAusfuehrbar_TutNichts()
    {
        var ausgefuehrt = false;

        await _ausfuehrung.AusfuehrenAsync(new RelayCommand(() => ausgefuehrt = true, () => false), "Löschen");

        ausgefuehrt.Should().BeFalse();
    }
}
