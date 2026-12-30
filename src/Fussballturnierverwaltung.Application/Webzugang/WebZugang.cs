using Fussballturnierverwaltung.Application.Einstellungen;

namespace Fussballturnierverwaltung.Application.Webzugang;

public enum WebZugangZustand
{
    Aus,
    Startet,
    Bereit,
}

/// <summary>Der Schalter „Web-Zugang“ (#52, K3): startet und beendet den <see cref="IWebServer"/> und hält die Ursache,
/// wenn das nicht gelingt – dann steht der Schalter wieder auf „Aus“. Die Stellung gilt je Programm, gespeichert wird
/// nur, was der Nutzer schaltet: Eine zweite Instanz, die den Port belegt findet, verstellt der ersten nichts.
/// Einmal je Programm und nur vom Oberflächen-Thread aus benutzen: Kein <c>ConfigureAwait(false)</c>, damit auch ein
/// Ende des Servers dort gemeldet wird.</summary>
public sealed class WebZugang(IWebServer server, EinstellungenService einstellungen)
{
    private CancellationTokenSource? _start;
    private WebServerLauf? _lauf;
    private bool _angehalten;

    public WebZugangZustand Zustand { get; private set; }

    /// <summary>Unter dieser Adresse antwortet der Server; <c>null</c>, solange er nicht bereit ist.</summary>
    public string? Adresse => _lauf?.Adresse;

    public string? Fehlermeldung { get; private set; }

    /// <summary>Mit dieser Freigabe im Netz läuft der Server (#843); <c>null</c>: nur für diesen Rechner. Gilt bis zum
    /// Programmende und wird nicht gespeichert.</summary>
    public Netzzugang? Netz { get; private set; }

    /// <summary>Unter dieser Adresse erreichen andere Geräte den Server; <c>null</c>, solange er es nicht tut.</summary>
    public Uri? Netzadresse => Zustand == WebZugangZustand.Bereit ? Netz?.Url : null;

    /// <summary>Die Stellung des Schalters in diesem Programm; auch an, solange der Server angehalten ist.</summary>
    public bool IstEingeschaltet { get; private set; }

    public event EventHandler? Geaendert;

    public Task EinschaltenAsync()
    {
        IstEingeschaltet = true;
        SchalterSpeichern(true);
        return StartenAsync();
    }

    public Task AusschaltenAsync()
    {
        IstEingeschaltet = false;
        SchalterSpeichern(false);
        Fehlermeldung = null;
        Netz = null;
        return AnhaltenAsync();
    }

    /// <summary>Beim Programmstart: übernimmt die gespeicherte Stellung und startet den Server, wenn sie „Ein“ ist.</summary>
    public Task BeimStartAsync()
    {
        IstEingeschaltet = einstellungen.Laden().WebZugangAktiv;
        return IstEingeschaltet ? StartenAsync() : Task.CompletedTask;
    }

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

    /// <summary>Startet den Server mit oder ohne Freigabe neu (#843). Scheitert er mit ihr, läuft er ohne sie weiter.</summary>
    /// <returns>Die Ursache, wenn er mit der Freigabe nicht startete, sonst <c>null</c>.</returns>
    public async Task<string?> FreigebenAsync(Netzzugang? netz)
    {
        Netz = netz;
        await AnhaltenAsync();
        if (!IstEingeschaltet)
        {
            Netz = null; // Inzwischen ausgeschaltet: Beim nächsten Einschalten läuft er nur für diesen PC
            return null;
        }
        await StartenAsync();
        if (netz is null || Fehlermeldung is not { } ursache) return null;
        IstEingeschaltet = true;
        await StartenAsync();
        return ursache;
    }

    /// <summary>Für Vorgänge, die keine Verbindung zur Datenbank neben sich vertragen (K5): Der Server ruht so lange
    /// und läuft danach wieder, auch wenn der Vorgang scheitert. Wer ihn währenddessen einschaltet, muss
    /// warten.</summary>
    public async Task WaehrendAngehaltenAsync(Func<Task> vorgang)
    {
        _angehalten = true;
        try
        {
            await AnhaltenAsync();
            await vorgang();
        }
        finally
        {
            _angehalten = false;
            if (IstEingeschaltet) await StartenAsync();
        }
    }

    private async Task StartenAsync()
    {
        if (_angehalten || Zustand != WebZugangZustand.Aus) return;

        using var start = new CancellationTokenSource();
        _start = start;
        Fehlermeldung = null;
        Melden(WebZugangZustand.Startet);
        try
        {
            var lauf = await server.StartenAsync(Netz, start.Token);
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
        Netz = null;
        IstEingeschaltet = false;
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
