using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FluentAssertions;
using Fussballturnierverwaltung.Web.Bindung;
using System.Collections.ObjectModel;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#794: Der Beobachter meldet jede Änderung, die in WinUI eine Bindung neu zeichnen würde, und meldet sich
/// vollständig ab.</summary>
public partial class VmBeobachterTests
{
    private sealed partial class Zeile : ObservableObject
    {
        [ObservableProperty] private string _name = "";
    }

    private sealed partial class Kind : ObservableObject
    {
        [ObservableProperty] private int _wert;
        public ObservableCollection<Zeile> Zeilen { get; } = [];
    }

    private sealed partial class Seite : ObservableObject
    {
        [ObservableProperty] private string _titel = "";
        [ObservableProperty] private Kind _kind = new();
        [ObservableProperty] private bool _darf;

        public Seite() => Speichern = new RelayCommand(() => { }, () => Darf);

        public RelayCommand Speichern { get; }

        partial void OnDarfChanged(bool value) => Speichern.NotifyCanExecuteChanged();

        /// <summary>Berechnet, nicht beobachtbar: darf beim Abonnieren nicht gelesen werden.</summary>
        public string Teuer => throw new InvalidOperationException("darf nicht gelesen werden");
    }

    private static (Seite Seite, VmBeobachter Beobachter, Func<int> Meldungen) Beobachten(int tiefe = 3)
    {
        var seite = new Seite();
        var meldungen = 0;
        return (seite, new VmBeobachter(seite, () => meldungen++, tiefe), () => meldungen);
    }

    [Fact]
    public void EigeneEigenschaft_WirdGemeldet()
    {
        var (seite, _, meldungen) = Beobachten();

        seite.Titel = "neu";

        meldungen().Should().Be(1);
    }

    [Fact]
    public void Befehl_CanExecuteGeaendert_WirdGemeldet()
    {
        var (seite, _, meldungen) = Beobachten();

        seite.Darf = true;

        meldungen().Should().Be(2, "die Eigenschaft und das CanExecute des Befehls");
    }

    [Fact]
    public void KindViewModel_UndEintraegeSeinerSammlung_WerdenGemeldet()
    {
        var (seite, _, meldungen) = Beobachten();
        var zeile = new Zeile();

        // Je Schritt mindestens eine Meldung; die Sammlung meldet beim Hinzufügen auch Count und Item[]
        foreach (var schritt in new Action[] { () => seite.Kind.Wert = 1, () => seite.Kind.Zeilen.Add(zeile), () => zeile.Name = "neu" })
        {
            var vorher = meldungen();
            schritt();
            meldungen().Should().BeGreaterThan(vorher);
        }
    }

    [Fact]
    public void Abonnieren_LiestKeineBerechnetenEigenschaften()
    {
        var seite = new Seite();
        var lesen = () => seite.Teuer;
        lesen.Should().Throw<InvalidOperationException>("Voraussetzung des Tests");

        var beobachten = () => new VmBeobachter(seite, () => { });

        beobachten.Should().NotThrow();
    }

    [Fact]
    public void ErsetztesKind_WirdNeuAbonniert_DasAlteNichtMehr()
    {
        var (seite, beobachter, meldungen) = Beobachten();
        var altesKind = seite.Kind;
        var abonnementsVorher = beobachter.Abonnements;

        seite.Kind = new Kind();
        altesKind.Wert = 5;
        seite.Kind.Wert = 6;

        meldungen().Should().Be(2, "der Wechsel selbst und die Änderung am neuen Kind");
        beobachter.Abonnements.Should().Be(abonnementsVorher);
    }

    [Fact]
    public void EntfernterEintrag_WirdNichtMehrGemeldet()
    {
        var (seite, _, meldungen) = Beobachten();
        var zeile = new Zeile();
        seite.Kind.Zeilen.Add(zeile);
        seite.Kind.Zeilen.Remove(zeile);
        var vorher = meldungen();

        zeile.Name = "weg";

        meldungen().Should().Be(vorher);
    }

    [Fact]
    public void Tiefe_BegrenztDieBeobachtung()
    {
        var (seite, _, meldungen) = Beobachten(tiefe: 1);
        var zeile = new Zeile();

        seite.Kind.Zeilen.Add(zeile);
        zeile.Name = "zu tief";

        meldungen().Should().Be(0, "Tiefe 1 erreicht das Kind, aber nicht seine Sammlung");
    }

    [Fact]
    public void Dispose_MeldetAllesAb()
    {
        var (seite, beobachter, meldungen) = Beobachten();
        var zeile = new Zeile();
        seite.Kind.Zeilen.Add(zeile);
        var kind = seite.Kind;
        var vorher = meldungen();

        beobachter.Dispose();
        seite.Titel = "x";
        seite.Darf = true;
        kind.Wert = 9;
        zeile.Name = "y";

        meldungen().Should().Be(vorher);
        beobachter.Abonnements.Should().Be(0);
    }
}
