using CommunityToolkit.Mvvm.Input;
using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;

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

        for (int i = 0; i < VERSUCHE && !seite.ZeigeWiederholungAusstehend; i++)
            await ((IAsyncRelayCommand)seite.EinzelspielFreiBefehl).ExecuteAsync(null);

        seite.ZeigeWiederholungAusstehend.Should().BeTrue("unter so vielen Spielen ist ein Remis");
        seite.ProtokollWiederholung.Should().BeNull();
        seite.WiederholungsspielSimulierenBefehl.CanExecute(null).Should().BeTrue();

        await ((IAsyncRelayCommand)seite.WiederholungsspielSimulierenBefehl).ExecuteAsync(null);

        seite.ZeigeWiederholungAusstehend.Should().BeFalse();
        seite.ProtokollWiederholung.Should().NotBeNull();
        seite.WiederholungsspielSimulierenBefehl.CanExecute(null).Should().BeFalse();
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

    private static IEnumerable<string?> Knoepfe(EinzelspielSimulationsViewModel seite) =>
        seite.RibbonZusatzGruppen.SelectMany(g => g.Aktionen).Select(a => a.AutomationId);
}
