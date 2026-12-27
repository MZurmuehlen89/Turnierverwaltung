using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Menüwechsel von der Seite Länder &amp; Verbände mit Änderungen in ihren Reitern (#833), über den echten
/// <see cref="NavigationService"/>.</summary>
public class LaenderUndVerbaendeVerlassenTests
{
    private const int LAENDER = 0;
    private const int VERBAENDE = 1;

    private sealed class ZielSeite : ViewModelBase;

    [Fact]
    public async Task Speichern_BeideReiterGeaendert_SpeichertBeideUndWechselt()
    {
        using var umgebung = new ViewModelUmgebung();
        var (navigation, seite) = await SeiteOeffnenAsync(umgebung, UngespeichertAntwort.Speichern);
        seite.LandEditor.Name = "Germany";
        seite.VerbandEditor.Name = "Europa-Verband";

        await navigation.NavigiereZuAsync<ZielSeite>();

        navigation.AktuellesViewModel.Should().BeOfType<ZielSeite>();
        umgebung.Dialog.Rueckfragen.Should().Be(1);
        umgebung.Dialog.LetzterBereich.Should().Be("in den Reitern „Länder“ und „Verbände“");
        (await NamenAsync(umgebung)).Should().Be(("Germany", "Europa-Verband"));
    }

    [Fact]
    public async Task Speichern_NurInaktiverReiterGeaendert_SpeichertIhnUndWechselt()
    {
        using var umgebung = new ViewModelUmgebung();
        var (navigation, seite) = await SeiteOeffnenAsync(umgebung, UngespeichertAntwort.Speichern);
        seite.VerbandEditor.Name = "Europa-Verband";

        await navigation.NavigiereZuAsync<ZielSeite>();

        navigation.AktuellesViewModel.Should().BeOfType<ZielSeite>();
        umgebung.Dialog.LetzterBereich.Should().Be("im Reiter „Verbände“");
        (await NamenAsync(umgebung)).Should().Be(("Deutschland", "Europa-Verband"));
    }

    // #850: Der Befehl des anderen Reiters benutzt denselben DbContext, auch wenn die Befehlsleiste ihn nicht mehr zeigt
    [Fact]
    public async Task LoeschenImAnderenReiter_DerSeitenwechselWartetDarauf()
    {
        using var umgebung = new ViewModelUmgebung();
        var (navigation, seite) = await SeiteOeffnenAsync(umgebung, UngespeichertAntwort.Abbrechen);
        umgebung.Dialog.OffeneBestaetigung = new TaskCompletionSource<bool>();
        var loeschen = seite.LandEditor.LoeschenCommand.ExecuteAsync(null);
        seite.AktiverTabIndex = VERBAENDE;

        var wechsel = navigation.NavigiereZuAsync<ZielSeite>();

        loeschen.IsCompleted.Should().BeFalse();
        navigation.AktuellesViewModel.Should().BeSameAs(seite, "das Löschen läuft noch");
        umgebung.Dialog.OffeneBestaetigung.SetResult(false);
        await wechsel;
        navigation.AktuellesViewModel.Should().BeOfType<ZielSeite>();
    }

    [Fact]
    public async Task Speichern_PflichtfeldFehlt_BleibtUndZeigtDenReiter()
    {
        using var umgebung = new ViewModelUmgebung();
        var (navigation, seite) = await SeiteOeffnenAsync(umgebung, UngespeichertAntwort.Speichern);
        seite.LandEditor.Name = "Germany";
        seite.VerbandEditor.Name = "";

        await navigation.NavigiereZuAsync<ZielSeite>();

        navigation.AktuellesViewModel.Should().BeSameAs(seite);
        seite.AktiverTabIndex.Should().Be(VERBAENDE);
        seite.VerbandEditor.HatUngespeicherteAenderungen.Should().BeTrue();
    }

    [Fact]
    public async Task Speichern_Scheitert_BleibtUndZeigtDenReiterMitMeldung()
    {
        using var umgebung = new ViewModelUmgebung();
        var (navigation, seite) = await SeiteOeffnenAsync(umgebung, UngespeichertAntwort.Speichern);
        seite.LandEditor.Name = "Germany";
        seite.AktiverTabIndex = VERBAENDE;
        // Das Land verschwindet hinter dem Rücken der Seite: Speichern wirft.
        umgebung.Vorbereiten(ctx => ctx.Laender.RemoveRange(ctx.Laender));
        umgebung.Kontext.ChangeTracker.Clear();

        await navigation.NavigiereZuAsync<ZielSeite>();

        navigation.AktuellesViewModel.Should().BeSameAs(seite);
        seite.AktiverTabIndex.Should().Be(LAENDER);
        seite.LandEditor.Fehlermeldung.Should().NotBeNullOrEmpty();
    }

    [Theory]
    [InlineData(UngespeichertAntwort.Verwerfen, false)]
    [InlineData(UngespeichertAntwort.Abbrechen, true)]
    public async Task VerwerfenOderAbbrechen_GiltFuerBeideReiter(UngespeichertAntwort antwort, bool bleibt)
    {
        using var umgebung = new ViewModelUmgebung();
        var (navigation, seite) = await SeiteOeffnenAsync(umgebung, antwort);
        seite.LandEditor.Name = "Germany";
        seite.VerbandEditor.Name = "Europa-Verband";

        await navigation.NavigiereZuAsync<ZielSeite>();

        (navigation.AktuellesViewModel == seite).Should().Be(bleibt);
        umgebung.Dialog.Rueckfragen.Should().Be(1);
        seite.LandEditor.HatUngespeicherteAenderungen.Should().Be(bleibt);
        seite.VerbandEditor.HatUngespeicherteAenderungen.Should().Be(bleibt);
        (await NamenAsync(umgebung)).Should().Be(("Deutschland", "UEFA"));
    }

    // Die Ladeanzeige sperrt keine Klicks: Während die erste Klärung läuft, fragt ein zweiter Menüklick nicht noch einmal.
    [Fact]
    public async Task ZweiterMenueklickWaehrendDerKlaerung_FragtNichtErneut()
    {
        using var umgebung = new ViewModelUmgebung();
        var (navigation, seite) = await SeiteOeffnenAsync(umgebung, UngespeichertAntwort.Abbrechen);
        seite.LandEditor.Name = "Germany";
        umgebung.Dialog.OffeneRueckfrage = new TaskCompletionSource<UngespeichertAntwort>();

        var erster = navigation.NavigiereZuAsync<ZielSeite>();
        var zweiter = navigation.NavigiereZuAsync<ZielSeite>();

        zweiter.IsCompletedSuccessfully.Should().BeTrue("er bleibt ohne eigene Rückfrage");
        umgebung.Dialog.Rueckfragen.Should().Be(1);
        navigation.AktuellesViewModel.Should().BeSameAs(seite);

        umgebung.Dialog.OffeneRueckfrage.SetResult(UngespeichertAntwort.Speichern);
        await erster;

        navigation.AktuellesViewModel.Should().BeOfType<ZielSeite>();
        (await NamenAsync(umgebung)).Should().Be(("Germany", "UEFA"));
    }

    /// <summary>Öffnet die Seite über die Navigation; je Reiter ist ein Eintrag gewählt, aktiv ist „Länder“.</summary>
    private static async Task<(NavigationService Navigation, LaenderUndVerbaendeViewModel Seite)> SeiteOeffnenAsync(
        ViewModelUmgebung umgebung, UngespeichertAntwort antwort)
    {
        umgebung.Vorbereiten(ctx => ctx.Laender.Add(new Land
        {
            Name = "Deutschland", Kurzname = "D", FifaCode = "GER",
            Verband = new Verband { Name = "UEFA", Kurzname = "UEFA" },
        }));
        umgebung.Dialog.UngespeichertAntwort = antwort;
        var seite = umgebung.Erzeugen<LaenderUndVerbaendeViewModel>();
        var provider = new ServiceCollection()
            .AddScoped<ZielSeite>()
            .AddScoped(_ => seite)
            .BuildServiceProvider();
        var navigation = new NavigationService(provider.GetRequiredService<IServiceScopeFactory>(), umgebung.Dialog,
            NullLogger<NavigationService>.Instance);
        await navigation.NavigiereZuAsync<LaenderUndVerbaendeViewModel>();
        seite.LandEditor.AusgewaehltesLand = seite.LandEditor.Laender.Single();
        seite.VerbandEditor.AusgewaehlterVerband = seite.VerbandEditor.Verbaende.Single();
        return (navigation, seite);
    }

    // Aus der Datenbank, nicht aus den nachverfolgten Objekten
    private static async Task<(string Land, string Verband)> NamenAsync(ViewModelUmgebung umgebung) =>
        ((await umgebung.Kontext.Laender.AsNoTracking().SingleAsync()).Name,
         (await umgebung.Kontext.Verbaende.AsNoTracking().SingleAsync()).Name);
}
