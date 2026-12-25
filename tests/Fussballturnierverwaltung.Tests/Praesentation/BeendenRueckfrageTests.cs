using FluentAssertions;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Tests.Webzugang;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Die Rückfrage beim Beenden (#52, K7): wann sie kommt und was sie nennt.</summary>
public sealed class BeendenRueckfrageTests : IDisposable
{
    private readonly WebZugangUmgebung _web = new();
    private readonly DialogAttrappe _dialog = new();
    private readonly BeendenRueckfrage _rueckfrage;

    public BeendenRueckfrageTests() => _rueckfrage = new BeendenRueckfrage(_dialog, _web.Zugang);

    public void Dispose() => _web.Dispose();

    [Theory]
    [InlineData(false, false, null)]
    [InlineData(true, false, BeendenRueckfrage.WEB_ZUGANG)]
    [InlineData(false, true, BeendenRueckfrage.UNGESPEICHERT)]
    [InlineData(true, true, BeendenRueckfrage.WEB_ZUGANG + "\n\n" + BeendenRueckfrage.UNGESPEICHERT)]
    public void Text_NenntAlleGruendeInEinerFrage(bool webZugang, bool ungespeichert, string? text)
    {
        BeendenRueckfrage.Text(webZugang, ungespeichert).Should().Be(text);
    }

    [Fact]
    public async Task OhneGrund_DarfOhneDialogBeendetWerden()
    {
        _rueckfrage.IstNoetig(ungespeichert: false).Should().BeFalse();

        (await _rueckfrage.ErlaubtAsync(ungespeichert: false)).Should().BeTrue();

        _dialog.Bestaetigungen.Should().BeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MitWebZugang_EntscheidetDieAntwort(bool antwort)
    {
        await _web.Zugang.EinschaltenAsync();
        _dialog.BestaetigenAntwort = antwort;

        var erlaubt = await _rueckfrage.ErlaubtAsync(ungespeichert: false);

        erlaubt.Should().Be(antwort);
        _dialog.Bestaetigungen.Should().ContainSingle()
            .Which.Nachricht.Should().Be(BeendenRueckfrage.WEB_ZUGANG);
        _dialog.LetzterKnopf.Should().Be("Trotzdem beenden");
        _web.Server.Laeuft.Should().BeTrue("die Frage allein beendet nichts");
    }

    [Fact]
    public async Task ZweitesSchliessenBeiOffenerFrage_FragtNichtErneut()
    {
        _dialog.OffeneBestaetigung = new TaskCompletionSource<bool>();
        var erste = _rueckfrage.ErlaubtAsync(ungespeichert: true);

        (await _rueckfrage.ErlaubtAsync(ungespeichert: true)).Should().BeFalse();
        _dialog.Bestaetigungen.Should().ContainSingle();

        _dialog.OffeneBestaetigung.SetResult(true);
        (await erste).Should().BeTrue();

        // Danach wird wieder gefragt
        _dialog.OffeneBestaetigung = null;
        await _rueckfrage.ErlaubtAsync(ungespeichert: true);
        _dialog.Bestaetigungen.Should().HaveCount(2);
    }
}
