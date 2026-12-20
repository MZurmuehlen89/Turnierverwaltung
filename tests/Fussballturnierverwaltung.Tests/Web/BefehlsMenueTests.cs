using AngleSharp.Html.Dom;
using Bunit;
using Bunit.Rendering;
using CommunityToolkit.Mvvm.Input;
using FluentAssertions;
using Fussballturnierverwaltung.Praesentation.Ribbon;
using Fussballturnierverwaltung.Web.Components.Shell;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging.Abstractions;
using MudBlazor;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#794: Flyouts der Befehlsleiste – Unteraktionen werden ausgeführt, ein gesperrter Punkt nennt seinen Grund,
/// Umschalter derselben Exklusivgruppe schließen sich aus.</summary>
public class BefehlsMenueTests
{
    [Fact]
    public async Task Unteraktion_WirdAusgefuehrt_GesperrteNenntDenGrund()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var ausgefuehrt = false;
        var aktion = new RibbonAktion
        {
            Header = "Simulieren",
            AutomationId = "Befehlsleiste.Simulieren",
            Unteraktionen =
            [
                new RibbonUnteraktion("Gewählte Runde", new RelayCommand(() => ausgefuehrt = true), AutomationId: "Befehlsleiste.Runde"),
                new RibbonUnteraktion("Markierte Spiele", new RelayCommand(() => { }), SperrHinweis: "keine markiert",
                    AutomationId: "Befehlsleiste.Markierte"),
            ],
        };
        var menue = Rendern(kontext, b => { b.OpenComponent<AktionsMenue>(0); b.AddAttribute(1, nameof(AktionsMenue.Aktion), aktion); b.CloseComponent(); });

        await menue.AusloesenAsync("button", e => e.Click());

        menue.WaitForElement("[data-testid='Befehlsleiste.Markierte']").TextContent.Should().Contain("Markierte Spiele (keine markiert)");
        // Abwarten: MudMenuItem ruft OnClick asynchron auf, das synchrone Click() kehrt vorher zurück (wackelte unter Last)
        await menue.InvokeAsync(() => menue.Find("[data-testid='Befehlsleiste.Runde']").ClickAsync(new()));
        ausgefuehrt.Should().BeTrue();
    }

    [Fact]
    public async Task Umschalter_DerselbenExklusivgruppe_SchliessenSichAus()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var gesetzt = new List<string>();
        var aktion = new RibbonAktion
        {
            Header = "Auslosungs-Regeln",
            ToggleUnterpunkte =
            [
                new RibbonToggleAktion("Topf A", true, w => gesetzt.Add($"A={w}"), ExklusivGruppe: "Topf", AutomationId: "Regel.A"),
                new RibbonToggleAktion("Topf B", false, w => gesetzt.Add($"B={w}"), Beschreibung: "Erklärung B", ExklusivGruppe: "Topf",
                    AutomationId: "Regel.B"),
            ],
        };
        var menue = Rendern(kontext, b => { b.OpenComponent<UmschalterMenue>(0); b.AddAttribute(1, nameof(UmschalterMenue.Aktion), aktion); b.CloseComponent(); });
        await menue.AusloesenAsync("button", e => e.Click());

        await menue.AusloesenAsync(Haken("Regel.B"), e => e.Change(true));

        gesetzt.Should().Equal("B=True");
        ((IHtmlInputElement)menue.Find(Haken("Regel.A"))).IsChecked.Should().BeFalse();
        ((IHtmlInputElement)menue.Find(Haken("Regel.B"))).IsChecked.Should().BeTrue();
        menue.Markup.Should().Contain("Erklärung B");
    }

    private static string Haken(string kennung) => $"[data-testid='{kennung}'] input, input[data-testid='{kennung}']";

    private static IRenderedComponent<ContainerFragment> Rendern(BunitContext kontext, RenderFragment inhalt) =>
        kontext.Render(b =>
        {
            b.OpenComponent<MudPopoverProvider>(0);
            b.CloseComponent();
            b.OpenComponent<CascadingValue<Befehlsausfuehrung>>(1);
            b.AddAttribute(2, "Value", new Befehlsausfuehrung(NullLogger.Instance));
            b.AddAttribute(3, "ChildContent", inhalt);
            b.CloseComponent();
        });
}
