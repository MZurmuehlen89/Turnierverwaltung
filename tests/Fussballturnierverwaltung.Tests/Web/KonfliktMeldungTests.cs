using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Konflikte;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Web.Components.Anzeige;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>Die Konfliktmeldung im Web (#656, K15): Ansage, Knöpfe und wohin der Fokus geht.</summary>
public sealed class KonfliktMeldungTests
{
    private const string MELDUNG = "[role='alert']";
    private const string NEU_LADEN = "[data-testid='Test.KonfliktNeuLaden']";
    private const string TROTZDEM = "[data-testid='Test.KonfliktTrotzdem']";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Meldung_wird_angesagt_und_bietet_Trotzdem_speichern_nur_wo_es_geht(bool ueberschreibbar)
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, konflikt, _) = Zeichnen(kontext);
        seite.FindAll(MELDUNG).Should().BeEmpty("ohne Konflikt steht nichts da");

        await seite.InvokeAsync(() => konflikt.ZeigenAsync(Fremd(ueberschreibbar), "Deine Eingabe ist nicht gespeichert."));

        seite.WaitForAssertion(() => seite.Find(MELDUNG).TextContent
            .Should().Contain("Inzwischen ist 2:1 eingetragen. Deine Eingabe ist nicht gespeichert."));
        seite.FindAll(NEU_LADEN).Should().ContainSingle();
        seite.FindAll(TROTZDEM).Should().HaveCount(ueberschreibbar ? 1 : 0);
    }

    [Theory]
    [InlineData(NEU_LADEN, "Neu laden")]
    [InlineData(TROTZDEM, "Trotzdem speichern")]
    public async Task Knopf_setzt_erst_den_Fokus_und_fuehrt_dann_aus(string knopf, string erwartet)
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, konflikt, ablauf) = Zeichnen(kontext);
        await seite.InvokeAsync(() => konflikt.ZeigenAsync(Fremd(true), ""));
        seite.WaitForAssertion(() => seite.Find(knopf));

        await seite.Find(knopf).ClickAsync(new());

        ablauf.Should().Equal("#ziel", erwartet);
        seite.WaitForAssertion(() => seite.FindAll(MELDUNG).Should().BeEmpty());
    }

    private static Konflikt Fremd(bool ueberschreibbar) =>
        new(Konfliktgegenstand.Ergebnis) { Stand = "2:1", Aktuell = ueberschreibbar ? new Spielstand(1, 2, 3, null) : null };

    private static (IRenderedComponent<KonfliktMeldung> Seite, KonfliktViewModel Konflikt, List<string> Ablauf) Zeichnen(BunitContext kontext)
    {
        var konflikt = kontext.Services.GetRequiredService<KonfliktViewModel>();
        List<string> ablauf = [];
        Task Erledigen(string schritt)
        {
            ablauf.AddRange([.. kontext.JSInterop.Invocations["turnierverwaltung.fokusSuchen"]
                .Select(i => ((string[])i.Arguments[0]!).Single()), schritt]);
            konflikt.Schliessen();
            return Task.CompletedTask;
        }
        konflikt.Einrichten(() => Erledigen("Neu laden"), _ => Erledigen("Trotzdem speichern"));
        var seite = kontext.Render<KonfliktMeldung>(p => p
            .Add(s => s.ViewModel, konflikt).Add(s => s.Kennung, "Test")
            .Add(s => s.Fokusziel, "#ziel"));
        return (seite, konflikt, ablauf);
    }
}
