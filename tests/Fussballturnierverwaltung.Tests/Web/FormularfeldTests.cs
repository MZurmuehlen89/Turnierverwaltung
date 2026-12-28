using Bunit;
using MudBlazor;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Abstraktionen;
using Fussballturnierverwaltung.Web.Components.Formular;
using Microsoft.AspNetCore.Components.Web;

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

        await feld.AusloesenAsync("input", e => e.Input(""));
        await feld.AusloesenAsync("input", e => e.Input("-"));
        await feld.AusloesenAsync("input", e => e.Input("3"));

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

        await feld.AusloesenAsync("input", e => e.Input(""));
        feld.Find("input").GetAttribute("value").Should().Be("", "das geleerte Feld bleibt leer, bis getippt wird");
        await feld.AusloesenAsync("input", e => e.Input("2"));
        feld.Render(p => p.Add(f => f.Wert, wert));
        feld.Find("input").GetAttribute("value").Should().Be("2");

        await feld.AusloesenAsync("input", e => e.Input(""));
        await feld.AusloesenAsync("input", e => e.Change(""));
        feld.Find("input").GetAttribute("value").Should().Be("2", "beim Verlassen zeigt das Feld wieder den Wert");
        wert.Should().Be(2);
    }

    // ── Regler, Knopfgruppe, Reiter (#797) ─────────────────

    [Fact]
    public async Task Regler_MeldetDenWertBeimZiehen_ZeigtWertUndWertetext()
    {
        await using var kontext = new BunitContext();
        var gemeldet = new List<int>();
        var regler = kontext.Render<Regler>(p => p
            .Add(r => r.Bezeichnung, "Offensive").Add(r => r.Kennung, "Mannschaften.Offensiv").Add(r => r.Wert, 55)
            .Add(r => r.WertChanged, gemeldet.Add));

        await regler.AusloesenAsync("input", e => e.Input("60"));
        await regler.AusloesenAsync("input", e => e.Input("500"));

        gemeldet.Should().Equal(60, 99);
        var eingabe = regler.Find("input");
        eingabe.GetAttribute("type").Should().Be("range");
        eingabe.GetAttribute("aria-valuetext").Should().Be("55");
        regler.Find("[data-testid='Mannschaften.Offensiv.Wert']").TextContent.Should().Be("55");
        regler.Find("label").GetAttribute("for").Should().Be(eingabe.Id);
    }

    [Fact]
    public async Task Regler_MitFehler_IstUngueltigUndVerweistAufDenText()
    {
        await using var kontext = new BunitContext();
        IReadOnlyList<Feldfehler> fehler = [new("Rating muss zwischen 1 und 99 liegen.", "OffensivRating")];

        var regler = kontext.Render<Regler>(p => p
            .Add(r => r.Bezeichnung, "Offensive").Add(r => r.Kennung, "Mannschaften.Offensiv").Add(r => r.Wert, 0)
            .Add(r => r.Feld, "OffensivRating").Add(r => r.Fehler, fehler));

        var eingabe = regler.Find("input");
        eingabe.GetAttribute("aria-invalid").Should().Be("true");
        regler.Find("#" + eingabe.GetAttribute("aria-describedby")).TextContent.Should().Contain("1 und 99");
    }

    private static IRenderedComponent<KnopfGruppe<string>> KnopfGruppeZeigen(BunitContext kontext, string gewaehlt, List<string> gemeldet) =>
        kontext.Render<KnopfGruppe<string>>(p => p
            .Add(g => g.Kennung, "Mannschaften.Kondition").Add(g => g.Bezeichnung, "Kondition")
            .Add(g => g.Eintraege, ["Schwach", "Normal", "Stark"])
            .Add(g => g.IstGewaehlt, e => e == gewaehlt).Add(g => g.Text, e => e)
            .Add(g => g.EintragKennung, e => "Mannschaften.Kondition." + e).Add(g => g.Gewaehlt, gemeldet.Add));

    [Fact]
    public async Task Knopfgruppe_IstRadiogroup_NurDerGewaehlteIstTabstopp()
    {
        await using var kontext = new BunitContext();
        kontext.JSInterop.Mode = JSRuntimeMode.Loose;

        var gruppe = KnopfGruppeZeigen(kontext, "Normal", []);

        gruppe.Find("[role='radiogroup']").GetAttribute("aria-label").Should().Be("Kondition");
        var knoepfe = gruppe.FindAll("[role='radio']");
        knoepfe.Select(k => k.GetAttribute("aria-checked")).Should().Equal("false", "true", "false");
        knoepfe.Select(k => k.GetAttribute("tabindex")).Should().Equal("-1", "0", "-1");
        knoepfe[1].ClassList.Should().Contain("gewaehlt");
    }

    [Fact]
    public async Task Knopfgruppe_OhneAuswahl_HatTrotzdemEinenTabstopp()
    {
        await using var kontext = new BunitContext();
        kontext.JSInterop.Mode = JSRuntimeMode.Loose;

        var gruppe = KnopfGruppeZeigen(kontext, "", []);

        gruppe.FindAll("[role='radio']").Select(k => k.GetAttribute("tabindex")).Should().Equal("0", "-1", "-1");
    }

    [Fact]
    public async Task Knopfgruppe_KlickUndPfeiltasten_WaehlenUm_UndSetzenDenFokus()
    {
        await using var kontext = new BunitContext();
        kontext.JSInterop.Mode = JSRuntimeMode.Loose;
        var gemeldet = new List<string>();
        var gruppe = KnopfGruppeZeigen(kontext, "Normal", gemeldet);

        await gruppe.AusloesenAsync("[data-testid='Mannschaften.Kondition.Stark']", e => e.Click());
        await gruppe.AusloesenAsync("[data-testid='Mannschaften.Kondition.Normal']", e => e.KeyDown(new KeyboardEventArgs { Key = "ArrowRight" }));
        await gruppe.AusloesenAsync("[data-testid='Mannschaften.Kondition.Normal']", e => e.KeyDown(new KeyboardEventArgs { Key = "ArrowLeft" }));
        await gruppe.AusloesenAsync("[data-testid='Mannschaften.Kondition.Schwach']", e => e.KeyDown(new KeyboardEventArgs { Key = "ArrowLeft" }));
        await gruppe.AusloesenAsync("[data-testid='Mannschaften.Kondition.Normal']", e => e.KeyDown(new KeyboardEventArgs { Key = "x" }));

        gemeldet.Should().Equal("Stark", "Stark", "Schwach", "Stark");
        kontext.JSInterop.Invocations.Where(i => i.Identifier == "turnierverwaltung.fokussieren")
            .Select(i => i.Arguments[0]).Should().Equal("Mannschaften-Kondition-2", "Mannschaften-Kondition-0", "Mannschaften-Kondition-2");
    }

    private static IRenderedComponent<Reiter> ReiterZeigen(BunitContext kontext, int aktiv, List<int> gemeldet) =>
        kontext.Render<Reiter>(p => p
            .Add(r => r.Kennung, "Laender.Reiter").Add(r => r.Bezeichnung, "Bereiche").Add(r => r.Titel, ["Länder", "Verbände"])
            .Add(r => r.AktiverIndex, aktiv).Add(r => r.AktiverIndexChanged, gemeldet.Add));

    [Fact]
    public async Task Reiter_IstTablist_NurDerAktiveIstTabstopp()
    {
        await using var kontext = new BunitContext();
        kontext.JSInterop.Mode = JSRuntimeMode.Loose;

        var reiter = ReiterZeigen(kontext, 1, []);

        reiter.Find("[role='tablist']").GetAttribute("aria-label").Should().Be("Bereiche");
        var tabs = reiter.FindAll("[role='tab']");
        tabs.Select(t => t.GetAttribute("aria-selected")).Should().Equal("false", "true");
        tabs.Select(t => t.GetAttribute("tabindex")).Should().Equal("-1", "0");
        tabs.Select(t => t.GetAttribute("data-testid")).Should().Equal("Laender.Reiter.Länder", "Laender.Reiter.Verbände");
    }

    [Fact]
    public async Task Reiter_KlickUndPfeiltasten_WechselnDenReiter_DerAktiveWirdNichtNeuGemeldet()
    {
        await using var kontext = new BunitContext();
        kontext.JSInterop.Mode = JSRuntimeMode.Loose;
        var gemeldet = new List<int>();
        var reiter = ReiterZeigen(kontext, 0, gemeldet);

        await reiter.AusloesenAsync("[data-testid='Laender.Reiter.Länder']", e => e.Click());
        await reiter.AusloesenAsync("[data-testid='Laender.Reiter.Verbände']", e => e.Click());
        await reiter.AusloesenAsync("[data-testid='Laender.Reiter.Länder']", e => e.KeyDown(new KeyboardEventArgs { Key = "ArrowRight" }));
        await reiter.AusloesenAsync("[data-testid='Laender.Reiter.Länder']", e => e.KeyDown(new KeyboardEventArgs { Key = "End" }));

        gemeldet.Should().Equal(1, 1, 1);
        kontext.JSInterop.Invocations.Where(i => i.Identifier == "turnierverwaltung.fokussieren")
            .Select(i => i.Arguments[0]).Should().Equal("Laender-Reiter-tab-1", "Laender-Reiter-tab-1");
    }

    // ── Bausteine für die Runden (#816) ────────────────────

    private static IRenderedComponent<Reiter> GesperrteReiterZeigen(BunitContext kontext, int aktiv, List<int> gemeldet) =>
        kontext.Render<Reiter>(p => p
            .Add(r => r.Kennung, "Turniere.Reiter").Add(r => r.Bezeichnung, "Turnier").Add(r => r.Titel, ["Kopf", "Runden", "Vorbelegung"])
            .Add(r => r.Sperrgruende, [null, "Erst das Turnier speichern.", null])
            .Add(r => r.AktiverIndex, aktiv).Add(r => r.AktiverIndexChanged, gemeldet.Add));

    [Fact]
    public async Task Reiter_Gesperrt_IstDeaktiviertMitGrund_PfeiltastenUeberspringenIhn()
    {
        await using var kontext = new BunitContext();
        kontext.JSInterop.Mode = JSRuntimeMode.Loose;
        var gemeldet = new List<int>();
        var reiter = GesperrteReiterZeigen(kontext, 0, gemeldet);

        var runden = reiter.Find("[data-testid='Turniere.Reiter.Runden']");
        runden.HasAttribute("disabled").Should().BeTrue();
        reiter.Find("#" + runden.GetAttribute("aria-describedby")).TextContent.Should().Be("Erst das Turnier speichern.");
        await reiter.AusloesenAsync("[data-testid='Turniere.Reiter.Kopf']", e => e.KeyDown(new KeyboardEventArgs { Key = "ArrowRight" }));
        await reiter.AusloesenAsync("[data-testid='Turniere.Reiter.Kopf']", e => e.KeyDown(new KeyboardEventArgs { Key = "ArrowLeft" }));

        gemeldet.Should().Equal(2, 2);
    }

    [Fact]
    public async Task Reiter_AktivUndGesperrt_BleibtTabstopp()
    {
        await using var kontext = new BunitContext();

        var reiter = GesperrteReiterZeigen(kontext, 1, []);

        var runden = reiter.Find("[data-testid='Turniere.Reiter.Runden']");
        runden.HasAttribute("disabled").Should().BeFalse();
        runden.GetAttribute("tabindex").Should().Be("0");
        reiter.FindAll("[data-testid='Turniere.Reiter.RundenGrund']").Should().BeEmpty();
    }

    [Fact]
    public async Task Regler_MitSchrittUndEinheit_ZeigtDieEinheit()
    {
        await using var kontext = new BunitContext();

        var regler = kontext.Render<Regler>(p => p
            .Add(r => r.Bezeichnung, "Überraschungsfaktor").Add(r => r.Kennung, "Runden.Ueberraschungsfaktor")
            .Add(r => r.Wert, 35).Add(r => r.Max, 100).Add(r => r.Schritt, 5).Add(r => r.Einheit, "%"));

        regler.Find("input").GetAttribute("step").Should().Be("5");
        regler.Find("input").GetAttribute("aria-valuetext").Should().Be("35 %");
        regler.Find("output").TextContent.Should().Be("35 %");
    }

    [Fact]
    public async Task HakenFeld_HatEineBeschriftung_MeldetDenHaken_UndSeinenFehler()
    {
        await using var kontext = new BunitContext();
        var gemeldet = new List<bool>();

        var feld = kontext.Render<HakenFeld>(p => p
            .Add(f => f.Bezeichnung, "Mit Rückspiel").Add(f => f.Kennung, "Runden.MitRueckspiel").Add(f => f.Wert, true)
            .Add(f => f.WertChanged, gemeldet.Add).Add(f => f.Feld, "MitRueckspiel")
            .Add(f => f.Fehler, [new Feldfehler("Ein Finale hat kein Rückspiel.", "MitRueckspiel")]));
        var eingabe = feld.Find("input");

        feld.FindAll("label").Should().ContainSingle().Which.TextContent.Trim().Should().Be("Mit Rückspiel");
        eingabe.HasAttribute("checked").Should().BeTrue();
        feld.Find("#" + eingabe.GetAttribute("aria-describedby")).TextContent.Should().Be("Ein Finale hat kein Rückspiel.");
        await feld.AusloesenAsync("input", e => e.Change(false));
        gemeldet.Should().Equal(false);
    }

    [Fact]
    public void EinFeldMitZweiSchluesseln_ZeigtDieMeldungenBeider()
    {
        IReadOnlyList<Feldfehler> fehler = [new("Von.", "PlatzierungVon"), new("Anzahl.", "AnzahlBeste"), new("Bis.", "PlatzierungBis")];

        FeldRahmen.FehlertextAus(fehler, "PlatzierungVon,PlatzierungBis").Should().Be("Von. Bis.");
        FeldRahmen.MeldungenAus(fehler, "PlatzierungVon,PlatzierungBis").Should().Equal(fehler[0], fehler[2]);
    }
}

/// <summary>Lange Listen (#797 K5): Die Auswahlliste baut nur sichtbare Zeilen und meldet die Gesamtzahl für Hilfsmittel.</summary>
public class AuswahlListeVirtualisierungTests
{
    [Fact]
    public async Task LangeListe_BautNurEinenAusschnitt_MitGesamtzahlUndPosition()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var eintraege = Enumerable.Range(1, 500).Select(i => $"E{i}").ToList();

        var liste = kontext.Render<Fussballturnierverwaltung.Web.Components.Formular.AuswahlListe<string>>(p => p
            .Add(l => l.Kennung, "Test.Liste").Add(l => l.Bezeichnung, "Test").Add(l => l.Eintraege, eintraege)
            .Add(l => l.EintragVorlage, e => b => b.AddContent(0, e)));

        var zeilen = liste.FindAll("[role='option']");
        zeilen.Count.Should().BeLessThan(500);
        zeilen.Should().OnlyContain(z => z.GetAttribute("aria-setsize") == "500");
        zeilen[0].GetAttribute("aria-posinset").Should().Be("1");
    }

    [Fact]
    public async Task KurzeListe_BleibtUnvirtualisiert()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var eintraege = Enumerable.Range(1, 20).Select(i => $"E{i}").ToList();

        var liste = kontext.Render<Fussballturnierverwaltung.Web.Components.Formular.AuswahlListe<string>>(p => p
            .Add(l => l.Kennung, "Test.Liste").Add(l => l.Bezeichnung, "Test").Add(l => l.Eintraege, eintraege)
            .Add(l => l.EintragVorlage, e => b => b.AddContent(0, e)));

        liste.FindAll("[role='option']").Should().HaveCount(20).And.OnlyContain(z => z.GetAttribute("aria-setsize") == null);
    }

    [Fact]
    public async Task LangeListe_ZeilenhoeheIstEinParameter_ZweizeiligeEintraegeWerdenNichtAbgeschnitten()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var eintraege = Enumerable.Range(1, 500).Select(i => $"E{i}").ToList();

        var liste = kontext.Render<Fussballturnierverwaltung.Web.Components.Formular.AuswahlListe<string>>(p => p
            .Add(l => l.Kennung, "Test.Liste").Add(l => l.Bezeichnung, "Test").Add(l => l.Eintraege, eintraege)
            .Add(l => l.Zeilenhoehe, 54).Add(l => l.EintragVorlage, e => b => b.AddContent(0, e)));

        liste.FindAll("[role='option']").Should().OnlyContain(z => z.GetAttribute("style") == "height:54px");
    }

    [Fact]
    public async Task OptionalesZahlfeld_Leer_MeldetNull_Zahl_MeldetDenWert_Unvollstaendiges_Nichts()
    {
        await using var kontext = new BunitContext();
        var gemeldet = new List<int?>();
        var feld = kontext.Render<OptionalesZahlFeld>(p => p
            .Add(f => f.Bezeichnung, "Profigrenze").Add(f => f.Kennung, "Ranglisten.Profigrenze").Add(f => f.Wert, (int?)2)
            .Add(f => f.WertChanged, (int? neu) => gemeldet.Add(neu)));
        var eingabe = feld.Find("input");
        eingabe.GetAttribute("value").Should().Be("2");

        await feld.AusloesenAsync("input", e => e.Input(""));
        await feld.AusloesenAsync("input", e => e.Input("-"));
        await feld.AusloesenAsync("input", e => e.Input("5"));

        gemeldet.Should().Equal([null, 5]);
    }

    [Fact]
    public async Task OptionalesZahlfeld_GeleertBleibtLeer_BisVonAussenEinWertKommt()
    {
        await using var kontext = new BunitContext();
        int? wert = 2;
        var feld = kontext.Render<OptionalesZahlFeld>(p => p
            .Add(f => f.Bezeichnung, "Zielrang").Add(f => f.Kennung, "Ranglisten.ZielRang").Add(f => f.Wert, wert)
            .Add(f => f.WertChanged, (int? neu) => wert = neu));

        await feld.AusloesenAsync("input", e => e.Input(""));
        feld.Render(p => p.Add(f => f.Wert, wert));

        wert.Should().BeNull();
        feld.Find("input").GetAttribute("value").Should().BeNullOrEmpty();

        feld.Render(p => p.Add(f => f.Wert, (int?)7));
        feld.Find("input").GetAttribute("value").Should().Be("7");
    }

    [Fact]
    public async Task Datumfeld_ZeigtDeutschesDatum_UndMeldetDasGewaehlteOderNull()
    {
        await using var kontext = MitAuswahlfenster();
        var gemeldet = new List<DateTimeOffset?>();
        var feld = kontext.Render<DatumFeld>(p => p
            .Add(f => f.Bezeichnung, "Datum").Add(f => f.Kennung, "Ranglisten.Datum")
            // Ortszeit wie die ViewModels: Das Feld meldet nur, was vom gesetzten Wert abweicht
            .Add(f => f.Wert, (DateTimeOffset?)new DateTimeOffset(new DateTime(2026, 12, 15, 0, 0, 0, DateTimeKind.Unspecified)))
            .Add(f => f.WertChanged, (DateTimeOffset? neu) => gemeldet.Add(neu)));
        var eingabe = feld.Find("input");
        eingabe.GetAttribute("data-testid").Should().Be("Ranglisten.Datum");
        eingabe.GetAttribute("id").Should().Be("Ranglisten-Datum");
        eingabe.GetAttribute("value").Should().Be("15.12.2026");

        await feld.AusloesenAsync("input", e => e.Change("02.01.2027"));
        await feld.AusloesenAsync("input", e => e.Change(""));

        gemeldet.Should().HaveCount(2);
        gemeldet[0]!.Value.Date.Should().Be(new DateTime(2027, 1, 2, 0, 0, 0, DateTimeKind.Unspecified));
        gemeldet[1].Should().BeNull();
    }

    [Theory]
    [InlineData("01.01.0001")]
    [InlineData("31.12.9999")]
    public async Task DatumFeld_WerteAmRandDesBereichs_WerdenNichtGemeldet(string eingabe)
    {
        await using var kontext = MitAuswahlfenster();
        var gemeldet = new List<DateTimeOffset?>();
        var feld = kontext.Render<DatumFeld>(p => p
            .Add(f => f.Bezeichnung, "Datum").Add(f => f.Kennung, "Ranglisten.Datum")
            .Add(f => f.WertChanged, (DateTimeOffset? neu) => gemeldet.Add(neu)));

        await feld.AusloesenAsync("input", e => e.Change(eingabe));

        gemeldet.Should().BeEmpty("sonst bräche die Sitzung ab");
    }

    /// <summary>„31.02.“ darf nicht als „ohne Datum“ gelten: Ein Benutzer wäre sonst still unbefristet.</summary>
    [Theory]
    [InlineData("31.02.2027", true)]
    [InlineData("morgen", true)]
    [InlineData("1.2.2027", false)]
    public async Task DatumFeld_MeldetUnlesbares_StattEinesLeerenWerts(string eingabe, bool unlesbar)
    {
        await using var kontext = MitAuswahlfenster();
        var gemeldet = new List<DateTimeOffset?>();
        var meldungen = new List<bool>();
        var feld = kontext.Render<DatumFeld>(p => p
            .Add(f => f.Bezeichnung, "Datum").Add(f => f.Kennung, "Benutzer.FristDatum")
            .Add(f => f.WertChanged, (DateTimeOffset? neu) => gemeldet.Add(neu))
            .Add(f => f.UnlesbarChanged, (bool neu) => meldungen.Add(neu)));

        await feld.AusloesenAsync("input", e => e.Change(eingabe));

        meldungen.Should().Equal(unlesbar);
        gemeldet.Should().HaveCount(unlesbar ? 0 : 1);
        feld.FindAll(".feld-fehler").Should().HaveCount(unlesbar ? 1 : 0);
    }

    /// <summary>Auch mit bisherigem Wert bleibt das Getippte stehen, sonst spränge das Feld still zurück.</summary>
    [Fact]
    public async Task DatumUndZeitFeld_MitWert_BehaltenUnlesbares()
    {
        await using var kontext = MitAuswahlfenster();
        var meldungen = new List<bool>();
        var datum = kontext.Render<DatumFeld>(p => p
            .Add(f => f.Bezeichnung, "Datum").Add(f => f.Kennung, "Benutzer.FristDatum")
            .Add(f => f.Wert, (DateTimeOffset?)new DateTimeOffset(new DateTime(2026, 12, 15, 0, 0, 0, DateTimeKind.Unspecified)))
            .Add(f => f.UnlesbarChanged, (bool neu) => meldungen.Add(neu)));
        var zeit = kontext.Render<ZeitFeld>(p => p
            .Add(f => f.Bezeichnung, "Uhrzeit").Add(f => f.Kennung, "Benutzer.FristZeit")
            .Add(f => f.Wert, (TimeSpan?)new TimeSpan(18, 30, 0))
            .Add(f => f.UnlesbarChanged, (bool neu) => meldungen.Add(neu)));

        await datum.AusloesenAsync("input", e => e.Change("31.02.2027"));
        await zeit.AusloesenAsync("input", e => e.Change("25:99"));
        datum.Render();
        zeit.Render();

        meldungen.Should().Equal([true, true], "nichts davon darf als gelesen oder leer gelten");
        datum.Find("input").GetAttribute("value").Should().Be("31.02.2027");
        zeit.Find("input").GetAttribute("value").Should().Be("25:99");
    }

    [Fact]
    public async Task ZeitFeld_Zeigt24Stunden_UndMeldetDieUhrzeit()
    {
        await using var kontext = MitAuswahlfenster();
        var gemeldet = new List<TimeSpan?>();
        var feld = kontext.Render<ZeitFeld>(p => p
            .Add(f => f.Bezeichnung, "Uhrzeit").Add(f => f.Kennung, "Benutzer.FristZeit")
            .Add(f => f.Wert, (TimeSpan?)new TimeSpan(23, 59, 0))
            .Add(f => f.WertChanged, (TimeSpan? neu) => gemeldet.Add(neu)));
        var eingabe = feld.Find("input");
        eingabe.GetAttribute("data-testid").Should().Be("Benutzer.FristZeit");
        eingabe.GetAttribute("value").Should().Be("23:59");

        await feld.AusloesenAsync("input", e => e.Change("18:30"));

        gemeldet.Should().Equal(new TimeSpan(18, 30, 0));
    }

    /// <summary>Die Auswahlfelder von MudBlazor brauchen den Träger für ihr Aufklappfenster.</summary>
    private static BunitContext MitAuswahlfenster()
    {
        var kontext = KomponentenUmgebung.Erstellen();
        kontext.Render<MudPopoverProvider>();
        return kontext;
    }
}
