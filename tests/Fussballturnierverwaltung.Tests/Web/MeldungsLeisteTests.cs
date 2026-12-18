using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Abstraktionen;
using Fussballturnierverwaltung.Web.Components.Formular;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#799 K4: Die Meldungsleiste zählt, klappt bei Speicherfehlern von selbst auf und springt ins Feld – auch in
/// einen zugeklappten Bereich und bei gleich lautenden Meldungen ins richtige.</summary>
public class MeldungsLeisteTests
{
    private const string KOPF = "[data-testid='Turnierkopf.Meldungen']";
    private const string EINTRAG = "[data-testid='Turnierkopf.Fehler']";
    private const string SPRUNG = "turnierverwaltung.fokussierenWennSichtbar";

    private static readonly Feldfehler Name = new("Bitte einen Namen eingeben.", "Name");

    [Fact]
    public async Task OhneMeldungen_GibtEsKeineLeiste()
    {
        await using var kontext = new BunitContext();

        var leiste = kontext.Render<MeldungsLeiste>(p => p.Add(l => l.Kennung, "Turnierkopf"));

        leiste.Markup.Trim().Should().BeEmpty();
    }

    [Fact]
    public async Task LiveMeldungen_ZaehlenUndKlappenErstPerKlickAuf()
    {
        await using var kontext = new BunitContext();
        var leiste = kontext.Render<MeldungsLeiste>(p => p.Add(l => l.Kennung, "Turnierkopf").Add(l => l.Fehler, [Name]));

        leiste.Find(KOPF).TextContent.Should().Contain("1 Fehler");
        leiste.Find(KOPF).GetAttribute("aria-expanded").Should().Be("false");
        leiste.FindAll(EINTRAG).Should().BeEmpty();

        leiste.Find(KOPF).Click();

        leiste.Find(EINTRAG).TextContent.Should().Contain("Bitte einen Namen eingeben.");
    }

    [Fact]
    public async Task EinSpeicherfehler_KlapptDieListeVonSelbstAuf()
    {
        await using var kontext = new BunitContext();
        var leiste = kontext.Render<MeldungsLeiste>(p => p.Add(l => l.Kennung, "Turnierkopf"));

        leiste.Render(p => p.Add(l => l.Fehlermeldung, "Speichern fehlgeschlagen."));

        leiste.Find(KOPF).GetAttribute("aria-expanded").Should().Be("true");
        leiste.Find("[data-testid='Turnierkopf.Fehlermeldung']").TextContent.Should().Be("Speichern fehlgeschlagen.");
    }

    [Fact]
    public async Task Sprung_OeffnetDenZugeklapptenBereichUndFokussiertDasFeld()
    {
        await using var kontext = new BunitContext();
        var sprungAufruf = kontext.JSInterop.SetupVoid(SPRUNG, _ => true).SetVoidResult();
        var offen = false;
        var seite = kontext.Render(Formular(b =>
        {
            b.OpenComponent<Klappbereich>(0);
            b.AddAttribute(1, nameof(Klappbereich.Kennung), "Turnierkopf.Quoten");
            b.AddAttribute(2, nameof(Klappbereich.Titel), "Quoten");
            b.AddAttribute(3, nameof(Klappbereich.ImDom), true);
            b.AddAttribute(4, nameof(Klappbereich.OffenChanged), EventCallback.Factory.Create<bool>(this, o => offen = o));
            b.AddAttribute(5, nameof(Klappbereich.ChildContent), (RenderFragment)(i => Feld(i, "Turnierkopf.Name", [Name])));
            b.CloseComponent();
        }, [Name]));

        seite.Find(KOPF).Click();
        await seite.InvokeAsync(() => seite.Find(EINTRAG).Click());

        offen.Should().BeTrue();
        sprungAufruf.Invocations[SPRUNG].Should().ContainSingle().Which.Arguments[0].Should().Be("Turnierkopf-Name");
    }

    [Fact]
    public async Task Sprung_BeiGleichlautendenMeldungen_TrifftDasFeldDerMeldung()
    {
        await using var kontext = new BunitContext();
        var sprungAufruf = kontext.JSInterop.SetupVoid(SPRUNG, _ => true).SetVoidResult();
        var erste = new Feldfehler("Bitte eine Anzahl eingeben.", "Name");
        var zweite = new Feldfehler("Bitte eine Anzahl eingeben.", "Name");
        var seite = kontext.Render(Formular(b =>
        {
            Feld(b, "Turnierkopf.Zeile1", [erste]);
            Feld(b, "Turnierkopf.Zeile2", [zweite]);
        }, [erste, zweite]));

        seite.Find(KOPF).Click();
        await seite.InvokeAsync(() => seite.FindAll(EINTRAG)[1].Click());

        sprungAufruf.Invocations[SPRUNG].Should().ContainSingle().Which.Arguments[0].Should().Be("Turnierkopf-Zeile2");
    }

    // ── Aufbau ────────────────────────────────────────────────────────────────

    /// <summary>Leiste und Felder unter einem gemeinsamen <see cref="SprungKontext"/>, wie auf der Turniere-Seite.</summary>
    private static RenderFragment Formular(RenderFragment felder, IReadOnlyList<Feldfehler> fehler) => b =>
    {
        b.OpenComponent<CascadingValue<SprungKontext>>(0);
        b.AddAttribute(1, nameof(CascadingValue<SprungKontext>.Value), new SprungKontext());
        b.AddAttribute(2, nameof(CascadingValue<SprungKontext>.ChildContent), (RenderFragment)(inhalt =>
        {
            inhalt.OpenComponent<MeldungsLeiste>(0);
            inhalt.AddAttribute(1, nameof(MeldungsLeiste.Kennung), "Turnierkopf");
            inhalt.AddAttribute(2, nameof(MeldungsLeiste.Fehler), fehler);
            inhalt.CloseComponent();
            inhalt.AddContent(3, felder);
        }));
        b.CloseComponent();
    };

    private static void Feld(RenderTreeBuilder b, string kennung, IReadOnlyList<Feldfehler> fehler)
    {
        b.OpenComponent<TextFeld>(0);
        b.SetKey(kennung);
        b.AddAttribute(1, nameof(TextFeld.Bezeichnung), kennung);
        b.AddAttribute(2, nameof(TextFeld.Kennung), kennung);
        b.AddAttribute(3, nameof(TextFeld.Feld), "Name");
        b.AddAttribute(4, nameof(TextFeld.Fehler), fehler);
        b.CloseComponent();
    }
}
