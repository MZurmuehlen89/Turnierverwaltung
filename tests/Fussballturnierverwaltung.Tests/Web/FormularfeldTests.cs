using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Abstraktionen;
using Fussballturnierverwaltung.Web.Components.Formular;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#794 K10: Ein Feldfehler setzt <c>aria-invalid</c> und ist über <c>aria-describedby</c> mit dem Feld
/// verknüpft; ohne Fehler trägt das Feld keins von beiden.</summary>
public class FormularfeldTests
{
    [Fact]
    public async Task Textfeld_MitFehler_IstUngueltigUndVerweistAufDenText()
    {
        await using var kontext = new BunitContext();
        IReadOnlyList<Feldfehler> fehler = [new("Regelwerk-Name darf nicht leer sein.", "Name"), new("Anderes Feld.", "Beschreibung")];

        var feld = kontext.Render<TextFeld>(p => p
            .Add(f => f.Bezeichnung, "Name").Add(f => f.Kennung, "Regelwerke.Name").Add(f => f.Feld, "Name").Add(f => f.Fehler, fehler));

        var eingabe = feld.Find("[data-testid='Regelwerke.Name']");
        eingabe.GetAttribute("aria-invalid").Should().Be("true");
        feld.Find("#" + eingabe.GetAttribute("aria-describedby")).TextContent.Should().Be("Regelwerk-Name darf nicht leer sein.");
        feld.Find("label").GetAttribute("for").Should().Be(eingabe.Id);
    }

    [Fact]
    public async Task Textfeld_OhneEigenenFehler_TraegtKeineFehlerattribute()
    {
        await using var kontext = new BunitContext();
        IReadOnlyList<Feldfehler> fehler = [new("Anderes Feld.", "Beschreibung")];

        var feld = kontext.Render<TextFeld>(p => p
            .Add(f => f.Bezeichnung, "Name").Add(f => f.Kennung, "Regelwerke.Name").Add(f => f.Feld, "Name").Add(f => f.Fehler, fehler));

        var eingabe = feld.Find("input");
        eingabe.HasAttribute("aria-invalid").Should().BeFalse();
        eingabe.HasAttribute("aria-describedby").Should().BeFalse();
        feld.FindAll(".feld-fehler").Should().BeEmpty();
    }

    [Fact]
    public async Task Zahlfeld_MitFehler_IstUngueltig_UnvollstaendigeEingabeAendertNichts()
    {
        await using var kontext = new BunitContext();
        var gemeldet = new List<int>();
        IReadOnlyList<Feldfehler> fehler = [new("Punktwerte dürfen nicht negativ sein.", "PunkteFuerSieg")];
        var feld = kontext.Render<ZahlFeld>(p => p
            .Add(f => f.Bezeichnung, "Sieg").Add(f => f.Kennung, "Regelwerke.PunkteSieg").Add(f => f.Wert, -1)
            .Add(f => f.WertChanged, gemeldet.Add).Add(f => f.Feld, "PunkteFuerSieg").Add(f => f.Fehler, fehler));
        var eingabe = feld.Find("input");

        eingabe.Input("");
        eingabe.Input("-");
        eingabe.Input("3");

        gemeldet.Should().Equal(3);
        feld.Find("#" + eingabe.GetAttribute("aria-describedby")).TextContent.Should().Be("Punktwerte dürfen nicht negativ sein.");
    }

    [Fact]
    public async Task Zahlfeld_GeleertUndNeuGetippt_SpringtNichtZurueck_UnvollstaendigWirdBeimVerlassenZurueckgesetzt()
    {
        await using var kontext = new BunitContext();
        var wert = 3;
        var feld = kontext.Render<ZahlFeld>(p => p
            .Add(f => f.Bezeichnung, "Sieg").Add(f => f.Kennung, "Regelwerke.PunkteSieg").Add(f => f.Wert, wert)
            .Add(f => f.WertChanged, (int neu) => wert = neu));

        feld.Find("input").Input("");
        feld.Find("input").GetAttribute("value").Should().Be("", "das geleerte Feld bleibt leer, bis getippt wird");
        feld.Find("input").Input("2");
        feld.Render(p => p.Add(f => f.Wert, wert));
        feld.Find("input").GetAttribute("value").Should().Be("2");

        feld.Find("input").Input("");
        feld.Find("input").Change("");
        feld.Find("input").GetAttribute("value").Should().Be("2", "beim Verlassen zeigt das Feld wieder den Wert");
        wert.Should().Be(2);
    }
}
