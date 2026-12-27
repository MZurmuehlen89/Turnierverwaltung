using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;
using Fussballturnierverwaltung.Infrastructure.Zugaenge;
using Microsoft.AspNetCore.DataProtection;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.Helpers;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Web.Sitzung;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Seite „Helfer-Zugänge“ (#658). Codes und PINs werden nie in Testmeldungen ausgegeben (K11).</summary>
public sealed class HelferZugaengeViewModelTests : IDisposable
{
    private readonly ViewModelUmgebung _umgebung = new();

    public HelferZugaengeViewModelTests()
    {
        _umgebung.Vorbereiten(kontext =>
        {
            kontext.Add(new TurnierInstanz { Id = 1, Name = "Sommerturnier", SaisonOderJahr = "2027" });
            kontext.Add(new TurnierInstanz { Id = 2, Name = "Winterturnier", SaisonOderJahr = "2027" });
        });
    }

    public void Dispose() => _umgebung.Dispose();

    [Fact]
    public async Task Code_DerErstNachDemVerbergenAnkommt_WirdNichtGezeigt()
    {
        var geheimnisse = new ZugangsGeheimnisse(new GeheimnisSchutz(new EphemeralDataProtectionProvider()));
        var zugang = new Benutzerkonto { Name = "Feld 1" };
        geheimnisse.NeuVergeben(zugang, []);
        var ablage = new WartendeAblage();
        var service = new BenutzerkontoService(ablage, geheimnisse, new BenutzerkontoValidator(), new HostBenutzer(), TimeProvider.System);
        var code = new ZugangCodeViewModel(service, new ServerAdresseAttrappe());

        var zeigen = code.ZeigenAsync(1);
        code.Verbergen();
        ablage.Antwort.SetResult(zugang);
        await zeigen;

        code.IstSichtbar.Should().BeFalse();
        (code.QrPng is null).Should().BeTrue();
    }

    /// <summary>Antwortet erst, wenn der Test es will.</summary>
    private sealed class WartendeAblage : IBenutzerkontoRepository
    {
        public TaskCompletionSource<Benutzerkonto?> Antwort { get; } = new();

        public Task<Benutzerkonto?> FindenAsync(int id, CancellationToken ct = default) => Antwort.Task;

        public Task<IReadOnlyList<Benutzerkonto>> AlleAsync(CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task HinzufuegenAsync(Benutzerkonto konto, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<T?> AendernAsync<T>(int id, Func<Benutzerkonto, T> aendern, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task LoeschenAsync(int id, Action<Benutzerkonto> pruefen, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<bool> AendernOhneTurniereAsync(int id, Action<Benutzerkonto> aendern, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }

    private async Task<HelferZugaengeViewModel> SeiteAsync()
    {
        var seite = _umgebung.Erzeugen<HelferZugaengeViewModel>();
        await seite.AktivierenAsync();
        seite.GewaehltesTurnier = seite.Turniere.Single(t => t.Id == 1);
        return seite;
    }

    private static async Task AnlegenAsync(HelferZugaengeViewModel seite, string bezeichnung)
    {
        await seite.NeuCommand.ExecuteAsync(null);
        seite.Formular.Bezeichnung = bezeichnung;
        await seite.SpeichernCommand.ExecuteAsync(null);
    }

    [Fact]
    public async Task Neu_SchlaegtEineFristVor_UndSpeichernLegtAn()
    {
        var seite = await SeiteAsync();

        await seite.NeuCommand.ExecuteAsync(null);

        seite.Formular.Aktiv.Should().BeTrue();
        seite.Formular.FristZeit.Should().Be("23:59");
        seite.SpeichernCommand.CanExecute(null).Should().BeFalse("die Bezeichnung fehlt noch");

        seite.Formular.Bezeichnung = "Feld 1 – Anna";
        await seite.SpeichernCommand.ExecuteAsync(null);

        seite.Fehlermeldung.Should().BeNull();
        var zeile = seite.Zugaenge.Should().ContainSingle().Subject;
        zeile.Bezeichnung.Should().Be("Feld 1 – Anna");
        zeile.ZustandText.Should().Be("Nicht angemeldet");
        seite.Ausgewaehlt.Should().Be(zeile);
        seite.HatUngespeicherteAenderungen.Should().BeFalse();
    }

    [Fact]
    public async Task GleicheBezeichnungen_BleibenUnterscheidbar()
    {
        var seite = await SeiteAsync();

        await AnlegenAsync(seite, "Feld 1");
        await AnlegenAsync(seite, "Feld 1");

        seite.Zugaenge.Select(z => z.ToString()).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public async Task Umbenennen_BehaeltDieFristUndDenCode()
    {
        var seite = await SeiteAsync();
        await AnlegenAsync(seite, "Feld 1");
        await seite.CodeZeigenCommand.ExecuteAsync(null);
        string pin = seite.Code.Pin!;
        var frist = seite.Ausgewaehlt!.GueltigBis;

        seite.Formular.Bezeichnung = "Feld 2";
        await seite.SpeichernCommand.ExecuteAsync(null);

        seite.Ausgewaehlt.Bezeichnung.Should().Be("Feld 2");
        seite.Ausgewaehlt.GueltigBis.Should().Be(frist);
        await seite.CodeZeigenCommand.ExecuteAsync(null);
        (seite.Code.Pin == pin).Should().BeTrue("der Code gilt weiter");
    }

    [Fact]
    public async Task UnlesbareUhrzeit_SperrtSpeichern()
    {
        var seite = await SeiteAsync();
        await seite.NeuCommand.ExecuteAsync(null);
        seite.Formular.Bezeichnung = "Feld 1";

        seite.Formular.FristZeit = "halb zehn";

        seite.Formular.Fehler.Should().ContainSingle();
        seite.SpeichernCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task CodeZeigen_ZeigtPinUndQrCode_UndDerWechselVerbirgtBeides()
    {
        var seite = await SeiteAsync();
        await AnlegenAsync(seite, "Feld 1");

        await seite.CodeZeigenCommand.ExecuteAsync(null);

        (seite.Code.Pin?.Length == ZugangsGeheimnisse.PIN_LAENGE).Should().BeTrue();
        seite.Code.QrPng.Should().NotBeNullOrEmpty();

        seite.Ausgewaehlt = null;

        seite.Code.IstSichtbar.Should().BeFalse();
        seite.Code.QrPng.Should().BeNull();
    }

    [Fact]
    public async Task CodeZeigen_OhneServer_ZeigtNurDiePinUndSagtWarum()
    {
        _umgebung.Server.Adresse = null;
        var seite = await SeiteAsync();
        await AnlegenAsync(seite, "Feld 1");

        await seite.CodeZeigenCommand.ExecuteAsync(null);

        seite.Code.IstSichtbar.Should().BeTrue();
        seite.Code.QrPng.Should().BeNull();
        seite.Code.Hinweis.Should().Contain("Web-Zugang");
    }

    [Fact]
    public async Task Sperren_FragtNach_UndEntsperrenNicht()
    {
        var seite = await SeiteAsync();
        await AnlegenAsync(seite, "Feld 1");

        _umgebung.Dialog.BestaetigenAntwort = false;
        await seite.SperreUmschaltenCommand.ExecuteAsync(null);
        seite.Ausgewaehlt!.Zustand.Should().Be(BenutzerZustand.NichtAngemeldet);

        _umgebung.Dialog.BestaetigenAntwort = true;
        await seite.SperreUmschaltenCommand.ExecuteAsync(null);
        seite.Ausgewaehlt.Zustand.Should().Be(BenutzerZustand.Deaktiviert);
        seite.RibbonZusatzGruppen[0].Aktionen[0].Header.Should().Be("Entsperren");

        int rueckfragen = _umgebung.Dialog.Bestaetigungen.Count;
        await seite.SperreUmschaltenCommand.ExecuteAsync(null);
        seite.Ausgewaehlt.Zustand.Should().Be(BenutzerZustand.NichtAngemeldet);
        _umgebung.Dialog.Bestaetigungen.Should().HaveCount(rueckfragen);
    }

    [Fact]
    public async Task UngespeicherteEingaben_SperrenSperrenUndNeuenCode()
    {
        var seite = await SeiteAsync();
        await AnlegenAsync(seite, "Feld 1");

        seite.Formular.Bezeichnung = "Feld 2";

        seite.SperreUmschaltenCommand.CanExecute(null).Should().BeFalse();
        seite.NeuerCodeCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task NeuerCode_FragtNach_UndZeigtDenNeuen()
    {
        var seite = await SeiteAsync();
        await AnlegenAsync(seite, "Feld 1");
        await seite.CodeZeigenCommand.ExecuteAsync(null);
        string alt = seite.Code.Pin!;
        _umgebung.Dialog.BestaetigenAntwort = true;

        await seite.NeuerCodeCommand.ExecuteAsync(null);

        seite.Code.IstSichtbar.Should().BeTrue();
        (seite.Code.Pin == alt).Should().BeFalse();
    }

    [Fact]
    public async Task Loeschen_FragtNach()
    {
        var seite = await SeiteAsync();
        await AnlegenAsync(seite, "Feld 1");

        _umgebung.Dialog.BestaetigenAntwort = false;
        await seite.LoeschenCommand.ExecuteAsync(null);
        seite.Zugaenge.Should().ContainSingle();

        _umgebung.Dialog.BestaetigenAntwort = true;
        await seite.LoeschenCommand.ExecuteAsync(null);
        seite.Zugaenge.Should().BeEmpty();
        seite.Formular.Aktiv.Should().BeFalse();
    }

    [Fact]
    public async Task Turnierwechsel_ZeigtNurDessenZugaenge()
    {
        var seite = await SeiteAsync();
        await AnlegenAsync(seite, "Feld 1");

        seite.GewaehltesTurnier = seite.Turniere.Single(t => t.Id == 2);

        seite.Zugaenge.Should().BeEmpty();
        seite.Formular.Aktiv.Should().BeFalse();
    }

    /// <summary>#847: Nach dem Löschen eines Turniers bleiben seine Benutzer angemeldet; sie müssen erreichbar bleiben.</summary>
    [Fact]
    public async Task BenutzerOhneTurnier_LaesstSichWeiterSperren()
    {
        _umgebung.Vorbereiten(kontext => kontext.Add(new Benutzerkonto { Id = 9, Name = "Anna" }));
        var seite = await SeiteAsync();
        _umgebung.Dialog.BestaetigenAntwort = true;

        seite.Ausgewaehlt = seite.Zugaenge.Should().ContainSingle().Subject;
        await seite.SperreUmschaltenCommand.ExecuteAsync(null);

        seite.Ausgewaehlt!.Zustand.Should().Be(BenutzerZustand.Deaktiviert);
    }

    [Fact]
    public async Task TurnierwechselMitSpeichern_SpeichertImAltenTurnier()
    {
        var seite = await SeiteAsync();
        await seite.NeuCommand.ExecuteAsync(null);
        seite.Formular.Bezeichnung = "Feld 1";
        _umgebung.Dialog.UngespeichertAntwort = UngespeichertAntwort.Speichern;

        seite.GewaehltesTurnier = seite.Turniere.Single(t => t.Id == 2);

        seite.Zugaenge.Should().BeEmpty("die Liste zeigt das neue Turnier");
        seite.GewaehltesTurnier = seite.Turniere.Single(t => t.Id == 1);
        seite.Zugaenge.Should().ContainSingle();
    }

    [Fact]
    public async Task TurnierwechselMitAbbrechen_BleibtBeimAltenTurnier()
    {
        var seite = await SeiteAsync();
        await seite.NeuCommand.ExecuteAsync(null);
        _umgebung.Dialog.UngespeichertAntwort = UngespeichertAntwort.Abbrechen;

        seite.GewaehltesTurnier = seite.Turniere.Single(t => t.Id == 2);

        seite.GewaehltesTurnier.Id.Should().Be(1);
        seite.Formular.Aktiv.Should().BeTrue();
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Menue_BietetDieSeiteNurDemAdministratorAn(bool administrator, bool erwartet)
    {
        var benutzer = new SitzungsBenutzer();
        benutzer.Setzen(administrator ? Benutzer.Administrator : Benutzer.Helfer(1, "Feld 1"));
        var navigation = new NavigationService(_umgebung.Erzeugen<IServiceScopeFactory>(), _umgebung.Dialog,
            NullLogger<NavigationService>.Instance);
        var menue = new MainViewModel(navigation, new ThemeService(new HellSpeicher()),
            new WebNavigationsMenue(), benutzer);

        var eintraege = menue.NavigationsGruppen.SelectMany(g => g.Eintraege);

        eintraege.Any(e => e.ZielTyp == typeof(HelferZugaengeViewModel)).Should().Be(erwartet);
        eintraege.Should().Contain(e => e.ZielTyp == typeof(TurnierlisteViewModel));
    }

    private sealed class HellSpeicher : IThemeSpeicher
    {
        public ThemeModus Laden() => ThemeModus.Hell;
        public void Speichern(ThemeModus modus) { }
    }
}
