using Fussballturnierverwaltung.Application.Einstellungen;

namespace Fussballturnierverwaltung.Application.Webzugang;

public enum WebZugangZustand
{
    Aus,
    Startet,
    Bereit,
}

/// <summary>Der Schalter „Web-Zugang“ (#52, K3): merkt sich, ob er an ist, startet und beendet den
/// <see cref="IWebServer"/> und hält die Ursache, wenn das nicht gelingt – dann steht der Schalter wieder auf „Aus“.
/// Einmal je Programm und nur vom Oberflächen-Thread aus benutzen: Kein <c>ConfigureAwait(false)</c>, damit auch ein
/// Ende des Servers dort gemeldet wird.</summary>
public sealed class WebZugang(IWebServer server, EinstellungenService einstellungen)
{
    private CancellationTokenSource? _start;
    private WebServerLauf? _lauf;

    public WebZugangZustand Zustand { get; private set; }

    /// <summary>Unter dieser Adresse antwortet der Server; <c>null</c>, solange er nicht bereit ist.</summary>
    public string? Adresse => _lauf?.Adresse;

    public string? Fehlermeldung { get; private set; }

    /// <summary>Die gespeicherte Stellung des Schalters.</summary>
    public bool IstEingeschaltet => einstellungen.Laden().WebZugangAktiv;

    public event EventHandler? Geaendert;

    public Task EinschaltenAsync()
    {
        SchalterSpeichern(true);
        return StartenAsync();
    }

    public Task AusschaltenAsync()
    {
        SchalterSpeichern(false);
        Fehlermeldung = null;
        return AnhaltenAsync();
    }

    /// <summary>Beim Programmstart: startet den Server, wenn der Schalter an ist.</summary>
    public Task BeimStartAsync() => IstEingeschaltet ? StartenAsync() : Task.CompletedTask;

    /// <summary>Beendet den Server, ohne den Schalter zu verstellen.</summary>
    public async Task AnhaltenAsync()
    {
        var start = _start;
        _start = null;
        _lauf = null;
        if (start is not null) await start.CancelAsync();
        Melden(WebZugangZustand.Aus);
        await server.BeendenAsync();
    }

    /// <summary>Für Vorgänge, die keine Verbindung zur Datenbank neben sich vertragen (K5): Der Server ruht so lange
    /// und läuft danach wieder, auch wenn der Vorgang scheitert.</summary>
    public async Task WaehrendAngehaltenAsync(Func<Task> vorgang)
    {
        await AnhaltenAsync();
        try
        {
            await vorgang();
        }
        finally
        {
            await BeimStartAsync();
        }
    }

    private async Task StartenAsync()
    {
        if (Zustand != WebZugangZustand.Aus) return;

        using var start = new CancellationTokenSource();
        _start = start;
        Fehlermeldung = null;
        Melden(WebZugangZustand.Startet);
        try
        {
            var lauf = await server.StartenAsync(start.Token);
            if (start.IsCancellationRequested) return;
            _lauf = lauf;
            Melden(WebZugangZustand.Bereit);
            _ = UeberwachenAsync(lauf);
        }
        catch (Exception ex)
        {
            // Abgebrochen heißt ausgeschaltet: Dann gibt es nichts zu melden
            if (!start.IsCancellationRequested) Scheitern(ex.Message);
        }
        finally
        {
            if (_start == start) _start = null;
        }
    }

    private async Task UeberwachenAsync(WebServerLauf lauf)
    {
        if (await lauf.Ende is { } ursache && _lauf == lauf) Scheitern(ursache);
    }

    private void Scheitern(string ursache)
    {
        _lauf = null;
        SchalterSpeichern(false);
        Fehlermeldung = ursache;
        Melden(WebZugangZustand.Aus);
    }

    private void SchalterSpeichern(bool an)
    {
        var alle = einstellungen.Laden();
        if (alle.WebZugangAktiv == an) return;
        alle.WebZugangAktiv = an;
        einstellungen.Speichern(alle);
    }

    private void Melden(WebZugangZustand zustand)
    {
        Zustand = zustand;
        Geaendert?.Invoke(this, EventArgs.Empty);
    }
}
