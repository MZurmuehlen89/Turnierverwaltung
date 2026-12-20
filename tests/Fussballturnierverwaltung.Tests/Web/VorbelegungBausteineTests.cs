using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Web.Components.Formular;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>Bausteine, die die Vorbelegung braucht (#800): Aktivieren und Ziehen aus einer Auswahlliste, ein
/// gemeinsamer Sperrgrund der Reiter.</summary>
public class VorbelegungBausteineTests
{
    private static readonly IReadOnlyList<string> _eintraege = ["A", "B"];
    private static readonly RenderFragment<string> _vorlage = e => b => b.AddContent(0, e);

    private static IRenderedComponent<AuswahlListe<string>> Liste(
        BunitContext kontext, Action<ComponentParameterCollectionBuilder<AuswahlListe<string>>>? mehr = null) =>
        kontext.Render<AuswahlListe<string>>(p =>
        {
            p.Add(l => l.Kennung, "X").Add(l => l.Bezeichnung, "X").Add(l => l.Eintraege, _eintraege)
                .Add(l => l.EintragVorlage, _vorlage).Add(l => l.Ausgewaehlt, "B");
            mehr?.Invoke(p);
        });

    [Fact]
    public async Task AuswahlListe_DoppelklickUndEingabetaste_Aktivieren()
    {
        await using var kontext = new BunitContext();
        kontext.JSInterop.Mode = JSRuntimeMode.Loose;
        List<string> aktiviert = [];
        var liste = Liste(kontext, p => p.Add(l => l.Aktiviert, aktiviert.Add));

        await liste.AusloesenAsync(() => liste.FindAll("[role='option']")[0], e => e.DoubleClick());
        await liste.AusloesenAsync("[role='listbox']", e => e.KeyDown(new KeyboardEventArgs { Key = "Enter" }));

        aktiviert.Should().Equal("A", "B");
    }

    [Fact]
    public async Task AuswahlListe_MitZiehen_MeldetBeginnUndEnde()
    {
        await using var kontext = new BunitContext();
        kontext.JSInterop.Mode = JSRuntimeMode.Loose;
        List<string> ablauf = [];
        var liste = Liste(kontext, p => p
            .Add(l => l.ZiehenBeginnt, ablauf.Add).Add(l => l.ZiehenEndet, () => ablauf.Add("Ende")));
        var zeile = liste.FindAll("[role='option']")[1];
        zeile.GetAttribute("draggable").Should().Be("true");
        zeile.HasAttribute("data-ziehbar").Should().BeTrue();

        await liste.AusloesenAsync(() => liste.FindAll("[role='option']")[1], e => e.DragStart());
        await liste.AusloesenAsync(() => liste.FindAll("[role='option']")[1], e => e.DragEnd());

        ablauf.Should().Equal("B", "Ende");
    }

    [Fact]
    public async Task AuswahlListe_OhneDieNeuenParameter_BleibtOhneZiehen()
    {
        await using var kontext = new BunitContext();
        kontext.JSInterop.Mode = JSRuntimeMode.Loose;

        var zeile = Liste(kontext).Find("[role='option']");

        zeile.HasAttribute("draggable").Should().BeFalse();
        zeile.HasAttribute("data-ziehbar").Should().BeFalse();
    }

    [Fact]
    public async Task Reiter_GleicherSperrgrund_StehtEinmal_AlleVerweisenDarauf()
    {
        await using var kontext = new BunitContext();
        kontext.JSInterop.Mode = JSRuntimeMode.Loose;

        var reiter = kontext.Render<Reiter>(p => p
            .Add(r => r.Kennung, "Turniere.Reiter").Add(r => r.Bezeichnung, "Turnier")
            .Add(r => r.Titel, ["Kopf", "Runden", "Vorbelegung"])
            .Add(r => r.Sperrgruende, [null, "Erst speichern.", "Erst speichern."]));

        reiter.FindAll(".nebentext").Should().ContainSingle();
        var tabs = reiter.FindAll("[role='tab']");
        tabs[2].GetAttribute("aria-describedby").Should().Be(tabs[1].GetAttribute("aria-describedby"));
        reiter.Find("#" + tabs[2].GetAttribute("aria-describedby")).TextContent.Should().Be("Erst speichern.");
    }
}
