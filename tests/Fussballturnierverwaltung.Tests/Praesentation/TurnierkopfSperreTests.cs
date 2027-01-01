using FluentAssertions;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Microsoft.Extensions.DependencyInjection;
using static Fussballturnierverwaltung.Tests.Praesentation.ViewModelTestdaten;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>#856: Solange gespeichert oder neu geladen wird, nimmt der Turnierkopf keine Eingaben an – sie gingen sonst
/// still verloren oder legten ein zweites Turnier an.</summary>
public class TurnierkopfSperreTests
{
    private const string ANDERES = "Anderes Turnier";
    private const string LISTE = "AlleFindenMitVorlageAsync";
    private const string DETAIL = "FindenNachIdMitRundenAsync";
    private const string SPEICHERN = "FindenNachIdAsync";

    private readonly Haltepunkt _halt = new();

    [Fact]
    public async Task Speichern_SperrtDurchgehendBisDerKopfNeuGeladenIst()
    {
        using var umgebung = Umgebung();
        var turnierliste = await OeffnenAsync(umgebung);
        var kopf = turnierliste.TurnierkopfVm;
        var verlauf = Aufzeichnen(kopf);
        kopf.Variante = "geändert";

        _halt.Anhalten(LISTE);
        await kopf.SpeichernCommand.ExecuteAsync(null);
        await _halt.Erreicht;
        kopf.EingabeGesperrt.Should().BeTrue("die Liste lädt noch");

        _halt.Freigeben();
        await TurnierlisteViewModelTests.HintergrundAbwartenAsync(turnierliste);

        verlauf.Should().Equal([true, false], "ohne Lücke zwischen Speichern, Liste und Turnierkopf");
    }

    [Theory]
    [InlineData(SPEICHERN)]
    [InlineData(LISTE)]
    public async Task Speichern_GibtDasFormularAuchNachEinemFehlerFrei(string scheitert)
    {
        using var umgebung = Umgebung();
        var turnierliste = await OeffnenAsync(umgebung);
        var kopf = turnierliste.TurnierkopfVm;
        kopf.Variante = "geändert";

        _halt.Anhalten(scheitert);
        var speichern = kopf.SpeichernCommand.ExecuteAsync(null);
        await _halt.Erreicht;
        kopf.EingabeGesperrt.Should().BeTrue();

        _halt.Scheitern();
        await speichern;
        await TurnierlisteViewModelTests.HintergrundAbwartenAsync(turnierliste);

        kopf.EingabeGesperrt.Should().BeFalse();
        kopf.Fehlermeldung.Should().Be(Nutzermeldung.UNERWARTET);
    }

    [Fact]
    public async Task Turnierwechsel_SperrtBisDerKopfGeladenIst()
    {
        using var umgebung = Umgebung();
        var turnierliste = await OeffnenAsync(umgebung);
        var kopf = turnierliste.TurnierkopfVm;
        var koordinator = turnierliste.TabKoordinator;

        _halt.Anhalten(DETAIL);
        koordinator.AusgewaehlteInstanz = koordinator.Instanzen.Single(i => i.Name == ANDERES);
        await _halt.Erreicht;
        kopf.EingabeGesperrt.Should().BeTrue();

        _halt.Freigeben();
        await TurnierlisteViewModelTests.HintergrundAbwartenAsync(turnierliste);
        kopf.EingabeGesperrt.Should().BeFalse();
    }

    [Fact]
    public async Task Statuswechsel_SperrtBisDerKopfNeuGeladenIst()
    {
        using var umgebung = Umgebung();
        var turnierliste = await OeffnenAsync(umgebung);
        var kopf = turnierliste.TurnierkopfVm;
        var verlauf = Aufzeichnen(kopf);

        _halt.Anhalten(LISTE);
        kopf.Status.Auswahl = kopf.Status.Optionen.Single(o => o.Wert == TurnierStatus.Auslosung);
        kopf.EingabeGesperrt.Should().BeFalse("die Wahl allein speichert nicht");
        await kopf.SpeichernCommand.ExecuteAsync(null);
        await _halt.Erreicht;
        kopf.EingabeGesperrt.Should().BeTrue();

        _halt.Freigeben();
        await TurnierlisteViewModelTests.HintergrundAbwartenAsync(turnierliste);
        verlauf.Should().Equal([true, false]);
    }

    [Fact]
    public async Task Abbrechen_SperrtBisDerKopfGeladenIst()
    {
        using var umgebung = Umgebung();
        var turnierliste = await OeffnenAsync(umgebung);
        var kopf = turnierliste.TurnierkopfVm;
        kopf.Variante = "geändert";

        _halt.Anhalten(DETAIL);
        var abbrechen = kopf.AbbrechenCommand.ExecuteAsync(null);
        await _halt.Erreicht;
        kopf.EingabeGesperrt.Should().BeTrue();

        _halt.Freigeben();
        await abbrechen;
        kopf.EingabeGesperrt.Should().BeFalse();
    }

    [Fact]
    public async Task NeuesTurnier_ListeScheitert_ZweitesSpeichernLegtKeinZweitesAn()
    {
        using var umgebung = Umgebung();
        var turnierliste = await OeffnenAsync(umgebung);
        var kopf = turnierliste.TurnierkopfVm;
        kopf.NeuCommand.Execute(null);
        (kopf.Name, kopf.SaisonOderJahr) = ("Neues Turnier", "2028");

        _halt.Anhalten(LISTE);
        await kopf.SpeichernCommand.ExecuteAsync(null);
        await _halt.Erreicht;
        _halt.Scheitern();
        await TurnierlisteViewModelTests.HintergrundAbwartenAsync(turnierliste);
        kopf.IstNeuModus.Should().BeFalse();

        kopf.Variante = "nachgetragen";
        await kopf.SpeichernCommand.ExecuteAsync(null);
        await TurnierlisteViewModelTests.HintergrundAbwartenAsync(turnierliste);

        umgebung.Kontext.TurnierInstanzen.Where(i => i.Name == "Neues Turnier")
            .Should().ContainSingle().Which.Variante.Should().Be("nachgetragen");
    }

    [Fact]
    public async Task Neu_WaehrendDesNeuladens_ZeigtDanachEinLeeresFormular()
    {
        using var umgebung = Umgebung();
        var turnierliste = await OeffnenAsync(umgebung);
        var kopf = turnierliste.TurnierkopfVm;
        kopf.Variante = "geändert";

        _halt.Anhalten(LISTE);
        await kopf.SpeichernCommand.ExecuteAsync(null);
        await _halt.Erreicht;
        // „Neu“ wartet auf alle Reiter; bis dahin darf keine Eingabe ins alte Turnier gehen
        List<bool> neuModusBeimEntsperren = [];
        kopf.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(TurnierkopfViewModel.EingabeGesperrt) && !kopf.EingabeGesperrt)
                neuModusBeimEntsperren.Add(kopf.IstNeuModus);
        };
        var neu = kopf.NeuCommand.ExecuteAsync(null);
        _halt.Freigeben();
        await neu;
        await TurnierlisteViewModelTests.HintergrundAbwartenAsync(turnierliste);

        neuModusBeimEntsperren.Should().Equal([true], "frei erst mit dem leeren Formular");
        kopf.IstNeuModus.Should().BeTrue();
        kopf.Name.Should().BeEmpty();
        kopf.Variante.Should().BeEmpty();
    }

    private static List<bool> Aufzeichnen(TurnierkopfViewModel kopf)
    {
        List<bool> verlauf = [];
        kopf.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(TurnierkopfViewModel.EingabeGesperrt)) verlauf.Add(kopf.EingabeGesperrt);
        };
        return verlauf;
    }

    private ViewModelUmgebung Umgebung() => new(dienste => dienste.AddScoped(sp => AngehalteneAbfrage.Als<ITurnierInstanzRepository>(
        ActivatorUtilities.CreateInstance<TurnierInstanzRepository>(sp), _halt)));

    private static Task<TurnierlisteViewModel> OeffnenAsync(ViewModelUmgebung umgebung) =>
        TurnierlisteViewModelTests.OeffnenAsync(umgebung, Daten);

    private static void Daten(TurnierverwaltungDbContext ctx)
    {
        var regelwerk = RegelwerkMitVerfahren(ctx, "Standard");
        Turnier(ctx, regelwerk);
        Turnier(ctx, regelwerk, ANDERES);
    }
}
