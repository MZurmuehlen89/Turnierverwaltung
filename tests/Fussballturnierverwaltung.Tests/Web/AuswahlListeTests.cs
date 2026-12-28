using Bunit;
using FluentAssertions;
using Microsoft.AspNetCore.Components.Web;
using Fussballturnierverwaltung.Web.Components.Formular;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#855: Die Tasten rechnen von der zuletzt gewählten Zeile, auch wenn die Seite noch nicht neu gezeichnet hat
/// (Blazor stellt das Zeichnen zurück, solange zu viele Render-Pakete unbestätigt sind). Hier gibt der Test selbst den
/// gewählten Wert an die Liste zurück – oder lässt es, solange „noch nicht gezeichnet“ ist.</summary>
public class AuswahlListeTests
{
    private const string LISTE = "[data-testid='Test.Liste']";

    private static readonly string[] _eintraege = ["A", "B", "C", "D"];

    [Theory]
    [InlineData("A", "ArrowDown", "B", "C")]
    [InlineData("D", "ArrowUp", "C", "B")]
    public async Task ZweiPfeiltasten_OhneNeuesZeichnenDerSeite_GehenZweiZeilenWeit(
        string start, string taste, string erste, string zweite)
    {
        await using var kontext = Kontext();
        var (liste, gemeldet, _) = Rendern(kontext, start);

        await TasteAsync(liste, taste);
        await TasteAsync(liste, taste);

        gemeldet.Should().Equal(erste, zweite);
    }

    [Fact]
    public async Task Eingabetaste_OhneNeuesZeichnenDerSeite_AktiviertDieZuletztGewaehlteZeile()
    {
        await using var kontext = Kontext();
        var (liste, _, aktiviert) = Rendern(kontext, "A");

        await TasteAsync(liste, "ArrowDown");
        await TasteAsync(liste, "ArrowDown");
        await TasteAsync(liste, "Enter");

        aktiviert.Should().Equal("C");
    }

    [Fact]
    public async Task AbgelehnterWechsel_NaechsteTasteRechnetVonDerWeiterGewaehltenZeile()
    {
        await using var kontext = Kontext();
        var (liste, gemeldet, _) = Rendern(kontext, "A");

        await TasteAsync(liste, "ArrowDown");
        liste.Render(p => p.Add(l => l.Ausgewaehlt, "A")); // die Seite zeichnet: Es bleibt bei „A“
        await TasteAsync(liste, "ArrowDown");

        gemeldet.Should().Equal("B", "B");
    }

    private static BunitContext Kontext()
    {
        var kontext = new BunitContext();
        kontext.JSInterop.Mode = JSRuntimeMode.Loose; // die gewählte Zeile ins Sichtfeld holen
        return kontext;
    }

    private static (IRenderedComponent<AuswahlListe<string>> Liste, List<string?> Gemeldet, List<string?> Aktiviert) Rendern(
        BunitContext kontext, string ausgewaehlt)
    {
        var gemeldet = new List<string?>();
        var aktiviert = new List<string?>();
        var liste = kontext.Render<AuswahlListe<string>>(p => p
            .Add(l => l.Kennung, "Test.Liste")
            .Add(l => l.Bezeichnung, "Test")
            .Add(l => l.Eintraege, _eintraege)
            .Add(l => l.EintragVorlage, e => b => b.AddContent(0, e))
            .Add(l => l.Ausgewaehlt, ausgewaehlt)
            .Add(l => l.AusgewaehltChanged, e => gemeldet.Add(e))
            .Add(l => l.Aktiviert, e => aktiviert.Add(e)));
        return (liste, gemeldet, aktiviert);
    }

    private static Task TasteAsync(IRenderedComponent<AuswahlListe<string>> liste, string taste) =>
        liste.AusloesenAsync(LISTE, e => e.KeyDown(new KeyboardEventArgs { Key = taste }));
}
