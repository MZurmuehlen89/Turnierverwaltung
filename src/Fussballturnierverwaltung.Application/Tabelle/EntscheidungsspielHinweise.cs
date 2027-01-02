using Fussballturnierverwaltung.Application.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Application.Tabelle;

/// <summary>Satz unter einer Tabelle zu einem Entscheidungsspiel (#484).</summary>
public sealed record EntscheidungsspielHinweis(int? GruppenNummer, string Text);

/// <summary>Formuliert je anstehendem oder gespieltem Entscheidungsspiel, wer um welchen Platz spielt bzw. wie es
/// ausging (#484, K13).</summary>
public static class EntscheidungsspielHinweise
{
    /// <param name="spiele">Die Spiele der Runde; daraus kommen die Ergebnisse der Entscheidungsspiele.</param>
    public static IReadOnlyList<EntscheidungsspielHinweis> Fuer(EntscheidungsspielStand stand, IReadOnlyList<Spiel> spiele) =>
        [.. stand.Soll().Select(soll => new EntscheidungsspielHinweis(stand.GruppenNummer, Text(stand, soll, spiele)))];

    private static string Text(EntscheidungsspielStand stand, EntscheidungsspielSoll soll, IReadOnlyList<Spiel> spiele)
    {
        var angesetzt = spiele
            .Where(s => s.EntscheidetPlatz == soll.Grenze.Platz && s.GruppenNummer == stand.GruppenNummer)
            .OrderBy(s => s.IstRueckspiel)
            .ToList();
        return soll.Vorhanden is { Entschieden: true } ? Entschieden(soll, angesetzt) : Offen(soll);
    }

    private static string Offen(EntscheidungsspielSoll soll)
    {
        int platz = soll.Grenze.Platz;
        var (besser, schlechter) = (soll.BesserPlatziert.Name, soll.SchlechterPlatziert.Name);
        string wie = soll.Grenze.Regel switch
        {
            { Format: EntscheidungsspielFormat.HinUndRueckspiel } => "in Hin- und Rückspiel",
            { Spielort: EntscheidungsspielOrt.Neutral } => "auf neutralem Platz",
            _ => $"in einem Spiel bei {besser}",
        };
        return $"Platz {platz} und {platz + 1} sind offen: {besser} und {schlechter} spielen {wie} um Platz {platz}.";
    }

    // Das entscheidende Spiel steht am Ende: Einzelspiel bzw. Rückspiel, Heimteam ist dort der besser Platzierte.
    private static string Entschieden(EntscheidungsspielSoll soll, IReadOnlyList<Spiel> angesetzt)
    {
        string anfang = $"Entscheidungsspiel um Platz {soll.Grenze.Platz}: ";
        var letztes = angesetzt[^1];
        var ergebnis = letztes.Ergebnis!;
        bool heimGewinnt = ergebnis.SiegerMannschaftId != letztes.AuswaertsMannschaftId;
        var sieger = soll.BesserPlatziert.Id == (heimGewinnt ? letztes.HeimMannschaftId : letztes.AuswaertsMannschaftId)
            ? soll.BesserPlatziert
            : soll.SchlechterPlatziert;
        var verlierer = sieger == soll.BesserPlatziert ? soll.SchlechterPlatziert : soll.BesserPlatziert;

        var (heimTore, auswaertsTore) = GesamtTore(angesetzt);
        string tore = heimGewinnt ? $"{heimTore}:{auswaertsTore}" : $"{auswaertsTore}:{heimTore}";

        if (ergebnis.SiegerMannschaftId is null)
            return $"{anfang}{soll.BesserPlatziert.Name} und {soll.SchlechterPlatziert.Name} trennen sich {tore}, " +
                   "es entscheiden die weiteren Kriterien.";

        string begegnung = $"{anfang}{sieger.Name} gewinnt";
        if (angesetzt.Count > 1)
        {
            // Der Halbzeitstand des Rückspiels aus dem Detailtext gehört nicht hinter die Tore beider Spiele.
            string zusatz = ergebnis.EntscheidungArt == EntscheidungArt.Elfmeterschiessen
                ? Zusatz(ergebnis, heimGewinnt)
                : Mit(SpielErgebnisFormatierer.PaarungsEntscheidung(ergebnis));
            return $"{begegnung} gegen {verlierer.Name}, gesamt {tore}{zusatz}.";
        }

        return ergebnis.EntscheidungArt == EntscheidungArt.Elfmeterschiessen
            ? $"{begegnung} gegen {verlierer.Name}, {tore}{Zusatz(ergebnis, heimGewinnt)}."
            : $"{begegnung} {tore}{Zusatz(ergebnis, heimGewinnt)} gegen {verlierer.Name}.";
    }

    /// <summary>Tore beider Spiele aus Sicht von Heim und Auswärts des letzten.</summary>
    private static (int Heim, int Auswaerts) GesamtTore(IReadOnlyList<Spiel> angesetzt)
    {
        var letztes = angesetzt[^1].Ergebnis!;
        if (angesetzt.Count == 1) return (letztes.HeimToreGesamt, letztes.AuswaertsToreGesamt);

        var (hinspielHeim, rueckspielHeim) = HinRueckspielWertung.GesamtTore(angesetzt[0].Ergebnis!, letztes);
        return (rueckspielHeim, hinspielHeim);
    }

    private static string Zusatz(SpielErgebnis ergebnis, bool ausHeimSicht)
    {
        if (ergebnis.EntscheidungArt == EntscheidungArt.Elfmeterschiessen)
        {
            var (erste, zweite) = ausHeimSicht
                ? (ergebnis.HeimElfmetertore, ergebnis.AuswaertsElfmetertore)
                : (ergebnis.AuswaertsElfmetertore, ergebnis.HeimElfmetertore);
            return $", {erste}:{zweite} im Elfmeterschießen";
        }

        return Mit(SpielErgebnisFormatierer.DetailText(ergebnis, ausHeimSicht));
    }

    private static string Mit(string zusatz) => zusatz.Length == 0 ? "" : $" {zusatz}";
}
