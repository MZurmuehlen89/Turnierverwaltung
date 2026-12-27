using CommunityToolkit.Mvvm.Input;
using FluentAssertions;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Praesentation.Ribbon;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using System.Windows.Input;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Navigation mit ungespeicherten Änderungen (Speichern, Verwerfen, Abbrechen, gescheitertes Speichern) und die
/// Rückfrage vor dem Verlassen (#406). Ohne Mocking-Bibliothek: ein handgeschriebener Dialogdienst und zwei Seiten.</summary>
public class NavigationServiceTests
{
    private sealed class ZielSeite : ViewModelBase;
    private sealed class AndereSeite : ViewModelBase;

    /// <summary>Formular, dessen Speichern erst mit <see cref="Ende"/> fertig wird – oder dort scheitert.</summary>
    private sealed class LangsamesFormular : ViewModelBase, IHatUngespeicherteAenderungen, IRibbonAware
    {
        public LangsamesFormular() => SpeichernBefehl = new AsyncRelayCommand(async () =>
        {
            await Ende.Task;
            HatUngespeicherteAenderungen = false;
        });

        public TaskCompletionSource Ende { get; } = new();
        public bool HatUngespeicherteAenderungen { get; private set; } = true;
        public string RibbonTabTitel => "Formular";
        public ICommand? NeuBefehl => null;
        public ICommand? SpeichernBefehl { get; }
        public ICommand? AbbrechenBefehl => null;
        public ICommand? LoeschenBefehl => null;
    }

    private sealed class FormularSeite : ViewModelBase, IHatUngespeicherteAenderungen, IRibbonAware
    {
        private readonly bool _speichernGelingt;
        public FormularSeite(bool speichernGelingt = true, bool geaendert = true)
        {
            _speichernGelingt = speichernGelingt;
            HatUngespeicherteAenderungen = geaendert;
            SpeichernBefehl = new RelayCommand(() =>
            {
                Gespeichert++;
                if (_speichernGelingt) HatUngespeicherteAenderungen = false;
            });
        }

        public int Gespeichert { get; private set; }
        public bool HatUngespeicherteAenderungen { get; private set; }
        public string RibbonTabTitel => "Formular";
        public ICommand? NeuBefehl => null;
        public ICommand? SpeichernBefehl { get; }
        public ICommand? AbbrechenBefehl => null;
        public ICommand? LoeschenBefehl => null;
    }

    private sealed class BefehlsSeite(Task arbeit) : ViewModelBase, IRibbonAware
    {
        public string RibbonTabTitel => "Import";
        public ICommand? NeuBefehl { get; } = new AsyncRelayCommand(() => arbeit);
        public ICommand? SpeichernBefehl => null;
        public ICommand? AbbrechenBefehl => null;
        public ICommand? LoeschenBefehl => null;
    }

    private sealed class RueckfrageSeite(bool bleiben) : ViewModelBase, IVerlassenBestaetigen
    {
        public Task<bool> VerlassenBestaetigenAsync() => Task.FromResult(!bleiben);
    }

    private sealed class DialogAttrappe(UngespeichertAntwort antwort) : IDialogService
    {
        public int Rueckfragen { get; private set; }
        public UngespeichertAntwort Antwort { get; set; } = antwort;

        public Task<UngespeichertAntwort> UngespeicherteAenderungenAbfragenAsync(string? bereich = null)
        {
            Rueckfragen++;
            return Task.FromResult(Antwort);
        }

        public Task<bool> BestaetigenAsync(string titel, string nachricht, string bestaetigen = "Ja") =>
            throw new NotSupportedException();
        public Task<byte[]?> BilddateiWaehlenAsync() => throw new NotSupportedException();
        public Task<DateiQuelle?> CsvDateiOeffnenAsync() => throw new NotSupportedException();
        public Task<DateiZiel?> DateiSpeichernUnterAsync(string vorschlagsname, string erweiterungOhnePunkt, string dateiTypAnzeige)
            => throw new NotSupportedException();
        public Task AusVorlageErstellenAnzeigenAsync(AusVorlageErstellenViewModel viewModel) => throw new NotSupportedException();
        public Task TurnierAuswahlAnzeigenAsync(TurnierTabKoordinator tabKoordinator) => throw new NotSupportedException();
    }

    /// <summary>Baut den Dienst und öffnet <paramref name="offeneSeite"/> über die Navigation, damit sie die aktuelle ist.</summary>
    private static async Task<(NavigationService Service, DialogAttrappe Dialog)> MitOffenerSeiteAsync(
        ViewModelBase offeneSeite, UngespeichertAntwort antwort = UngespeichertAntwort.Abbrechen)
    {
        var provider = new ServiceCollection()
            .AddScoped<ZielSeite>()
            .AddScoped<AndereSeite>()
            .AddScoped<ViewModelBase>(_ => offeneSeite)
            .BuildServiceProvider();
        var dialog = new DialogAttrappe(antwort);
        var service = new NavigationService(provider.GetRequiredService<IServiceScopeFactory>(), dialog, NullLogger<NavigationService>.Instance);
        await service.NavigiereZuAsync<ViewModelBase>();
        return (service, dialog);
    }

    [Fact]
    public async Task OhneUngespeicherteAenderungen_NavigiertOhneRueckfrage()
    {
        var (service, dialog) = await MitOffenerSeiteAsync(new FormularSeite(geaendert: false));

        await service.NavigiereZuAsync<ZielSeite>();

        dialog.Rueckfragen.Should().Be(0);
        service.AktuellesViewModel.Should().BeOfType<ZielSeite>();
    }

    [Fact]
    public async Task Speichern_SpeichertUndNavigiertDanach()
    {
        var formular = new FormularSeite();
        var (service, dialog) = await MitOffenerSeiteAsync(formular, UngespeichertAntwort.Speichern);

        await service.NavigiereZuAsync<ZielSeite>();

        dialog.Rueckfragen.Should().Be(1);
        formular.Gespeichert.Should().Be(1);
        service.AktuellesViewModel.Should().BeOfType<ZielSeite>();
    }

    [Fact]
    public async Task Verwerfen_NavigiertOhneZuSpeichern()
    {
        var formular = new FormularSeite();
        var (service, _) = await MitOffenerSeiteAsync(formular, UngespeichertAntwort.Verwerfen);

        await service.NavigiereZuAsync<ZielSeite>();

        formular.Gespeichert.Should().Be(0);
        service.AktuellesViewModel.Should().BeOfType<ZielSeite>();
    }

    [Fact]
    public async Task Abbrechen_BleibtAufDerSeiteUndSpeichertNicht()
    {
        var formular = new FormularSeite();
        var (service, _) = await MitOffenerSeiteAsync(formular, UngespeichertAntwort.Abbrechen);

        await service.NavigiereZuAsync<ZielSeite>();

        formular.Gespeichert.Should().Be(0);
        service.AktuellesViewModel.Should().BeSameAs(formular);
    }

    [Fact]
    public async Task GescheitertesSpeichern_BleibtAufDerSeite()
    {
        // Validierungsfehler: Der Befehl läuft, die Änderungen bleiben ungespeichert — der Kontext darf nicht verloren gehen.
        var formular = new FormularSeite(speichernGelingt: false);
        var (service, _) = await MitOffenerSeiteAsync(formular, UngespeichertAntwort.Speichern);

        await service.NavigiereZuAsync<ZielSeite>();

        formular.Gespeichert.Should().Be(1);
        service.AktuellesViewModel.Should().BeSameAs(formular);
    }

    [Fact]
    public async Task RueckfrageVorDemVerlassen_BleibenHaeltDieNavigationAuf()
    {
        var seite = new RueckfrageSeite(bleiben: true);
        var (service, _) = await MitOffenerSeiteAsync(seite);

        await service.NavigiereZuAsync<ZielSeite>();

        service.AktuellesViewModel.Should().BeSameAs(seite);
    }

    // Die Ladeanzeige sperrt keine Klicks, und jeder Menüeintrag hat seinen eigenen Befehl (#839).
    [Fact]
    public async Task ZweiteNavigationWaehrendDesSpeicherns_BleibtOhneWirkung()
    {
        var formular = new LangsamesFormular();
        var (service, dialog) = await MitOffenerSeiteAsync(formular, UngespeichertAntwort.Speichern);

        var erste = service.NavigiereZuAsync<ZielSeite>();
        dialog.Antwort = UngespeichertAntwort.Verwerfen;
        await service.NavigiereZuAsync<AndereSeite>();

        dialog.Rueckfragen.Should().Be(1);
        service.AktuellesViewModel.Should().BeSameAs(formular);

        formular.Ende.SetResult();
        await erste;
        service.AktuellesViewModel.Should().BeOfType<ZielSeite>();
    }

    [Fact]
    public async Task NachGescheiterterKlaerung_FragtDerNaechsteMenueklickWieder()
    {
        var formular = new LangsamesFormular();
        var (service, dialog) = await MitOffenerSeiteAsync(formular, UngespeichertAntwort.Speichern);
        formular.Ende.SetException(new InvalidOperationException("Speichern scheitert"));
        await service.Invoking(s => s.NavigiereZuAsync<ZielSeite>()).Should().ThrowAsync<InvalidOperationException>();

        dialog.Antwort = UngespeichertAntwort.Abbrechen;
        await service.NavigiereZuAsync<ZielSeite>();
        dialog.Antwort = UngespeichertAntwort.Verwerfen;
        await service.NavigiereZuAsync<ZielSeite>();

        dialog.Rueckfragen.Should().Be(3);
        service.AktuellesViewModel.Should().BeOfType<ZielSeite>();
    }

    // ── Laufende Arbeit der offenen Seite (#850) ──────────────────────────────

    // Ein Import oder Löschen läuft weiter, während ein Menüpunkt gewählt wird: Der DbContext gehört ihm bis zum Ende.
    [Fact]
    public async Task LaufenderBefehl_DerSeitenwechselWartetDarauf_AuchWennErScheitert()
    {
        var ende = new TaskCompletionSource();
        var seite = new BefehlsSeite(ende.Task);
        var (service, _) = await MitOffenerSeiteAsync(seite);
        var import = ((IAsyncRelayCommand)seite.NeuBefehl!).ExecuteAsync(null);

        var wechsel = service.NavigiereZuAsync<ZielSeite>();

        service.AktuellesViewModel.Should().BeSameAs(seite, "der Befehl läuft noch");
        ende.SetException(new InvalidOperationException("Import scheitert"));
        await wechsel;
        service.AktuellesViewModel.Should().BeOfType<ZielSeite>();
        await import.Invoking(i => i).Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task SchutzDerSeite_LeerlaufWartetAuchAufEingereihteVorgaenge()
    {
        var schutz = new DbContextReentrancySchutz();
        var erster = new TaskCompletionSource();
        var zweiter = new TaskCompletionSource();
        var dritter = new TaskCompletionSource();
        var laden = schutz.AusfuehrenAsync(async () =>
        {
            await erster.Task;
            _ = schutz.AusfuehrenAsync(() => dritter.Task);
        });
        _ = schutz.AusfuehrenAsync(() => zweiter.Task);
        var leerlauf = schutz.LeerlaufAbwartenAsync();

        erster.SetResult();
        await laden;
        leerlauf.IsCompleted.Should().BeFalse("der zweite Vorgang war schon eingereiht");
        zweiter.SetResult();
        await Task.Delay(50, TestContext.Current.CancellationToken);
        leerlauf.IsCompleted.Should().BeFalse("der dritte kam während des Wartens dazu");
        dritter.SetResult();

        await leerlauf;
    }

    [Theory]
    [InlineData(typeof(TurnierlisteViewModel))]
    [InlineData(typeof(TurnierdurchfuehrungViewModel))]
    public async Task ReiterSeiten_WartenAufDenGemeinsamenSchutz(Type typ)
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = (ViewModelBase)umgebung.Erzeugen(typ);
        var koordinator = seite is TurnierlisteViewModel t ? t.TabKoordinator : ((TurnierdurchfuehrungViewModel)seite).TabKoordinator;
        var laden = await koordinator.DbContextSchutz.BetretenAsync();

        var arbeit = seite.LaufendeArbeitAbwartenAsync();

        arbeit.IsCompleted.Should().BeFalse();
        laden.Dispose();
        await arbeit;
    }
}
