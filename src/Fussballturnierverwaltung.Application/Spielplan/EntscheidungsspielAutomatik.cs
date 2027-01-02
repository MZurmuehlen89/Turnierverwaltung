using Fussballturnierverwaltung.Application.Abstraktionen;
using Fussballturnierverwaltung.Application.Diagnose;
using Fussballturnierverwaltung.Application.Tabelle;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Fussballturnierverwaltung.Application.Spielplan;

/// <summary>Hält die Entscheidungsspiele eines Turniers auf dem Stand seiner Tabellen (#484): Sind alle regulären
/// Spiele gespielt und zwei Teams an einer Platzgrenze gleich, entsteht das Spiel; passt ein angesetztes nicht mehr,
/// wird es samt Ergebnis entfernt.</summary>
#pragma warning disable S107 // Rechteprüfung, Turniersperre, Tabellenstand samt Zwischenspeicher und Speichern gehören in einen Ablauf
public class EntscheidungsspielAutomatik(
    ITurnierRundeRepository rundeRepository,
    ISpielRepository spielRepository,
    TabellenService tabellenService,
    TabellenZwischenspeicher zwischenspeicher,
    IAktuellerBenutzer benutzer,
    IAblaufsperre ablaufsperre,
    ILogger<EntscheidungsspielAutomatik> logger)
#pragma warning restore S107
{
    /// <summary>Anlegen und Entfernen ändern, was danach ansteht; mehr Durchgänge als das braucht keine Tabelle.</summary>
    private const int HOECHSTE_DURCHGAENGE = 5;

    /// <summary>Aufrufpunkt: nach jedem gespeicherten oder gelöschten Ergebnis, vor dem Auflösen der Platzhalter.</summary>
    public async Task AbgleichenAsync(int turnierInstanzId, CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.ErgebnisseEintragen, turnierInstanzId);
        // Sonst legen zwei Geräte, die zugleich die letzten Spiele speichern, dasselbe Spiel doppelt an
        await using var sperre = await ablaufsperre.HaltenAsync(turnierInstanzId, ct);
        using var vorgang = logger.Vorgang($"Entscheidungsspiele prüfen (Instanz {turnierInstanzId})");

        var runden = await rundeRepository.AlleNachInstanzAsync(turnierInstanzId, ct);
        foreach (var runde in runden.Where(r => !r.Rundenart.IstKoRunde()).OrderBy(r => r.Reihenfolge).ToList())
            await RundeAbgleichenAsync(runde, ct);
    }

    private async Task RundeAbgleichenAsync(TurnierRunde runde, CancellationToken ct)
    {
        for (int durchgang = 0; durchgang < HOECHSTE_DURCHGAENGE; durchgang++)
        {
            var staende = await tabellenService.EntscheidungsspielStaendeAsync(runde.Id, ct);
            var vorhandene = await spielRepository.EntscheidungsspieleNachRundeAsync(runde.Id, ct);
            var aenderung = EntscheidungsspielAbgleich.Ermitteln(staende, vorhandene);
            if (aenderung.IstLeer) return;

            await AusfuehrenAsync(runde, aenderung, ct);
        }

        logger.LogWarning("Die Entscheidungsspiele der Runde '{Runde}' kommen nicht zur Ruhe.", runde.Name);
    }

    private async Task AusfuehrenAsync(TurnierRunde runde, EntscheidungsspielAenderung aenderung, CancellationToken ct)
    {
        if (aenderung.Entfernen.Count > 0)
        {
            await spielRepository.SpieleLoeschenAsync([.. aenderung.Entfernen.Select(s => s.Id)], ct);
            logger.LogInformation(
                "{Anzahl} Entscheidungsspiel(e) in Runde '{Runde}' entfernt.", aenderung.Entfernen.Count, runde.Name);
        }

        if (aenderung.Anlegen.Count > 0)
        {
            int ersteNummer = await spielRepository.HoechsteSpielNummerAsync(runde.TurnierInstanzId, ct) + 1;
            var neue = EntscheidungsspielAbgleich.NeueSpiele(
                aenderung.Anlegen, runde.TurnierInstanzId, runde.Id, ersteNummer);
            await spielRepository.HinzufuegenMehrfachAsync(neue, ct);
            logger.LogInformation(
                "{Anzahl} Entscheidungsspiel(e) in Runde '{Runde}' angelegt.", neue.Count, runde.Name);
        }

        zwischenspeicher.Verwerfen(runde.Id);
    }
}
