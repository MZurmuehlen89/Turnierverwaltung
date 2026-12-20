namespace Fussballturnierverwaltung.Praesentation.Helpers;

/// <summary>Zählt überlappende Ladevorgänge (#801): Anlegen einer Auslosung und das Laden ihres Details laufen
/// ineinander, ein einfaches Flag meldete dazwischen „fertig“.</summary>
public sealed class Ladezaehler(Action geaendert)
{
    private int _offen;

    public bool Laeuft => _offen > 0;

    /// <summary>Gilt bis zum Freigeben des Ergebnisses.</summary>
    public IDisposable Beginnen()
    {
        if (++_offen == 1) geaendert();
        return new Ende(this);
    }

    private void Beenden()
    {
        if (--_offen == 0) geaendert();
    }

    private sealed class Ende(Ladezaehler zaehler) : IDisposable
    {
        private Ladezaehler? _zaehler = zaehler;

        public void Dispose()
        {
            _zaehler?.Beenden();
            _zaehler = null;
        }
    }
}
