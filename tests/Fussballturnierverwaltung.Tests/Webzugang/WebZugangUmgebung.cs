using Fussballturnierverwaltung.Application.Einstellungen;
using Fussballturnierverwaltung.Application.Webzugang;

namespace Fussballturnierverwaltung.Tests.Webzugang;

/// <summary>Ein Web-Server ohne Prozess: Der Test bestimmt, wann er antwortet, woran er scheitert und wann er
/// endet.</summary>
internal sealed class WebServerAttrappe : IWebServer
{
    public const string ADRESSE = "http://localhost:5080";

    private TaskCompletionSource<string?>? _ende;

    /// <summary>Bis dieser Task fertig ist, „antwortet“ der gestartete Server nicht.</summary>
    public Task Antwort { get; set; } = Task.CompletedTask;

    public string? Startfehler { get; set; }
    public bool Laeuft => _ende is not null;
    public int Starts { get; private set; }

    /// <summary>Die Freigabe des letzten Starts.</summary>
    public Netzzugang? Netz { get; private set; }

    /// <summary>Scheitert nur ein Start mit Freigabe, etwa an ihrem Port.</summary>
    public string? Netzfehler { get; set; }

    public async Task<WebServerLauf> StartenAsync(Netzzugang? netz = null, CancellationToken abbruch = default)
    {
        Starts++;
        Netz = netz;
        await Antwort.WaitAsync(abbruch);
        if (netz is not null && Netzfehler is { } netzfehler) throw new WebServerException(netzfehler);
        if (Startfehler is { } fehler) throw new WebServerException(fehler);
        _ende = new TaskCompletionSource<string?>();
        return new WebServerLauf(ADRESSE, _ende.Task);
    }

    public Task BeendenAsync()
    {
        _ende?.TrySetResult(null);
        _ende = null;
        return Task.CompletedTask;
    }

    public void EndetVonSichAus(string ursache)
    {
        var ende = _ende;
        _ende = null;
        ende?.TrySetResult(ursache);
    }
}

/// <summary><see cref="WebZugang"/> mit <see cref="WebServerAttrappe"/> und eigener Einstellungsdatei unter
/// Temp.</summary>
internal sealed class WebZugangUmgebung : IDisposable
{
    private readonly string _ordner = Path.Combine(Path.GetTempPath(), $"tv_webzugang_{Guid.NewGuid():N}");

    public WebZugangUmgebung() => Zugang = Neu();

    public WebServerAttrappe Server { get; } = new();
    public WebZugang Zugang { get; }

    /// <summary>Wie nach einem Neustart des Programms: derselbe Server und dieselbe Einstellungsdatei.</summary>
    public WebZugang Neu() => new(Server, new EinstellungenService(Path.Combine(_ordner, "einstellungen.json")));

    /// <summary>Wartet auf Fortsetzungen, die nicht in den Test zurücklaufen.</summary>
    public async Task AbwartenAsync(Func<bool> erfuellt)
    {
        for (var versuch = 0; versuch < 200 && !erfuellt(); versuch++)
            await Task.Delay(10, TestContext.Current.CancellationToken);
    }

    public void Dispose()
    {
        if (Directory.Exists(_ordner)) Directory.Delete(_ordner, recursive: true);
    }
}
