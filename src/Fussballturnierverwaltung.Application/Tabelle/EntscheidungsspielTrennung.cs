using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;

namespace Fussballturnierverwaltung.Application.Tabelle;

/// <summary>Ein angesetztes Entscheidungsspiel (#484): bei Hin- und Rückspiel beide zusammen.
/// <see cref="HeimId"/> ist das Heimteam des entscheidenden Spiels, also der besser Platzierte.
/// <see cref="SiegerId"/> ist <c>null</c>, solange es nicht entschieden ist oder remis endete.</summary>
public sealed record EntscheidungsspielPaarung(
    int Platz, int? GruppenNummer, int HeimId, int AuswaertsId, bool Entschieden, int? SiegerId)
{
    public bool Spielt(int ersteId, int zweiteId) =>
        (HeimId == ersteId && AuswaertsId == zweiteId) || (HeimId == zweiteId && AuswaertsId == ersteId);
}

/// <summary>Trennt die Spiele einer Runde in reguläre Spiele und Entscheidungsspiele (#484). Tabellen zählen nur
/// die regulären; die Entscheidungsspiele ordnen allein die gleichstehenden Teams.</summary>
public static class EntscheidungsspielTrennung
{
    public static IReadOnlyList<Spiel> Regulaer(IReadOnlyList<Spiel> spiele) =>
        spiele.Any(s => s.IstEntscheidungsspiel) ? [.. spiele.Where(s => !s.IstEntscheidungsspiel)] : spiele;

    public static IReadOnlyList<EntscheidungsspielPaarung> Paarungen(IEnumerable<Spiel> spiele) =>
        [.. spiele
            .Where(s => s.IstEntscheidungsspiel)
            .GroupBy(s => (s.GruppenNummer, Platz: s.EntscheidetPlatz!.Value))
            .Select(g => g.FirstOrDefault(s => !s.IstEntscheidungsHinspiel))
            .Where(s => s is { HeimMannschaftId: not null, AuswaertsMannschaftId: not null })
            .Select(s => Paarung(s!))
            .OrderBy(p => p.Platz)];

    private static EntscheidungsspielPaarung Paarung(Spiel spiel)
    {
        bool entschieden = TabellenRechner.HatErgebnis(spiel);
        return new EntscheidungsspielPaarung(
            spiel.EntscheidetPlatz!.Value, spiel.GruppenNummer, spiel.HeimMannschaftId!.Value, spiel.AuswaertsMannschaftId!.Value,
            entschieden, entschieden ? spiel.Ergebnis!.SiegerMannschaftId : null);
    }
}
