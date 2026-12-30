using FluentAssertions;
using Fussballturnierverwaltung.Web.Sitzung;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#843 K6: höchstens eine Datei-Übertragung je Sitzung zur selben Zeit.</summary>
public class DateiUebertragungTests
{
    private readonly DateiUebertragung _uebertragung = new();

    [Fact]
    public async Task WaehrendEineLaeuft_FindetKeineZweiteStatt()
    {
        var erste = new TaskCompletionSource();
        var laufend = _uebertragung.AusfuehrenAsync(() => erste.Task);
        var zweiteLief = false;

        (await _uebertragung.AusfuehrenAsync(() => { zweiteLief = true; return Task.CompletedTask; })).Should().BeFalse();

        zweiteLief.Should().BeFalse();
        erste.SetResult();
        (await laufend).Should().BeTrue();
        (await _uebertragung.AusfuehrenAsync(() => Task.CompletedTask)).Should().BeTrue();
    }

    [Fact]
    public async Task NachEinerGescheitertenIstDerWegFrei()
    {
        await _uebertragung.Invoking(u => u.AusfuehrenAsync(() => throw new IOException("abgebrochen")))
            .Should().ThrowAsync<IOException>();

        (await _uebertragung.AusfuehrenAsync(() => Task.CompletedTask)).Should().BeTrue();
    }
}
