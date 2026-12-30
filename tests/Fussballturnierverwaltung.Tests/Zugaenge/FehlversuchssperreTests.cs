using FluentAssertions;
using Fussballturnierverwaltung.Application.Zugaenge;

namespace Fussballturnierverwaltung.Tests.Zugaenge;

/// <summary>#658 K4: Das Durchprobieren von PINs wird je Quelle und insgesamt gebremst.</summary>
public class FehlversuchssperreTests
{
    private readonly StellbareZeit _zeit = new();
    private readonly Fehlversuchssperre _sperre;

    public FehlversuchssperreTests() => _sperre = new(_zeit);

    private int Erlaubt(string quelle, int versuche) => Enumerable.Range(0, versuche).Count(_ => _sperre.VersuchBeginnen(quelle) is not null);

    [Fact]
    public void NachFuenfFehlversuchen_WartetNurDieseQuelle_BisDerZeitraumVorbeiIst()
    {
        Erlaubt("a", 10).Should().Be(Fehlversuchssperre.MAX_JE_QUELLE);
        Erlaubt("b", 1).Should().Be(1);

        _zeit.Weiter(Fehlversuchssperre.ZEITRAUM);
        Erlaubt("a", 1).Should().Be(1);
    }

    [Fact]
    public void Erfolg_ZaehltNicht_LoeschtAberFruehereFehlversucheNicht()
    {
        for (int i = 0; i < 20; i++) _sperre.Erfolg(_sperre.VersuchBeginnen("a")!);
        Erlaubt("a", 4).Should().Be(4, "Erfolge zählen nicht mit");

        _sperre.Erfolg(_sperre.VersuchBeginnen("a")!);

        Erlaubt("a", 10).Should().Be(1, "sonst leerte eine eigene gültige PIN den Zähler für das Durchprobieren");
    }

    [Fact]
    public void VieleQuellenZusammen_KommenNichtUeberDieGesamtgrenze()
    {
        Enumerable.Range(0, Fehlversuchssperre.MAX_GESAMT + 100).Sum(i => Erlaubt($"q{i}", 1))
            .Should().Be(Fehlversuchssperre.MAX_GESAMT);
    }

    /// <summary>#843 K5: Selbst alle Geräte eines vollen Turniers, jedes bis zu seiner Grenze, sperren die PIN nicht für
    /// das nächste.</summary>
    [Fact]
    public void DreissigGesperrteGeraete_SperrenDiePinNichtFuerAndere()
    {
        for (int i = 0; i < 30; i++) Erlaubt($"q{i}", 20);

        Erlaubt("weiteres", 1).Should().Be(1);
    }

    [Fact]
    public void GleichzeitigeVersuche_KommenNichtAnDerSperreVorbei()
    {
        int erlaubt = 0;
        Parallel.For(0, 200, _ => { if (_sperre.VersuchBeginnen("a") is not null) Interlocked.Increment(ref erlaubt); });

        erlaubt.Should().Be(Fehlversuchssperre.MAX_JE_QUELLE);
    }
}
