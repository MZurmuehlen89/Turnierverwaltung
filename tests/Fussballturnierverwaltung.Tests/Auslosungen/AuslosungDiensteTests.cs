using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Tests.Auslosungen;

/// <summary>
/// #755: Ohne angegebene Zufallsquelle zog der Testdienst ungesät. Ob ein Test dann eine seltene Stelle erreicht
/// (Knotenlimit der Ligaphasen-Suche), hing vom Lauf ab — Stryker meldete denselben Mutanten mal erkannt, mal
/// überlebt, mal ohne Abdeckung.
/// </summary>
public class AuslosungDiensteTests
{
    [Fact]
    public async Task Service_OhneZufallsquelle_ZiehtJedenTestlaufGleich()
    {
        var erster  = await ZweiZiehungen();
        var zweiter = await ZweiZiehungen();

        zweiter.Should().Equal(erster);
    }

    [Fact]
    public async Task Service_OhneZufallsquelle_ZiehtJedenVorgangAnders()
    {
        // Die Wiederholungsschleifen der Auslosungstests brauchen verschiedene Ziehungen
        var (ersteZiehung, zweiteZiehung) = await ZweiZiehungenGetrennt();

        zweiteZiehung.Should().NotEqual(ersteZiehung);
    }

    // ── Hilfsmethoden ─────────────────────────────────────────────────────────

    private static async Task<List<string>> ZweiZiehungen()
    {
        var (erste, zweite) = await ZweiZiehungenGetrennt();
        return [.. erste, .. zweite];
    }

    private static async Task<(List<string> Erste, List<string> Zweite)> ZweiZiehungenGetrennt()
    {
        var repo    = new FakeAuslosungRepository();
        var service = AuslosungDienste.Service(repo);
        repo.Speichern(KoAuslosung(1));
        repo.Speichern(KoAuslosung(2));
        var erste  = Kurzform(await service.AusfuehrenAsync(1));
        var zweite = Kurzform(await service.AusfuehrenAsync(2));
        return (erste, zweite);
    }

    private static List<string> Kurzform(IEnumerable<AuslosungsErgebnis> ergebnisse) =>
        [.. ergebnisse.Select(e => $"{e.HeimMannschaftId}-{e.AuswaertsMannschaftId}")];

    private static Auslosung KoAuslosung(int id)
    {
        var teams = Enumerable.Range(1, 16)
            .Select(nr => new Mannschaft { Id = nr, Name = $"Team {nr}", LandId = nr })
            .Select(m => new LostopfEintrag { Id = m.Id, MannschaftId = m.Id, Mannschaft = m });
        var auslosung = new Auslosung
        {
            Id            = id,
            TurnierRunde  = new TurnierRunde { Id = id, Name = "K.-o.", Rundenart = Rundenart.KoRunde, RegelwerkId = 1 },
            Auslosungsart = Auslosungsart.Zufall,
            Status        = AuslosungsStatus.Vorbereitung
        };
        auslosung.Lostoepfe.Add(new Lostopf { Id = id, Reihenfolge = 1, Name = "Topf 1", Eintraege = [.. teams] });
        return auslosung;
    }
}
