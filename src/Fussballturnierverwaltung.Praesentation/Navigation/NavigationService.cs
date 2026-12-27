using Fussballturnierverwaltung.Application.Diagnose;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.Helpers;
using Fussballturnierverwaltung.Praesentation.Ribbon;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Fussballturnierverwaltung.Praesentation.Navigation;

/// <summary>Öffnet Seiten, je in einem eigenen DI-Scope. <see cref="DisposeAsync"/> (#794) gibt den Scope der offenen
/// Seite frei, aber erst, wenn eine laufende Navigation fertig ist: Im Web endet eine Sitzung, wenn der Browser-Tab
/// schließt, auch mitten im Laden einer Seite. Ohne Warten brach deren Abfrage mit „Connection is not open“ ab (Spike
/// #789). In WinUI ist der Dienst ein Singleton und wird nie freigegeben.</summary>
public class NavigationService : INavigationService, IAsyncDisposable
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IDialogService _dialogService;
    private readonly ILogger<NavigationService> _logger;
    private readonly SemaphoreSlim _navigationLock = new(1, 1);
    private IServiceScope? _aktiverScope;
    private bool _klaerungLaeuft;
    private bool _freigegeben;

    public ViewModelBase? AktuellesViewModel { get; private set; }
    public event EventHandler? AktuellesViewModelGeaendert;

    public NavigationService(IServiceScopeFactory scopeFactory, IDialogService dialogService,
                             ILogger<NavigationService> logger)
    {
        _scopeFactory = scopeFactory;
        _dialogService = dialogService;
        _logger = logger;
    }

    public async Task NavigiereZuAsync<TViewModel>(Action<TViewModel>? konfigurator = null) where TViewModel : ViewModelBase
    {
        if (_freigegeben || !await KlaerenAsync()) return;

        Ablaufprotokoll.Bedienung($"Menü → {typeof(TViewModel).Name}");

        // Navigation muss serialisiert werden: NavigiereZuAsync wird pro Klick direkt aus einem
        // RelayCommand aufgerufen. Ohne Sperre disposed ein schnell aufeinanderfolgender zweiter
        // Aufruf _aktiverScope, während der erste noch in vm.AktivierenAsync() (DB-Zugriff über
        // genau dieses Scope) hängt — die noch laufende Abfrage bricht dann mit "Verbindung ist
        // geschlossen" ab, sobald sie nach dem Dispose fortgesetzt wird.
        await _navigationLock.WaitAsync();
        try
        {
            // Die Freigabe kam, während diese Navigation auf die Sperre wartete
            if (_freigegeben) return;
            // Reiter- und Turnierwechsel laden, ohne dass die Navigation davon weiß: Die Freigabe des DbContext mitten
            // in einer Abfrage scheitert, und der Menübefehl mit ihr (#850)
            if (AktuellesViewModel is { } offeneSeite) await offeneSeite.LaufendeArbeitAbwartenAsync();
            _aktiverScope?.Dispose();
            _aktiverScope = _scopeFactory.CreateScope();
            var vm = _aktiverScope.ServiceProvider.GetRequiredService<TViewModel>();
            konfigurator?.Invoke(vm);
            AktuellesViewModel = vm;
            AktuellesViewModelGeaendert?.Invoke(this, EventArgs.Empty);

            // Das Laden der Seite als Vorgang führen: Ladeanzeige und der Ladezustand für GUI-Tests („Bereit“)
            // folgen nur offenen Vorgängen. Ohne ihn galt eine Seite als geladen, solange ihr AktivierenAsync
            // Daten ohne eigenen Vorgang holte – auf dem langsameren CI-Runner griffen Tests dann zu früh zu (#525)
            using var vorgang = _logger.Vorgang($"Seite öffnen: {typeof(TViewModel).Name}");
            await vm.AktivierenAsync();
        }
        finally
        {
            _navigationLock.Release();
        }
    }

    /// <summary>Gibt den Scope der offenen Seite frei, sobald eine laufende Navigation fertig ist; danach bewirkt
    /// <see cref="NavigiereZuAsync{TViewModel}"/> nichts mehr.</summary>
    public async ValueTask DisposeAsync()
    {
        if (_freigegeben) return;
        _freigegeben = true;
        await _navigationLock.WaitAsync();
        try
        {
            // Endet auch bei offenem Dialog: Der gilt mit dem Ende der Sitzung als abgebrochen
            if (AktuellesViewModel is { } offeneSeite) await offeneSeite.LaufendeArbeitAbwartenAsync();
            if (_aktiverScope is IAsyncDisposable asynchron) await asynchron.DisposeAsync();
            else _aktiverScope?.Dispose();
            _aktiverScope = null;
        }
        finally
        {
            _navigationLock.Release();
        }
        GC.SuppressFinalize(this);
    }

    // Die Ladeanzeige sperrt keine Klicks, und jeder Menüeintrag hat seinen eigenen Befehl: Ein zweiter Klick während der
    // Klärung bleibt ohne Wirkung. Er fragte sonst erneut und könnte mitten im Speichern den Scope freigeben (#839).
    private async Task<bool> KlaerenAsync()
    {
        if (_klaerungLaeuft) return false;

        _klaerungLaeuft = true;
        try
        {
            return await DarfWegnavigierenAsync();
        }
        finally { _klaerungLaeuft = false; }
    }

    private async Task<bool> DarfWegnavigierenAsync()
    {
        if (AktuellesViewModel is IVerlassenBestaetigen verlassen && !await verlassen.VerlassenBestaetigenAsync())
            return false;

        if (AktuellesViewModel is not IHatUngespeicherteAenderungen { HatUngespeicherteAenderungen: true })
            return true;

        var antwort = await _dialogService.UngespeicherteAenderungenAbfragenAsync();

        if (antwort == UngespeichertAntwort.Abbrechen) return false;

        if (antwort == UngespeichertAntwort.Speichern && AktuellesViewModel is IRibbonAware { SpeichernBefehl: { } speichern })
        {
            if (speichern is CommunityToolkit.Mvvm.Input.IAsyncRelayCommand asyncSpeichern)
            {
                if (asyncSpeichern.CanExecute(null))
                    await asyncSpeichern.ExecuteAsync(null);
            }
            else if (speichern.CanExecute(null))
            {
                speichern.Execute(null);
            }

            // Speichern kann an Validierungsfehlern scheitern (Fehlermeldung bleibt im
            // ViewModel sichtbar) — in dem Fall nicht wegnavigieren, sonst geht der Kontext verloren.
            if (AktuellesViewModel is IHatUngespeicherteAenderungen { HatUngespeicherteAenderungen: true })
                return false;
        }

        return true;
    }
}
