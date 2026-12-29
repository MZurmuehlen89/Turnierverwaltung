using System.Collections.ObjectModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fussballturnierverwaltung.Application.Diagnose;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Praesentation.Helpers;
using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Praesentation.Ribbon;
using Microsoft.Extensions.Logging;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Seite „Anmeldeprotokoll“ (#846), nur für den App-Administrator: die neuesten Einträge zuerst, ältere auf Wunsch.</summary>
public partial class AnmeldeprotokollViewModel(
    AnmeldeprotokollService service, TimeProvider zeit, ILogger<AnmeldeprotokollViewModel> logger)
    : ViewModelBase, IRibbonAware, IHatBereichsbild
{
    // Ein zweiter Klick auf „Ältere laden“ startete sonst eine zweite Abfrage auf demselben DbContext
    private readonly DbContextReentrancySchutz _schutz = new();

    [ObservableProperty] private bool _istLadend;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(MehrLadenCommand))]
    private bool _hatMehr;

    public ObservableCollection<AnmeldeprotokollZeile> Eintraege { get; } = [];

    public bool IstLeer => !IstLadend && Eintraege.Count == 0;

    // ── IRibbonAware ──────────────────────────────
    public string RibbonTabTitel => "Anmeldeprotokoll";
    public string? Bereichsbild => "bereich-wartung";
    public ICommand? NeuBefehl => null;
    public ICommand? SpeichernBefehl => null;
    public ICommand? AbbrechenBefehl => null;
    public ICommand? LoeschenBefehl => null;
    public bool HatStandardAktionen => false;
    public bool HatLoeschenAktion => false;

    public override Task LaufendeArbeitAbwartenAsync() => _schutz.LeerlaufAbwartenAsync();

    public override async Task AktivierenAsync()
    {
        IstLadend = true;
        OnPropertyChanged(nameof(IstLeer));
        try
        {
            using (await _schutz.BetretenAsync())
            {
                Eintraege.Clear();
                await SeiteAnhaengenAsync(null);
            }
        }
        finally
        {
            IstLadend = false;
            OnPropertyChanged(nameof(IstLeer));
        }
    }

    [RelayCommand(CanExecute = nameof(HatMehr))]
    private async Task MehrLaden()
    {
        using var vorgang = logger.Vorgang("Anmeldeprotokoll: ältere Einträge laden");
        using (await _schutz.BetretenAsync())
            await SeiteAnhaengenAsync(Eintraege.Count == 0 ? null : Eintraege[^1].Id);
    }

    private async Task SeiteAnhaengenAsync(int? vorId)
    {
        var seite = await service.SeiteAbrufenAsync(vorId);
        foreach (var eintrag in seite.Eintraege)
            Eintraege.Add(AnmeldeprotokollZeile.Von(eintrag, TimeZoneInfo.ConvertTimeFromUtc(eintrag.ZeitUtc, zeit.LocalTimeZone)));
        HatMehr = seite.HatMehr;
    }
}
