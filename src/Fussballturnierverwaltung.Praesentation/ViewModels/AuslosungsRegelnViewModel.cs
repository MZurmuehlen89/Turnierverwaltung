using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Ribbon;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Regel-Schalter der geöffneten Auslosung (#423): Aufbau, Speichern samt gegenseitigem Ausschluss,
/// Sperren je Auslosungsart/Rundenart und die Schalterliste für das Ribbon-Flyout "Auslosungs-Regeln". Nicht an
/// XAML gebunden — das <see cref="AuslosungViewModel"/> baut auf <see cref="Geaendert"/> hin sein Ribbon neu.</summary>
public class AuslosungsRegelnViewModel
{
    private readonly RegelSchalterSpeicherung _speicherung;
    private readonly Func<DbContextReentrancySchutz> _dbContextSchutz;
    private readonly Func<Exception, Task> _fehlerMelden;

    private IReadOnlyList<RegelViewModel> _regeln = [];
    private Rundenart? _regelRundenart;
    private bool _regelFolgtAufGruppenphase;
    private AuslosungsStatus _status;

    // Eine abgeschlossene oder abgebrochene Auslosung lässt keine Regeländerung zu (Service, #626/#706) – die Schalter
    // bieten sie gar nicht an.
    private string? StatusSperrHinweis => AuslosungAnzeigeTexte.RegelnGesperrtHinweis(_status);

    /// <summary>Schalter oder ihre Sperren haben sich geändert.</summary>
    public event Action? Geaendert;

    /// <param name="dbContextSchutz">Liefert den Schutz des Eltern-ViewModels bei jedem Betreten neu — der wird
    /// dort nach der Konstruktion noch ausgetauscht (#413).</param>
    public AuslosungsRegelnViewModel(
        AuslosungService auslosungService, Func<DbContextReentrancySchutz> dbContextSchutz, Func<Exception, Task> fehlerMelden)
    {
        _speicherung = new RegelSchalterSpeicherung(auslosungService);
        _dbContextSchutz = dbContextSchutz;
        _fehlerMelden = fehlerMelden;
    }

    public void Zeigen(Auslosung detail, IReadOnlyList<TurnierRunde> instanzRunden)
    {
        RegelRundeMerken(detail, instanzRunden);
        _status = detail.Status;
        _regeln = AuslosungsRegelKompatibilitaet.AngeboteneRegeln.Select(art => RegelSchalterErstellen(detail, art)).ToList();
        SperrenAktualisieren(detail.Auslosungsart);
    }

    /// <summary>Hält fest, was <see cref="SperrenAktualisieren"/> über die Runde wissen muss — auch dann,
    /// wenn später nur die Auslosungsart im Detail wechselt.</summary>
    private void RegelRundeMerken(Auslosung detail, IReadOnlyList<TurnierRunde> instanzRunden)
    {
        var regelRunde = instanzRunden.FirstOrDefault(r => r.Id == detail.TurnierRundeId) ?? detail.TurnierRunde;
        _regelRundenart = regelRunde?.Rundenart;
        _regelFolgtAufGruppenphase = regelRunde is not null && instanzRunden.Any(r =>
            r.Rundenart == Rundenart.Gruppenphase && r.Reihenfolge < regelRunde.Reihenfolge);
    }

    private RegelViewModel RegelSchalterErstellen(Auslosung detail, AuslosungsRegelArt art)
    {
        bool istAktiv = detail.Regeln.FirstOrDefault(r => r.Regelart == art)?.IstAktiv ?? false;
        return new RegelViewModel(
            art, AuslosungsRegelKompatibilitaet.AnzeigeName(art), AuslosungAnzeigeTexte.RegelBeschreibung(art), istAktiv,
            aktiv => RegelSpeichernAsync(detail.Id, art, aktiv));
    }

    /// <summary>Einstiegspunkt des Regel-Schalters — betritt deshalb selbst den Schutz (#413).</summary>
    private async Task RegelSpeichernAsync(int auslosungId, AuslosungsRegelArt art, bool aktiv)
    {
        using var schutz = await _dbContextSchutz().BetretenAsync();
        var angehakt = _regeln.Where(r => r.IstAktiv).Select(r => r.Regelart).ToList();
        var ergebnis = await _speicherung.SpeichernAsync(auslosungId, art, aktiv, angehakt);

        foreach (var abgehakt in ergebnis.Abgehakt)
            _regeln.FirstOrDefault(r => r.Regelart == abgehakt)?.OhneSpeichernSetzen(false);
        if (ergebnis.Fehler is not { } fehler) return;

        // Der Schalter zeigt wieder den gespeicherten Stand (#705): Gegenregeln werden erst nach erfolgreichem
        // Speichern abgehakt, also steht nur der angeklickte Schalter auf dem ungespeicherten Wert. Neu laden
        // ist nicht nötig: Das Repository hat die fehlgeschlagene Änderung zurückgenommen (#713).
        _regeln.FirstOrDefault(r => r.Regelart == art)?.OhneSpeichernSetzen(!aktiv);
        Geaendert?.Invoke();
        await _fehlerMelden(fehler);
    }

    // Unpassende Regeln bleiben sichtbar, werden aber ausgegraut und begründet (#331) — Quelle ist dieselbe Matrix,
    // nach der auch der AuslosungService entscheidet, welche Regeln er anwendet.
    public void SperrenAktualisieren(Auslosungsart art)
    {
        foreach (var regel in _regeln)
        {
            regel.ImmerAktivHinweis = AuslosungsRegelKompatibilitaet.ImmerAktivGrund(regel.Regelart, art, _regelRundenart);
            regel.SperrHinweis = AuslosungsRegelKompatibilitaet.SperrGrund(
                regel.Regelart, art, _regelRundenart, _regelFolgtAufGruppenphase);
        }
        Geaendert?.Invoke();
    }

    public IReadOnlyList<RibbonToggleAktion> RibbonSchalter() =>
        _regeln
            .Select(r => new RibbonToggleAktion(
                r.Anzeige, r.ImmerAktivHinweis is not null || r.IstAktiv, aktiv => r.IstAktiv = aktiv,
                r.Beschreibung,
                SperrHinweis: StatusSperrHinweis ?? r.ImmerAktivHinweis ?? r.SperrHinweis,
                // Die Heimrecht-Regeln schließen sich aus: Anhaken der einen hakt die andere ab (#331).
                ExklusivGruppe: AuslosungsRegelKompatibilitaet.IstHeimrechtRegel(r.Regelart) ? "Heimrecht" : null,
                AutomationId: $"Befehlsleiste.Regel.{r.Regelart}"))
            .ToList();
}
