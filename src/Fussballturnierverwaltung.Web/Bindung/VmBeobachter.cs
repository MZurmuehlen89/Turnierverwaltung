using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Reflection;
using System.Windows.Input;

namespace Fussballturnierverwaltung.Web.Bindung;

/// <summary>Spike #789, Frage b): beobachtet ein ViewModel samt Kind-ViewModels, Sammlungen (und deren Einträgen)
/// und Befehlen bis zu einer festen Tiefe und meldet jede Änderung über <c>geaendert</c>. Wechselt eine Eigenschaft
/// ihren Wert, wird nur dieser Zweig neu abonniert. <see cref="Dispose"/> meldet alles ab.
/// <para>Eigenschaften werden nur beim Abonnieren gelesen, nicht bei jeder Änderung (berechnete Getter können
/// teuer sein).</para></summary>
public sealed class VmBeobachter : IDisposable
{
    private readonly int MAX_TIEFE;
    private readonly Action _geaendert;
    private readonly Knoten _wurzel;

    public int Abonnements { get; private set; }

    public VmBeobachter(object viewModel, Action geaendert, int tiefe = 3)
    {
        MAX_TIEFE = tiefe;
        _geaendert = geaendert;
        _wurzel = new Knoten(this, viewModel, 0);
    }

    public void Dispose() => _wurzel.Abmelden();

    private sealed class Knoten
    {
        private readonly VmBeobachter _b;
        private readonly object _ziel;
        private readonly int _tiefe;
        private readonly Dictionary<string, Knoten> _eigenschaften = [];
        private readonly List<Knoten> _eintraege = [];

        public Knoten(VmBeobachter b, object ziel, int tiefe)
        {
            _b = b;
            _ziel = ziel;
            _tiefe = tiefe;
            Anmelden();
        }

        private void Anmelden()
        {
            switch (_ziel)
            {
                case ICommand befehl:
                    befehl.CanExecuteChanged += BefehlGeaendert;
                    _b.Abonnements++;
                    return;
                case INotifyCollectionChanged sammlung:
                    sammlung.CollectionChanged += SammlungGeaendert;
                    _b.Abonnements++;
                    EintraegeAnmelden();
                    break;
            }
            if (_ziel is INotifyPropertyChanged inpc)
            {
                inpc.PropertyChanged += EigenschaftGeaendert;
                _b.Abonnements++;
                if (_tiefe < _b.MAX_TIEFE)
                    foreach (var p in Eigenschaften(_ziel.GetType()))
                        EigenschaftAnmelden(p);
            }
        }

        public void Abmelden()
        {
            switch (_ziel)
            {
                case ICommand befehl: befehl.CanExecuteChanged -= BefehlGeaendert; return;
                case INotifyCollectionChanged sammlung: sammlung.CollectionChanged -= SammlungGeaendert; break;
            }
            if (_ziel is INotifyPropertyChanged inpc) inpc.PropertyChanged -= EigenschaftGeaendert;
            foreach (var k in _eigenschaften.Values) k.Abmelden();
            foreach (var k in _eintraege) k.Abmelden();
            _eigenschaften.Clear();
            _eintraege.Clear();
        }

        private void EintraegeAnmelden()
        {
            foreach (var k in _eintraege) k.Abmelden();
            _eintraege.Clear();
            if (_tiefe >= _b.MAX_TIEFE || _ziel is not IEnumerable liste) return;
            foreach (var eintrag in liste)
                if (eintrag is INotifyPropertyChanged)
                    _eintraege.Add(new Knoten(_b, eintrag, _tiefe + 1));
        }

        private void EigenschaftAnmelden(PropertyInfo p)
        {
            if (_eigenschaften.Remove(p.Name, out var alt)) alt.Abmelden();
            object? wert;
            try { wert = p.GetValue(_ziel); }
            catch (TargetInvocationException) { return; }
            if (wert is INotifyPropertyChanged or INotifyCollectionChanged or ICommand)
                _eigenschaften[p.Name] = new Knoten(_b, wert, _tiefe + 1);
        }

        private void EigenschaftGeaendert(object? sender, PropertyChangedEventArgs e)
        {
            if (_tiefe < _b.MAX_TIEFE && e.PropertyName is { } name
                && _ziel.GetType().GetProperty(name) is { } p && Beobachtbar(p))
                EigenschaftAnmelden(p);
            _b._geaendert();
        }

        private void SammlungGeaendert(object? sender, NotifyCollectionChangedEventArgs e)
        {
            EintraegeAnmelden();
            _b._geaendert();
        }

        private void BefehlGeaendert(object? sender, EventArgs e) => _b._geaendert();
    }

    private static readonly Dictionary<Type, PropertyInfo[]> _cache = [];

    // Nur Eigenschaften, deren Typ beobachtbar sein kann – berechnete IEnumerable/string/int werden nicht gelesen.
    private static PropertyInfo[] Eigenschaften(Type typ)
    {
        lock (_cache)
        {
            if (!_cache.TryGetValue(typ, out var liste))
                _cache[typ] = liste = [.. typ.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(Beobachtbar)];
            return liste;
        }
    }

    private static bool Beobachtbar(PropertyInfo p) =>
        p.GetIndexParameters().Length == 0 && p.CanRead
        && (typeof(INotifyPropertyChanged).IsAssignableFrom(p.PropertyType)
            || typeof(INotifyCollectionChanged).IsAssignableFrom(p.PropertyType)
            || typeof(ICommand).IsAssignableFrom(p.PropertyType)
            || p.PropertyType == typeof(object));
}
