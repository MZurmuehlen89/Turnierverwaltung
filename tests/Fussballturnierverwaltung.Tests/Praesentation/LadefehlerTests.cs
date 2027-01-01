using FluentAssertions;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using static Fussballturnierverwaltung.Tests.Praesentation.ViewModelTestdaten;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>#835: Scheitert das Laden beim Turnierwechsel, darf weder der Stand des vorigen Turniers noch ein halb
/// geladener gespeichert werden.</summary>
public class LadefehlerTests
{
    private const string ANDERES = "Anderes Turnier";

    private bool _scheitert;

    [Theory]
    [InlineData(typeof(ITurnierInstanzRepository))]
    [InlineData(typeof(IUebergangsregelRepository))]
    public async Task Runden_NachGescheitertemWechsel_LaesstSichNichtsSpeichern(Type ausfallend)
    {
        using var umgebung = Umgebung(ausfallend);
        var (instanz, anderes) = ZweiTurniere(umgebung);
        var vm = umgebung.Erzeugen<RundenViewModel>();
        await vm.InstanzSetzenAsync(instanz);
        vm.IsDirty = true; // offene Änderung, die der Wechsel verwirft
        _scheitert = true;

        await vm.InstanzSetzenAsync(anderes);

        vm.Fehlermeldung.Should().Be(Nutzermeldung.UNERWARTET);
        vm.IstLadenGescheitert.Should().BeTrue();
        vm.Runden.Should().BeEmpty();
        vm.AusgewaehlteRunde.Should().BeNull();
        vm.HatUngespeicherteAenderungen.Should().BeFalse();
        vm.NeueRundeCommand.CanExecute(null).Should().BeFalse();
        vm.SpeichernCommand.CanExecute(null).Should().BeFalse();

        _scheitert = false;
        vm.IsDirty = true;
        await vm.SpeichernCommand.ExecuteAsync(null);

        umgebung.Kontext.TurnierRunden.Where(r => r.TurnierInstanzId == anderes.Id)
            .Select(r => r.Name).Should().Equal("Bleibt");

        await vm.InstanzSetzenAsync(anderes);

        vm.IstLadenGescheitert.Should().BeFalse();
        vm.Fehlermeldung.Should().BeNull();
        vm.Runden.Select(r => r.Name).Should().Equal("Bleibt");
        vm.NeueRundeCommand.CanExecute(null).Should().BeTrue();
    }

    [Theory]
    [InlineData(typeof(ITurnierInstanzRepository))]
    [InlineData(typeof(IVerbandsQuoteRepository))]
    public async Task Turnierkopf_NachGescheitertemLaden_LaesstSichNichtsSpeichern(Type ausfallend)
    {
        using var umgebung = Umgebung(ausfallend);
        var (instanz, anderes) = ZweiTurniere(umgebung);
        var vm = umgebung.Erzeugen<TurnierkopfViewModel>();
        await vm.StammdatenLadenAsync();
        await vm.InstanzSetzenAsync(instanz);
        _scheitert = true;

        await vm.InstanzSetzenAsync(anderes);

        vm.Fehlermeldung.Should().Be(Nutzermeldung.UNERWARTET);
        vm.FormularAktiv.Should().BeFalse();
        vm.ZeigtAuswahlHinweis.Should().BeFalse("das Turnier ist ja gewählt");

        _scheitert = false;
        vm.Name = "Umbenannt";
        vm.SpeichernCommand.CanExecute(null).Should().BeFalse();
        await vm.SpeichernCommand.ExecuteAsync(null);

        umgebung.Kontext.VerbandsQuoten.Count(q => q.TurnierInstanzId == anderes.Id).Should().Be(1);
        umgebung.Kontext.TurnierInstanzen.Single(i => i.Id == anderes.Id).Name.Should().Be(ANDERES);

        await vm.InstanzSetzenAsync(anderes);

        vm.FormularAktiv.Should().BeTrue();
        vm.Fehlermeldung.Should().BeNull();
        vm.Name.Should().Be(ANDERES);
        vm.Quoten.Offen.Should().BeTrue("das Turnier hat eine Quote");
    }

    private ViewModelUmgebung Umgebung(Type ausfallend) => new(dienste =>
    {
        if (ausfallend == typeof(ITurnierInstanzRepository))
            Umschaltbar<ITurnierInstanzRepository, TurnierInstanzRepository>(dienste);
        else if (ausfallend == typeof(IUebergangsregelRepository))
            Umschaltbar<IUebergangsregelRepository, UebergangsregelRepository>(dienste);
        else
            Umschaltbar<IVerbandsQuoteRepository, VerbandsQuoteRepository>(dienste);
    });

    private void Umschaltbar<TDienst, TEcht>(IServiceCollection dienste) where TDienst : class where TEcht : class, TDienst =>
        dienste.AddScoped(sp => AusfallendeAbfrage.Umschaltbar<TDienst>(
            ActivatorUtilities.CreateInstance<TEcht>(sp), () => _scheitert));

    /// <summary>Beide mit einer Runde, das zweite dazu mit einer Verbandsquote.</summary>
    private static (TurnierInstanz Erstes, TurnierInstanz Zweites) ZweiTurniere(ViewModelUmgebung umgebung)
    {
        umgebung.Vorbereiten(ctx =>
        {
            var regelwerk = RegelwerkMitVerfahren(ctx, "Standard");
            Turnier(ctx, regelwerk).Runden.Add(Finale("Endspiel"));
            var zweites = Turnier(ctx, regelwerk, ANDERES);
            zweites.Runden.Add(Finale("Bleibt"));
            zweites.VerbandsQuoten.Add(new VerbandsQuote { Verband = new Verband { Name = "Verband", Kurzname = "V" }, Anzahl = 2 });
        });
        var turniere = umgebung.Kontext.TurnierInstanzen;
        return (turniere.Single(i => i.Name == TURNIERNAME), turniere.Single(i => i.Name == ANDERES));
    }

    private static TurnierRunde Finale(string name) => new()
    {
        Name = name, Reihenfolge = 1, Rundenart = Rundenart.KoRunde, EingangsMannschaftsanzahl = 2, AusgangsMannschaftsanzahl = 1
    };
}
