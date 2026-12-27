using FluentAssertions;
using Fussballturnierverwaltung.Application.Zugaenge;

namespace Fussballturnierverwaltung.Tests.Zugaenge;

/// <summary>#658 K4: Das Durchprobieren von PINs wird je Quelle und insgesamt gebremst.</summary>
public class FehlversuchssperreTests
{
    private readonly StellbareZeit _zeit = new();
    private readonly Fehlversuchssperre _sperre;

    public FehlversuchssperreTests() => _sperre = new(_zeit);

    private int Erlaubt(string quelle, int versuche) => Enumerable.Range(0, versuche).Count(_ => _sperre.VersuchBeginnen(quelle));

    [Fact]
    public void NachFuenfFehlversuchen_WartetNurDieseQuelle_BisDerZeitraumVorbeiIst()
    {
        Erlaubt("a", 10).Should().Be(Fehlversuchssperre.MAX_JE_QUELLE);
        Erlaubt("b", 1).Should().Be(1);

        _zeit.Weiter(Fehlversuchssperre.ZEITRAUM);
        Erlaubt("a", 1).Should().Be(1);
    }

    [Fact]
    public void Erfolg_LoeschtDieFehlversuche()
    {
        Erlaubt("a", 4);
        _sperre.Erfolg("a");

        Erlaubt("a", 10).Should().Be(Fehlversuchssperre.MAX_JE_QUELLE);
    }

    [Fact]
    public void VieleQuellenZusammen_KommenNichtUeberDieGesamtgrenze()
    {
        Enumerable.Range(0, 100).Sum(i => Erlaubt($"q{i}", 1)).Should().Be(Fehlversuchssperre.MAX_GESAMT);
    }

    [Fact]
    public void GleichzeitigeVersuche_KommenNichtAnDerSperreVorbei()
    {
        int erlaubt = 0;
        Parallel.For(0, 200, _ => { if (_sperre.VersuchBeginnen("a")) Interlocked.Increment(ref erlaubt); });

        erlaubt.Should().Be(Fehlversuchssperre.MAX_JE_QUELLE);
    }
}
