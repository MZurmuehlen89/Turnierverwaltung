using Bunit;
using CommunityToolkit.Mvvm.Input;
using FluentAssertions;
using Fussballturnierverwaltung.Web.Bindung;
using Microsoft.AspNetCore.Components.Rendering;
using System.Collections.ObjectModel;
using System.ComponentModel;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#794: Die Komponentenbasis zeichnet nach Änderungen im ViewModel neu – gebündelt, auch aus fremden Threads
/// – und meldet sich beim Entfernen ab.</summary>
public class VmKomponenteTests
{
    [Fact]
    public async Task VieleAenderungenInEinemBefehl_ZeichnenEinmal()
    {
        await using var kontext = new BunitContext();
        var vm = new ZaehlViewModel();
        var komponente = kontext.Render<ZaehlKomponente>(p => p.Add(k => k.ViewModel, vm));
        var vorher = komponente.Instance.Zeichnungen;

        await komponente.InvokeAsync(() =>
        {
            for (var i = 1; i <= 10; i++) vm.Wert = i;
        });

        komponente.WaitForAssertion(() => komponente.Markup.Should().Be("10"));
        komponente.Instance.Zeichnungen.Should().Be(vorher + 1);
    }

    [Fact]
    public async Task AenderungAusFremdemThread_ZeichnetNeu()
    {
        await using var kontext = new BunitContext();
        var vm = new ZaehlViewModel();
        var komponente = kontext.Render<ZaehlKomponente>(p => p.Add(k => k.ViewModel, vm));

        await Task.Run(() => vm.Wert = 7);

        komponente.WaitForAssertion(() => komponente.Markup.Should().Be("7"));
    }

    [Fact]
    public async Task SammlungUndBefehl_ZeichnenNeu()
    {
        await using var kontext = new BunitContext();
        var vm = new ZaehlViewModel();
        var komponente = kontext.Render<ZaehlKomponente>(p => p.Add(k => k.ViewModel, vm));
        var vorher = komponente.Instance.Zeichnungen;

        // Auf dem Kontext der Sitzung wie ein Befehl: Add meldet dreimal (Sammlung, Count, Indexer), gezeichnet wird einmal
        await komponente.InvokeAsync(() => vm.Liste.Add("a"));
        komponente.WaitForAssertion(() => komponente.Instance.Zeichnungen.Should().Be(vorher + 1));

        await komponente.InvokeAsync(vm.Befehl.NotifyCanExecuteChanged);
        komponente.WaitForAssertion(() => komponente.Instance.Zeichnungen.Should().Be(vorher + 2));
    }

    [Fact]
    public async Task Entfernt_MeldetSichAbUndZeichnetNichtMehr()
    {
        await using var kontext = new BunitContext();
        var vm = new ZaehlViewModel();
        var komponente = kontext.Render<ZaehlKomponente>(p => p.Add(k => k.ViewModel, vm)).Instance;
        vm.Abonnenten.Should().Be(1);

        await kontext.DisposeComponentsAsync();
        vm.Wert = 5;

        vm.Abonnenten.Should().Be(0);
        komponente.Zeichnungen.Should().Be(1);
    }

    [Fact]
    public async Task NeuesViewModel_WechseltDasAbonnement()
    {
        await using var kontext = new BunitContext();
        var alt = new ZaehlViewModel();
        var neu = new ZaehlViewModel { Wert = 3 };
        var komponente = kontext.Render<ZaehlKomponente>(p => p.Add(k => k.ViewModel, alt));

        komponente.Render(p => p.Add(k => k.ViewModel, neu));

        alt.Abonnenten.Should().Be(0);
        neu.Abonnenten.Should().Be(1);
        komponente.Markup.Should().Be("3");
    }

    private sealed class ZaehlKomponente : VmKomponente<ZaehlViewModel>
    {
        public int Zeichnungen { get; private set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            Zeichnungen++;
            builder.AddContent(0, ViewModel.Wert);
        }
    }

    /// <summary>Zählt seine Abonnenten selbst, damit der Test das Abmelden sieht.</summary>
    private sealed class ZaehlViewModel : INotifyPropertyChanged
    {
        private PropertyChangedEventHandler? _geaendert;
        private int _wert;

        public int Abonnenten { get; private set; }
        public ObservableCollection<string> Liste { get; } = [];
        public RelayCommand Befehl { get; } = new(() => { });

        public int Wert
        {
            get => _wert;
            set
            {
                _wert = value;
                _geaendert?.Invoke(this, new PropertyChangedEventArgs(nameof(Wert)));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged
        {
            add { _geaendert += value; Abonnenten++; }
            remove { _geaendert -= value; Abonnenten--; }
        }
    }
}
