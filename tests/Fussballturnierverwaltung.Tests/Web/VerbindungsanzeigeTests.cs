using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Web.Components.Shell;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#794 K3: Bei Verbindungsabbruch findet Blazor die Anzeige an ihrer Kennung und öffnet sie modal
/// (turnierverwaltung.js) – der modale Dialog ist die Sperre über der Oberfläche. Den echten Abbruch prüft #796.</summary>
public class VerbindungsanzeigeTests
{
    [Fact]
    public async Task Anzeige_IstDerDialogDenBlazorBeimAbbruchSucht()
    {
        await using var kontext = new BunitContext();

        var anzeige = kontext.Render<Verbindungsanzeige>().Find("#components-reconnect-modal");

        anzeige.TagName.Should().Be("DIALOG");
        anzeige.TextContent.Should().Contain("Verbindung zum Server unterbrochen.");
        anzeige.QuerySelector("#components-seconds-to-next-attempt").Should().NotBeNull("Blazor schreibt dort die Sekunden bis zum nächsten Versuch");
        anzeige.QuerySelector("#components-reconnect-button").Should().NotBeNull();
    }
}
