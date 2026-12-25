using CommunityToolkit.Mvvm.ComponentModel;
using Fussballturnierverwaltung.Application.Einstellungen;
using Microsoft.Extensions.Logging;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Was das Startfenster zeigt (#52). <c>EigenerServer</c>: Der schon eingerichtete Server auf diesem PC kam
/// nicht hoch; <c>VorhandenerServer</c>: das Formular mit den Zugangsdaten (#49).</summary>
public enum EinrichtungsAnsicht
{
    Auswahl,
    Einrichtung,
    Fehler,
    EigenerServer,
    VorhandenerServer
}

/// <summary>Ablauf des Startfensters (#52): Auswahl des Datenbankservers, Einrichtung des eigenen Servers mit
/// Fortschritt, Fehler und erneuter Versuch. Die Felder für einen vorhandenen Server hat
/// <c>VerbindungsFormularViewModel</c> (WinUi).</summary>
public partial class EinrichtungViewModel(IDatenbankEinrichtung einrichtung, ILogger<EinrichtungViewModel> logger)
    : ObservableObject
{
    private CancellationTokenSource? _abbruch;
    private Task<bool>? _lauf;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Titel), nameof(Erklaerung), nameof(ZeigtAuswahl), nameof(ZeigtSchritte),
        nameof(ZeigtFormular), nameof(ZeigtErneut), nameof(ZeigtZurueck))]
    private EinrichtungsAnsicht _ansicht = EinrichtungsAnsicht.VorhandenerServer;

    [ObservableProperty] private string? _ursache;

    public IReadOnlyList<EinrichtungsSchrittZeile> Schritte { get; } =
    [
        new(EinrichtungsSchritt.Datenbankordner, "Datenbankordner anlegen"),
        new(EinrichtungsSchritt.ServerStart, "Datenbankserver starten"),
        new(EinrichtungsSchritt.Datenbank, "Datenbank anlegen"),
        new(EinrichtungsSchritt.Grunddaten, "Grunddaten einspielen")
    ];

    public string Titel => Ansicht switch
    {
        EinrichtungsAnsicht.Auswahl => "Datenbank einrichten",
        EinrichtungsAnsicht.Einrichtung => "Datenbank wird eingerichtet",
        EinrichtungsAnsicht.Fehler => "Einrichtung fehlgeschlagen",
        EinrichtungsAnsicht.EigenerServer => "Keine Verbindung zum eigenen Datenbankserver",
        _ => "Keine Verbindung zur Datenbank"
    };

    public string Erklaerung => Ansicht switch
    {
        EinrichtungsAnsicht.Auswahl => "Wo sollen die Turniere gespeichert werden?",
        EinrichtungsAnsicht.Einrichtung => "Beim ersten Mal dauert das einen Moment.",
        EinrichtungsAnsicht.Fehler => "Ein neuer Versuch macht dort weiter, wo es gescheitert ist.",
        EinrichtungsAnsicht.EigenerServer => "Der Datenbankserver auf diesem PC lässt sich nicht nutzen.",
        _ => "Bitte die Zugangsdaten für PostgreSQL prüfen. Läuft nur der Dienst nicht, ihn starten und erneut verbinden."
    };

    public bool ZeigtAuswahl => Ansicht == EinrichtungsAnsicht.Auswahl;
    public bool ZeigtSchritte => Ansicht is EinrichtungsAnsicht.Einrichtung or EinrichtungsAnsicht.Fehler;
    public bool ZeigtFormular => Ansicht == EinrichtungsAnsicht.VorhandenerServer;
    public bool ZeigtErneut => Ansicht is EinrichtungsAnsicht.Fehler or EinrichtungsAnsicht.EigenerServer;

    /// <summary>Ohne die PostgreSQL-Programme gibt es vom Formular aus nichts, wohin es zurückgehen könnte.</summary>
    public bool ZeigtZurueck => ZeigtErneut || (ZeigtFormular && einrichtung.IstMoeglich);

    /// <summary>Womit das Startfenster beginnt. Die Auswahl erscheint nur, solange noch nichts eingestellt ist.</summary>
    public static EinrichtungsAnsicht Startansicht(DatenbankVerbindung gespeichert, bool einrichtungMoeglich)
    {
        if (gespeichert.EigenerServer) return EinrichtungsAnsicht.EigenerServer;
        return einrichtungMoeglich && gespeichert.IstVoreinstellung()
            ? EinrichtungsAnsicht.Auswahl
            : EinrichtungsAnsicht.VorhandenerServer;
    }

    public void Beginnen(DatenbankVerbindung gespeichert, string ursache)
    {
        Ansicht = Startansicht(gespeichert, einrichtung.IstMoeglich);
        // Das Formular zeigt die Ursache selbst; bei der Auswahl ist „keine Verbindung“ der erwartete Zustand.
        Ursache = Ansicht == EinrichtungsAnsicht.EigenerServer ? ursache : null;
    }

    public void VorhandenenServerWaehlen() => Ansicht = EinrichtungsAnsicht.VorhandenerServer;

    public void Zurueck()
    {
        Ursache = null;
        Ansicht = einrichtung.IstMoeglich ? EinrichtungsAnsicht.Auswahl : EinrichtungsAnsicht.VorhandenerServer;
    }

    /// <summary>„Auf diesem PC“ und „Erneut versuchen“: Die Einrichtung ist wiederholbar und repariert auch einen
    /// eingerichteten Server.</summary>
    /// <returns><c>true</c>, wenn die Datenbank bereitsteht.</returns>
    public Task<bool> EinrichtenAsync()
    {
        if (_lauf is { IsCompleted: false }) return _lauf;
        return _lauf = AusfuehrenAsync();
    }

    /// <summary>Beim Schließen des Fensters: eine laufende Einrichtung abbrechen und ihr Ende abwarten, damit die App
    /// den Server erst danach beendet.</summary>
    public async Task AbbrechenAsync()
    {
        if (_lauf is null) return;
        if (_abbruch is { } abbruch) await abbruch.CancelAsync();
        await _lauf;
    }

    private async Task<bool> AusfuehrenAsync()
    {
        Ursache = null;
        foreach (var zeile in Schritte) zeile.Zustand = SchrittZustand.Offen;
        Ansicht = EinrichtungsAnsicht.Einrichtung;

        using var abbruch = new CancellationTokenSource();
        _abbruch = abbruch;
        var fortschritt = new Progress<EinrichtungsSchritt>(SchrittBeginnt);
        try
        {
            // Abseits des Oberflächen-Threads, sonst steht die Anzeige während der Grunddaten still.
            await Task.Run(() => einrichtung.EinrichtenAsync(fortschritt, abbruch.Token), abbruch.Token);
            return true;
        }
        catch (OperationCanceledException) when (abbruch.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception ex)
        {
            Scheitern(ex);
            return false;
        }
        finally
        {
            _abbruch = null;
        }
    }

    private void SchrittBeginnt(EinrichtungsSchritt schritt)
    {
        foreach (var zeile in Schritte)
            zeile.Zustand = zeile.Schritt.CompareTo(schritt) switch
            {
                < 0 => SchrittZustand.Fertig,
                0 => SchrittZustand.Laeuft,
                _ => SchrittZustand.Offen
            };
    }

    private void Scheitern(Exception ex)
    {
        logger.LogError(ex, "Die Einrichtung des Datenbankservers ist fehlgeschlagen.");
        if (Schritte.FirstOrDefault(z => z.IstLaufend) is { } zeile) zeile.Zustand = SchrittZustand.Fehlgeschlagen;
        Ursache = ex.GetBaseException().Message;
        Ansicht = EinrichtungsAnsicht.Fehler;
    }
}
