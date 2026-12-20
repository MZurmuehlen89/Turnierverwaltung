using System.ComponentModel;

namespace Fussballturnierverwaltung.Web.Bindung;

/// <summary>Abonniert die Änderungen einer festen Menge von Objekten, die der <see cref="VmBeobachter"/> nicht erreicht,
/// weil sie unter einem Record oder einer <c>IReadOnlyList</c> liegen: die Zellen einer Gegnermatrix und die Gegner im
/// Banner der TV-Ziehung (#802). Den Beobachter allgemein so tief zu öffnen, abonnierte auf allen Seiten mehr.</summary>
public sealed class Beobachtungsgruppe(Action geaendert) : IDisposable
{
    private readonly List<INotifyPropertyChanged> _ziele = [];
    private object? _quelle;

    /// <summary>Abonniert die <paramref name="ziele"/> von <paramref name="quelle"/>; dieselbe Quelle erneut bleibt.</summary>
    public void Setzen(object? quelle, Func<IEnumerable<INotifyPropertyChanged>> ziele)
    {
        if (ReferenceEquals(quelle, _quelle)) return;
        Abmelden();
        _quelle = quelle;
        if (quelle is null) return;
        foreach (var ziel in ziele())
        {
            ziel.PropertyChanged += Geaendert;
            _ziele.Add(ziel);
        }
    }

    /// <summary>Zahl der abonnierten Objekte, für Tests.</summary>
    public int Anzahl => _ziele.Count;

    public void Dispose() => Abmelden();

    private void Geaendert(object? sender, PropertyChangedEventArgs e) => geaendert();

    private void Abmelden()
    {
        foreach (var ziel in _ziele) ziel.PropertyChanged -= Geaendert;
        _ziele.Clear();
        _quelle = null;
    }
}
