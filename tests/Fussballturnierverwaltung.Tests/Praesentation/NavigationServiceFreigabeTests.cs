using FluentAssertions;
using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Tests.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>#794 K2: Die Freigabe des <see cref="NavigationService"/> (Ende einer Web-Sitzung) wartet auf eine laufende
/// Navigation. Ohne Warten gab sie den Scope der Seite mitten im Laden frei, und deren Abfrage brach mit „Connection is
/// not open“ ab (Spike #789).</summary>
public class NavigationServiceFreigabeTests
{
    private static NavigationService Erstellen()
    {
        var provider = new ServiceCollection().AddSondenSeite().BuildServiceProvider();
        return new NavigationService(provider.GetRequiredService<IServiceScopeFactory>(), new DialogAttrappe(),
            NullLogger<NavigationService>.Instance);
    }

    [Fact]
    public async Task Freigabe_WaehrendDesLadens_WartetBisDieSeiteGeladenIst()
    {
        var navigation = Erstellen();
        var laden = new TaskCompletionSource();
        var navigieren = navigation.NavigiereZuAsync<SondenSeite>(s => s.Laden = laden);
        var seite = (SondenSeite)navigation.AktuellesViewModel!;

        var freigabe = navigation.DisposeAsync().AsTask();

        freigabe.IsCompleted.Should().BeFalse("die Seite lädt noch");
        seite.Sonde.Freigegeben.Should().BeFalse("ihr Scope wird noch gebraucht");

        laden.SetResult();
        await navigieren;
        await freigabe;

        seite.Sonde.Freigegeben.Should().BeTrue();
        seite.Aktivierungen.Should().Be(1);
    }

    // #850: nach dem Öffnen gestartete Ladevorgänge, z. B. ein Reiterwechsel kurz vor dem Schließen des Tabs
    [Fact]
    public async Task Freigabe_WartetAufDieLaufendeArbeitDerOffenenSeite()
    {
        var navigation = Erstellen();
        await navigation.NavigiereZuAsync<SondenSeite>();
        var seite = (SondenSeite)navigation.AktuellesViewModel!;
        var arbeit = new TaskCompletionSource();
        seite.Arbeit = arbeit.Task;

        var freigabe = navigation.DisposeAsync().AsTask();

        seite.Sonde.Freigegeben.Should().BeFalse("ihr Scope wird noch gebraucht");
        arbeit.SetResult();
        await freigabe;
        seite.Sonde.Freigegeben.Should().BeTrue();
    }

    [Fact]
    public async Task NachDerFreigabe_NavigiertNichtMehr()
    {
        var navigation = Erstellen();
        await navigation.NavigiereZuAsync<SondenSeite>();
        var seite = navigation.AktuellesViewModel;

        await navigation.DisposeAsync();
        await navigation.NavigiereZuAsync<SondenSeite>();

        navigation.AktuellesViewModel.Should().BeSameAs(seite);
    }

    [Fact]
    public async Task NavigationDieAufDieSperreWartet_LaeuftNachDerFreigabeNichtMehr()
    {
        var navigation = Erstellen();
        var laden = new TaskCompletionSource();
        var erste = navigation.NavigiereZuAsync<SondenSeite>(s => s.Laden = laden);
        var seite = navigation.AktuellesViewModel;
        var zweite = navigation.NavigiereZuAsync<SondenSeite>();

        var freigabe = navigation.DisposeAsync().AsTask();
        laden.SetResult();
        await Task.WhenAll(erste, zweite, freigabe);

        navigation.AktuellesViewModel.Should().BeSameAs(seite, "die wartende Navigation hätte eine Seite in einem neuen Scope geöffnet, den niemand mehr freigibt");
    }
}
