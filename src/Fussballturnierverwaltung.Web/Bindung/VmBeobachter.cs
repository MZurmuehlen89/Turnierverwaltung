using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Reflection;
using System.Windows.Input;

namespace Fussballturnierverwaltung.Web.Bindung;

/// <summary>Beobachtet ein ViewModel samt Kind-ViewModels, Sammlungen (und deren Einträgen) und Befehlen bis zu einer
/// festen Tiefe und meldet jede Änderung (#794). Das übernimmt im Web, was in WinUI die Bindungen tun: Blazor kennt
/// <c>INotifyPropertyChanged</c> nicht. Wechselt eine Eigenschaft ihren Wert, wird nur dieser Zweig neu abonniert;
/// <see cref="Dispose"/> meldet alles ab.
/// <para>Eigenschaften werden nur beim Abonnieren gelesen, nicht bei jeder Änderung: Berechnete Getter können teuer
/// sein. Gelesen werden nur Eigenschaften, deren Typ beobachtbar sein kann.</para></summary>
public sealed class VmBeobachter : IDisposable
{
    private readonly int _maxTiefe;
    private readonly Action _geaendert;
    private readonly Knoten _wurzel;

    /// <param name="geaendert">Wird bei jeder Änderung aufgerufen, auf dem Thread, der sie meldet.</param>
    /// <param name="tiefe">0 = nur das ViewModel selbst; je Stufe eine Ebene Kind-ViewModels, Sammlungen, Einträge.</param>
    public VmBeobachter(object viewModel, Action geaendert, int tiefe = 3)
    {
        _maxTiefe = tiefe;
        _geaendert = geaendert;
        _wurzel = new Knoten(this, viewModel, 0);
    }

    /// <summary>Zahl der gerade abonnierten Ereignisse, für Tests.</summary>
    internal int Abonnements { get; private set; }

    public void Dispose() => _wurzel.Abmelden();

    private sealed class Knoten
    {
        private readonly VmBeobachter _beobachter;
        private readonly object _ziel;
        private readonly int _tiefe;
        private readonly Dictionary<string, Knoten> _eigenschaften = [];
        private readonly List<Knoten> _eintraege = [];

        public Knoten(VmBeobachter beobachter, object ziel, int tiefe)
        {
            _beobachter = beobachter;
            _ziel = ziel;
            _tiefe = tiefe;
            Anmelden();
        }

        private bool DarfTiefer => _tiefe < _beobachter._maxTiefe;

        private void Anmelden()
        {
            if (_ziel is ICommand befehl)
            {
                befehl.CanExecuteChanged += BefehlGeaendert;
                _beobachter.Abonnements++;
                return;
            }
            if (_ziel is INotifyCollectionChanged sammlung)
            {
                sammlung.CollectionChanged += SammlungGeaendert;
                _beobachter.Abonnements++;
                EintraegeAnmelden();
            }
            if (_ziel is INotifyPropertyChanged inpc)
            {
                inpc.PropertyChanged += EigenschaftGeaendert;
                _beobachter.Abonnements++;
                if (DarfTiefer)
                    foreach (var eigenschaft in Eigenschaften(_ziel.GetType()))
                        EigenschaftAnmelden(eigenschaft);
            }
        }

        public void Abmelden()
        {
            if (_ziel is ICommand befehl)
            {
                befehl.CanExecuteChanged -= BefehlGeaendert;
                _beobachter.Abonnements--;
                return;
            }
            if (_ziel is INotifyCollectionChanged sammlung)
            {
                sammlung.CollectionChanged -= SammlungGeaendert;
                _beobachter.Abonnements--;
            }
            if (_ziel is INotifyPropertyChanged inpc)
            {
                inpc.PropertyChanged -= EigenschaftGeaendert;
                _beobachter.Abonnements--;
            }
            foreach (var knoten in _eigenschaften.Values) knoten.Abmelden();
            foreach (var knoten in _eintraege) knoten.Abmelden();
            _eigenschaften.Clear();
            _eintraege.Clear();
        }

        private void EintraegeAnmelden()
        {
            foreach (var knoten in _eintraege) knoten.Abmelden();
            _eintraege.Clear();
            if (!DarfTiefer || _ziel is not IEnumerable eintraege) return;
            foreach (var eintrag in eintraege)
                if (eintrag is INotifyPropertyChanged)
                    _eintraege.Add(new Knoten(_beobachter, eintrag, _tiefe + 1));
        }

        private void EigenschaftAnmelden(PropertyInfo eigenschaft)
        {
            if (_eigenschaften.Remove(eigenschaft.Name, out var alt)) alt.Abmelden();
            object? wert;
            try { wert = eigenschaft.GetValue(_ziel); }
            catch (TargetInvocationException) { return; } // Getter wirft im aktuellen Zustand: nichts zu beobachten
            if (wert is INotifyPropertyChanged or INotifyCollectionChanged or ICommand)
                _eigenschaften[eigenschaft.Name] = new Knoten(_beobachter, wert, _tiefe + 1);
        }

        private void EigenschaftGeaendert(object? sender, PropertyChangedEventArgs e)
        {
            if (DarfTiefer && e.PropertyName is { } name && _ziel.GetType().GetProperty(name) is { } eigenschaft
                && Beobachtbar(eigenschaft))
                EigenschaftAnmelden(eigenschaft);
            _beobachter._geaendert();
        }

        private void SammlungGeaendert(object? sender, NotifyCollectionChangedEventArgs e)
        {
            EintraegeAnmelden();
            _beobachter._geaendert();
        }

        private void BefehlGeaendert(object? sender, EventArgs e) => _beobachter._geaendert();

        // Je Typ einmal ermittelt, über alle Sitzungen geteilt
        private static readonly ConcurrentDictionary<Type, PropertyInfo[]> _eigenschaftenJeTyp = new();

        private static PropertyInfo[] Eigenschaften(Type typ) =>
            _eigenschaftenJeTyp.GetOrAdd(typ, t => [.. t.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(Beobachtbar)]);

        private static bool Beobachtbar(PropertyInfo eigenschaft) =>
            eigenschaft.GetIndexParameters().Length == 0 && eigenschaft.CanRead
            && (typeof(INotifyPropertyChanged).IsAssignableFrom(eigenschaft.PropertyType)
                || typeof(INotifyCollectionChanged).IsAssignableFrom(eigenschaft.PropertyType)
                || typeof(ICommand).IsAssignableFrom(eigenschaft.PropertyType)
                || eigenschaft.PropertyType == typeof(object));
    }
}
