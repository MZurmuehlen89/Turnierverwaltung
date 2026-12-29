using CommunityToolkit.Mvvm.Input;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Ranglisten;
using Fussballturnierverwaltung.Application.Simulation;
using Fussballturnierverwaltung.Domain.Entitaeten.Ranglisten;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Zustandslogik der freien Einzelspiel-Simulation ohne Oberfläche (#785): wann ein Wiederholungsspiel ansteht
/// und was eine geänderte Eingabe verwirft. Mit <see cref="Zufall.TestZufall"/> fällt das Remis in jedem Lauf gleich.</summary>
public class EinzelspielSimulationsViewModelTests
{
    private const string MIT_WIEDERHOLUNG = "Wiederholungsspiel + Los";
    private const string OHNE_WIEDERHOLUNG = "Elfmeterschießen";
    private const string NACH_HINSPIEL = "Ergebnis nach Hinspiel";
    private const int VERSUCHE = 100;
    private static readonly string[] _paarung = ["Heim", "Gast"];

    [Fact]
    public async Task NeuesHinspiel_VerwirftAusstehendesWiederholungsspielUndRueckspiel()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteAsync(umgebung, mitRueckspiel: true);
        await RueckspielBisRemisAsync(seite);

        seite.HinspielHeimToreEingabe = 1;
        seite.HinspielAuswaertsToreEingabe = 0;
        seite.HinspielUebernehmenBefehl.Execute(null);

        seite.ZeigeWiederholungAusstehend.Should().BeFalse();
        seite.RueckspielErgebnis.Should().BeNull();
        seite.RueckspielAnsicht.Should().BeNull();
        seite.WiederholungsspielSimulierenBefehl.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task RegelwerkWechsel_VerwirftWiederholungsspielUndRueckspiel_HinspielBleibt()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteAsync(umgebung, mitRueckspiel: true);
        await RueckspielBisRemisAsync(seite);
        var hinspiel = seite.HinspielErgebnis;

        seite.EinzelspielRegelwerk = Regelwerk(seite, OHNE_WIEDERHOLUNG);

        seite.ZeigeWiederholungAusstehend.Should().BeFalse();
        seite.RueckspielErgebnis.Should().BeNull();
        seite.SiegerText.Should().BeNull();
        seite.HinspielErgebnis.Should().BeSameAs(hinspiel);
        seite.GesamtKopf!.Entscheidung.Should().Be(NACH_HINSPIEL);
        Knoepfe(seite).Should().NotContain("Befehlsleiste.WiederholungsspielSimulieren", "das Regelwerk kennt keines");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OhneRegelwerk_Gewaehlt_VerwirftDasAusstehendeWiederholungsspiel(bool mitRueckspiel)
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteAsync(umgebung, mitRueckspiel);
        await BisRemisAsync(seite, mitRueckspiel);
        var hinspiel = seite.HinspielErgebnis;

        seite.RegelwerkWaehlen(null);

        seite.ZeigeWiederholungAusstehend.Should().BeFalse("es gibt keinen Knopf mehr, der es austrägt");
        seite.WiederholungsspielSimulierenBefehl.CanExecute(null).Should().BeFalse();
        seite.RueckspielErgebnis.Should().BeNull();
        seite.Protokoll.Should().BeNull();
        seite.HinspielErgebnis.Should().BeSameAs(hinspiel);
    }

    [Fact]
    public async Task Regelwerk_KurzzeitigLeer_BehaeltDasAusstehendeWiederholungsspiel()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteAsync(umgebung, mitRueckspiel: true);
        await RueckspielBisRemisAsync(seite);

        // Wie eine WinUI-ComboBox, deren Liste neu gesetzt wird
        seite.EinzelspielRegelwerk = null;

        seite.ZeigeWiederholungAusstehend.Should().BeTrue();
    }

    [Fact]
    public async Task Auswaertstorregel_EinWechsel_VerwirftNurDasRueckspiel()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteAsync(umgebung, mitRueckspiel: true);
        seite.EinzelspielAuswaertstorRegel = true;
        seite.HinspielUebernehmenBefehl.Execute(null);
        await Rueckspiel(seite);
        seite.RueckspielErgebnis.Should().NotBeNull();

        seite.EinzelspielAuswaertstorRegel = false;

        seite.RueckspielErgebnis.Should().BeNull("es hing von der Regel ab");
        seite.RueckspielAnsicht.Should().BeNull();
        seite.HinspielErgebnis.Should().NotBeNull();
        seite.GesamtKopf!.Entscheidung.Should().Be(NACH_HINSPIEL);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AndereMannschaft_VerwirftHinspielUndRueckspiel(bool heimWechselt)
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteAsync(umgebung, mitRueckspiel: true);
        seite.HinspielHeimToreEingabe = 3;
        seite.HinspielUebernehmenBefehl.Execute(null);
        await Rueckspiel(seite);

        var dritte = new Mannschaft { Id = 99, Name = "Dritte" };
        if (heimWechselt) seite.EinzelspielHeim = dritte;
        else seite.EinzelspielAuswaerts = dritte;

        (seite.HinspielErgebnis, seite.HinspielAnsicht, seite.RueckspielAnsicht).Should().Be((null, null, null),
            "die Ergebnisse gehören zur alten Paarung");
        (seite.GesamtKopf, seite.SiegerText, seite.ProtokollSpielInfo).Should().Be((null, null, null));
        (seite.HinspielHeimToreEingabe, seite.HinspielAuswaertsToreEingabe).Should().Be((0, 0));
        seite.RueckspielSimulierenBefehl.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task Mannschaft_KurzzeitigLeer_BehaeltDasHinspiel()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteAsync(umgebung, mitRueckspiel: true);
        seite.HinspielUebernehmenBefehl.Execute(null);
        var (hinspiel, heim) = (seite.HinspielErgebnis, seite.EinzelspielHeim);

        // Wie eine WinUI-ComboBox, deren Liste beim Suchen neu gesetzt wird
        seite.EinzelspielHeim = null;
        seite.EinzelspielHeim = heim;

        seite.HinspielErgebnis.Should().BeSameAs(hinspiel);
    }

    [Fact]
    public async Task HinUndRueckspiel_NachRemis_StehtDasWiederholungsspielAn()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteAsync(umgebung, mitRueckspiel: true);
        seite.WiederholungsspielSimulierenBefehl.CanExecute(null).Should().BeFalse();

        await RueckspielBisRemisAsync(seite);

        seite.SiegerText.Should().BeNull("solange das Wiederholungsspiel aussteht, gibt es keinen Sieger");
        seite.WiederholungsspielSimulierenBefehl.CanExecute(null).Should().BeTrue();

        await ((IAsyncRelayCommand)seite.WiederholungsspielSimulierenBefehl).ExecuteAsync(null);

        seite.ZeigeWiederholungAusstehend.Should().BeFalse();
        seite.RueckspielWiederholung.Should().NotBeNull();
        seite.SiegerText.Should().StartWith("Sieger: ");
        seite.WiederholungsspielSimulierenBefehl.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task Einzelspiel_NachRemis_StehtDasWiederholungsspielAn()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteAsync(umgebung, mitRueckspiel: false);

        await BisRemisAsync(seite, mitRueckspiel: false);

        seite.ProtokollWiederholung.Should().BeNull();
        seite.WiederholungsspielSimulierenBefehl.CanExecute(null).Should().BeTrue();

        await ((IAsyncRelayCommand)seite.WiederholungsspielSimulierenBefehl).ExecuteAsync(null);

        seite.ZeigeWiederholungAusstehend.Should().BeFalse();
        seite.ProtokollWiederholung.Should().NotBeNull();
        seite.WiederholungsspielSimulierenBefehl.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task Oeffnen_SortiertMannschaftenUndVerbaendeNachName_UndKenntLigaUndVerbandImUntertitel()
    {
        using var umgebung = new ViewModelUmgebung();
        umgebung.Vorbereiten(StammdatenAnlegen);
        var seite = umgebung.Erzeugen<EinzelspielSimulationsViewModel>();

        await seite.AktivierenAsync();

        seite.AlleMannschaften.Select(m => m.Name).Should().Equal(["Alpha", "Mitte", "Zebra"], "nach Name, nicht nach Art");
        seite.HeimMannschaftenGefiltert.Should().Equal(seite.AlleMannschaften);
        seite.AlleRegelwerke.Select(r => r.Name).Should().Equal("Erste", "Zweite");
        seite.AlleVerbaende.Select(v => v.Name).Should().Equal("AFC", "UEFA");
        seite.VerbandFilterOptionen.Skip(1).Select(o => o.Anzeige).Should().Equal("AFC", "UEFA");

        Hinspiel(seite, "Alpha", "Zebra").HeimUntertitel.Should().Be("Oberliga", "die Liga kommt aus der Pyramide des Landes");
        Hinspiel(seite, "Mitte", "Alpha").HeimUntertitel.Should().Be("AFC", "eine Nationalmannschaft zeigt ihren Verband");
    }

    [Fact]
    public async Task Mannschaftsauswahl_JeSeite_FiltertNachVerband_UndBehaeltDieWahl()
    {
        using var umgebung = new ViewModelUmgebung();
        umgebung.Vorbereiten(StammdatenAnlegen);
        var seite = umgebung.Erzeugen<EinzelspielSimulationsViewModel>();
        await seite.AktivierenAsync();
        Vorschlaege(seite.HeimAuswahl).Should().Equal(["Alpha", "Mitte", "Zebra"], "ohne „Alle Mannschaften“");

        await seite.HeimAuswahl.BestaetigenAsync(seite.HeimAuswahl.Vorschlaege[0]);
        seite.HeimVerbandFilter = seite.VerbandFilterOptionen.Single(o => o.Anzeige == "AFC");

        Vorschlaege(seite.HeimAuswahl).Should().Equal("Mitte");
        Vorschlaege(seite.AuswaertsAuswahl).Should().HaveCount(3, "jede Seite filtert für sich");
        seite.EinzelspielHeim!.Name.Should().Be("Alpha", "der Filter lässt die Wahl stehen");
        seite.HeimAuswahl.SuchText.Should().Be("Alpha");
    }

    [Fact]
    public async Task Oeffnen_ScheitertDieLetzteAbfrage_BleibtDieAnzeigeLeer()
    {
        using var umgebung = new ViewModelUmgebung(dienste =>
            dienste.AddScoped(_ => AusfallendeAbfrage.Als<IRanglisteRepository>()));
        umgebung.Vorbereiten(StammdatenAnlegen);
        var seite = umgebung.Erzeugen<EinzelspielSimulationsViewModel>();

        await seite.Invoking(s => s.AktivierenAsync())
            .Should().ThrowAsync<InvalidOperationException>().WithMessage(AusfallendeAbfrage.MELDUNG);

        seite.AlleMannschaften.Should().BeEmpty();
        seite.AlleRegelwerke.Should().BeEmpty();
        seite.AlleVerbaende.Should().BeEmpty();
    }

    // Zwei Vereine desselben Landes mit Ligapyramide und eine Nationalmannschaft; alles verkehrt herum angelegt.
    private static void StammdatenAnlegen(TurnierverwaltungDbContext ctx)
    {
        var uefa = new Verband { Name = "UEFA", Kurzname = "UEFA" };
        var pyramide = ViewModelTestdaten.RanglisteAnlegen(ctx, "Deutschland 2026", RanglistenArt.Mannschaften);
        pyramide.Abschnitte.Add(new RanglistenAbschnitt { Name = "Oberliga", Spielklasse = 1, BisPlatz = 10 });
        var deutschland = new Land { Name = "Deutschland", Verband = uefa, Rangliste = pyramide };
        var japan = new Land { Name = "Japan", Verband = new Verband { Name = "AFC", Kurzname = "AFC" } };

        var zebra = Team("Zebra", deutschland, Mannschaftsart.Verein);
        var alpha = Team("Alpha", deutschland, Mannschaftsart.Verein);
        ctx.Mannschaften.AddRange(zebra, Team("Mitte", japan, Mannschaftsart.Nationalmannschaft), alpha);
        pyramide.Eintraege.Add(new RanglistenEintrag { Rang = 1, Mannschaft = alpha });
        pyramide.Eintraege.Add(new RanglistenEintrag { Rang = 2, Mannschaft = zebra });

        ctx.Regelwerke.Add(RegelwerkMit("Zweite", VerfahrenArt.Elfmeterschiessen));
        ctx.Regelwerke.Add(RegelwerkMit("Erste", VerfahrenArt.Elfmeterschiessen));
    }

    private static Mannschaft Team(string name, Land land, Mannschaftsart art) => new()
    {
        Name = name, Kurzname = name, Land = land, Mannschaftsart = art,
        OffensivRating = 70, MittelfeldRating = 70, DefensivRating = 70
    };

    private static SpielKopf Hinspiel(EinzelspielSimulationsViewModel seite, string heim, string auswaerts)
    {
        seite.EinzelspielMitRueckspiel = true;
        seite.EinzelspielHeim = seite.AlleMannschaften.Single(m => m.Name == heim);
        seite.EinzelspielAuswaerts = seite.AlleMannschaften.Single(m => m.Name == auswaerts);
        seite.HinspielUebernehmenBefehl.Execute(null);
        return seite.HinspielAnsicht!.Kopf;
    }

    // #747: Eine neu zugewiesene Liste nähme der ComboBox die Anzeige.
    [Fact]
    public async Task Aktivieren_ErgaenztDieVerbandOptionenInDerselbenListe()
    {
        using var umgebung = new ViewModelUmgebung();
        umgebung.Vorbereiten(ctx => ctx.Verbaende.Add(new Verband { Name = "UEFA", Kurzname = "UEFA" }));
        var seite = umgebung.Erzeugen<EinzelspielSimulationsViewModel>();
        var liste = seite.VerbandFilterOptionen;
        var alle = seite.HeimVerbandFilter;

        await seite.AktivierenAsync();

        seite.VerbandFilterOptionen.Should().BeSameAs(liste);
        liste.Select(o => o.Anzeige).Should().Equal("— Alle —", "UEFA");
        liste[0].Should().BeSameAs(alle);
        seite.HeimVerbandFilter.Should().BeSameAs(alle);
    }

    // ── Obergrenze der Hinspiel-Tore (#862) ──────────────────────────────────────

    [Fact]
    public async Task ZuVieleHinspieltore_SperrenUebernehmen()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteAsync(umgebung, mitRueckspiel: true);

        seite.HinspielHeimToreEingabe = 200;

        seite.HinspielToreFehler.Should().Contain("199");
        seite.HinspielUebernehmenBefehl.CanExecute(null).Should().BeFalse();
        seite.HinspielHeimToreEingabe = 199;
        seite.HinspielToreFehler.Should().BeNull();
        seite.HinspielUebernehmenBefehl.CanExecute(null).Should().BeTrue();
    }

    private static async Task<EinzelspielSimulationsViewModel> SeiteAsync(ViewModelUmgebung umgebung, bool mitRueckspiel)
    {
        umgebung.Vorbereiten(ctx =>
        {
            var land = new Land { Name = "Deutschland", Verband = new Verband { Name = "UEFA", Kurzname = "UEFA" } };
            ctx.Mannschaften.AddRange(_paarung.Select(name => new Mannschaft
            {
                Name = name, Kurzname = name, Land = land,
                OffensivRating = 70, MittelfeldRating = 70, DefensivRating = 70
            }));
            ctx.Regelwerke.Add(RegelwerkMit(MIT_WIEDERHOLUNG, VerfahrenArt.Wiederholungsspiel, VerfahrenArt.Losentscheid));
            ctx.Regelwerke.Add(RegelwerkMit(OHNE_WIEDERHOLUNG, VerfahrenArt.Elfmeterschiessen));
        });
        var seite = umgebung.Erzeugen<EinzelspielSimulationsViewModel>();
        await seite.AktivierenAsync();
        seite.EinzelspielHeim = seite.AlleMannschaften.Single(m => m.Name == "Heim");
        seite.EinzelspielAuswaerts = seite.AlleMannschaften.Single(m => m.Name == "Gast");
        seite.EinzelspielRegelwerk = Regelwerk(seite, MIT_WIEDERHOLUNG);
        seite.EinzelspielMitRueckspiel = mitRueckspiel;
        return seite;
    }

    private static Regelwerk RegelwerkMit(string name, params VerfahrenArt[] kette) => new()
    {
        Name = name,
        Entscheidungsverfahren = [.. kette.Select((art, i) => new EntscheidungsVerfahren { Reihenfolge = i + 1, VerfahrenArt = art })]
    };

    private static Regelwerk Regelwerk(EinzelspielSimulationsViewModel seite, string name) =>
        seite.AlleRegelwerke.Single(r => r.Name == name);

    private static Task Rueckspiel(EinzelspielSimulationsViewModel seite) =>
        ((IAsyncRelayCommand)seite.RueckspielSimulierenBefehl).ExecuteAsync(null);

    // Hinspiel 0:0 von Hand, Rückspiel so oft, bis die Paarung ausgeglichen ist und das Wiederholungsspiel ansteht.
    private static async Task RueckspielBisRemisAsync(EinzelspielSimulationsViewModel seite)
    {
        seite.HinspielUebernehmenBefehl.Execute(null);
        for (int i = 0; i < VERSUCHE && !seite.ZeigeWiederholungAusstehend; i++)
            await Rueckspiel(seite);
        seite.ZeigeWiederholungAusstehend.Should().BeTrue("unter so vielen Rückspielen ist ein torloses");
    }

    private static IEnumerable<string> Vorschlaege(MannschaftsfilterViewModel auswahl) =>
        auswahl.Vorschlaege.Select(o => o.Name);

    private static async Task BisRemisAsync(EinzelspielSimulationsViewModel seite, bool mitRueckspiel)
    {
        if (mitRueckspiel)
        {
            await RueckspielBisRemisAsync(seite);
            return;
        }
        for (int i = 0; i < VERSUCHE && !seite.ZeigeWiederholungAusstehend; i++)
            await ((IAsyncRelayCommand)seite.EinzelspielFreiBefehl).ExecuteAsync(null);
        seite.ZeigeWiederholungAusstehend.Should().BeTrue("unter so vielen Spielen ist ein Remis");
    }

    private static IEnumerable<string?> Knoepfe(EinzelspielSimulationsViewModel seite) =>
        seite.RibbonZusatzGruppen.SelectMany(g => g.Aktionen).Select(a => a.AutomationId);
}
