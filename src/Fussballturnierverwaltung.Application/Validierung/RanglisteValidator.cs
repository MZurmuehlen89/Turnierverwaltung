using Fussballturnierverwaltung.Application.Abstraktionen;
using Fussballturnierverwaltung.Application.Ranglisten;
using Fussballturnierverwaltung.Application.Ranglisten.Eingaben;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Application.Validierung;

public class RanglisteValidator
{
    // Spalte numeric(9,3) der Länder-Einträge.
    private const decimal MAX_LAENDER_PUNKTE = 999999.999m;

    public ValidationErgebnis Validieren(RanglisteErstellenEingabe eingabe)
    {
        var fehler = new List<string>();

        if (string.IsNullOrWhiteSpace(eingabe.Name))
            fehler.Add("Ranglisten-Name darf nicht leer sein.");

        if (eingabe.Art == RanglistenArt.Laender)
            LaenderFehler(eingabe, fehler);
        else
            MannschaftsFehler(eingabe, fehler);

        return fehler.Count == 0 ? ValidationErgebnis.Ok() : ValidationErgebnis.MitFehlern([.. fehler]);
    }

    /// <summary>Beim Aktualisieren gilt die gespeicherte <paramref name="art"/>; Profigrenze und Pokalsieger werden mitgeprüft.</summary>
    public ValidationErgebnis Validieren(
        RanglisteAktualisierenEingabe eingabe, RanglistenArt art = RanglistenArt.Mannschaften)
    {
        var erstellen = new RanglisteErstellenEingabe(
            eingabe.Name, eingabe.Datum, eingabe.Quelle, eingabe.Eintraege,
            ProfigrenzeSpielklasse: eingabe.ProfigrenzeSpielklasse,
            Abschnitte: eingabe.Abschnitte,
            PokalsiegerId: eingabe.PokalsiegerId,
            Art: art,
            LandEintraege: eingabe.LandEintraege);
        return Validieren(erstellen);
    }

    private static void MannschaftsFehler(RanglisteErstellenEingabe eingabe, List<string> fehler)
    {
        if (eingabe.LandEintraege is { Count: > 0 })
            fehler.Add("Eine Mannschafts-Rangliste kann keine Länder-Einträge enthalten.");

        var doppelteTeams = eingabe.Eintraege
            .GroupBy(e => e.MannschaftId).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        if (doppelteTeams.Any())
            fehler.Add($"Eine oder mehrere Mannschaften sind mehrfach in der Rangliste enthalten (MannschaftId: {string.Join(", ", doppelteTeams)}).");

        RangUndPunkteFehler(eingabe.Eintraege.Select(e => (e.Rang, (decimal?)e.Punkte)), fehler);

        if (eingabe.ProfigrenzeSpielklasse is < 1)
            fehler.Add("Die Profigrenze muss mindestens Spielklasse 1 sein.");

        fehler.AddRange(AbschnittsRegeln.Fehler(eingabe.Abschnitte ?? []).Select(f => f.Text));
    }

    private static void LaenderFehler(RanglisteErstellenEingabe eingabe, List<string> fehler)
    {
        var land = eingabe.LandEintraege ?? [];
        if (eingabe.Eintraege.Count > 0)
            fehler.Add("Eine Länder-Rangliste kann keine Mannschafts-Einträge enthalten.");
        if (eingabe.Abschnitte is { Count: > 0 })
            fehler.Add("Eine Länder-Rangliste hat keine Liga-Abschnitte.");
        if (eingabe.ProfigrenzeSpielklasse is not null)
            fehler.Add("Eine Länder-Rangliste hat keine Profigrenze.");
        if (eingabe.PokalsiegerId is not null)
            fehler.Add("Eine Länder-Rangliste hat keinen Pokalsieger.");

        var doppelteLaender = land.GroupBy(e => e.LandId).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        if (doppelteLaender.Any())
            fehler.Add($"Ein oder mehrere Länder sind mehrfach in der Rangliste enthalten (LandId: {string.Join(", ", doppelteLaender)}).");

        RangUndPunkteFehler(land.Select(e => (e.Rang, e.Punkte)), fehler);
        if (land.Any(e => e.Punkte is { } p && decimal.Round(p, 3) != p))
            fehler.Add("Punkte dürfen höchstens drei Nachkommastellen haben.");
        if (land.Any(e => e.Punkte > MAX_LAENDER_PUNKTE))
            fehler.Add($"Punkte dürfen höchstens {MAX_LAENDER_PUNKTE:N3} betragen.");
    }

    // Für beide Arten gleich: eindeutige Ränge ab 1, keine negativen Punkte.
    private static void RangUndPunkteFehler(IEnumerable<(int Rang, decimal? Punkte)> eintraege, List<string> fehler)
    {
        var liste = eintraege.ToList();
        var doppelteRaenge = liste.GroupBy(e => e.Rang).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        if (doppelteRaenge.Any())
            fehler.Add($"Rang(e) mehrfach vergeben: {string.Join(", ", doppelteRaenge)}.");

        if (liste.Any(e => e.Rang < 1))
            fehler.Add("Rang muss mindestens 1 sein.");

        if (liste.Any(e => e.Punkte is < 0))
            fehler.Add("Punkte dürfen nicht negativ sein.");
    }
}
