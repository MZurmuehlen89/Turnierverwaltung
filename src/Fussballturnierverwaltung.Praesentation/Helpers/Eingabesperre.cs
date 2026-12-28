namespace Fussballturnierverwaltung.Praesentation.Helpers;

/// <summary>Sperrt ein Formular, solange gespeichert oder geladen wird (#856): Eine Eingabe in diesem Augenblick ginge beim
/// Befüllen still verloren. Die Abschnitte überlappen sich, darum ein Zähler.</summary>
public sealed class Eingabesperre(Action geaendert)
{
    private int _sperren;

    public bool IstGesperrt => _sperren > 0;

    /// <summary>Sperrt bis zum Dispose der Rückgabe. Vor dem ersten Warten aufrufen, sonst bleibt eine Lücke.</summary>
    public IDisposable Sperren()
    {
        if (++_sperren == 1) geaendert();
        return new Freigabe(this);
    }

    private void Freigeben()
    {
        if (--_sperren == 0) geaendert();
    }

    private sealed class Freigabe(Eingabesperre sperre) : IDisposable
    {
        private bool _erledigt;

        public void Dispose()
        {
            if (_erledigt) return;
            _erledigt = true;
            sperre.Freigeben();
        }
    }
}
