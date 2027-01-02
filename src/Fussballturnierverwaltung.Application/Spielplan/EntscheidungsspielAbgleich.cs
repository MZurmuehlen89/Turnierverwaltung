using Fussballturnierverwaltung.Application.Tabelle;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Application.Spielplan;

/// <summary>Ein Entscheidungsspiel, das noch anzulegen ist.</summary>
internal sealed record FehlendesEntscheidungsspiel(EntscheidungsspielSoll Soll, int? GruppenNummer);

internal sealed record EntscheidungsspielAenderung(
    IReadOnlyList<Spiel> Entfernen, IReadOnlyList<FehlendesEntscheidungsspiel> Anlegen)
{
    public bool IstLeer => Entfernen.Count == 0 && Anlegen.Count == 0;
}

/// <summary>Vergleicht die Entscheidungsspiele, die nach dem Tabellenstand bestehen sollen, mit den angesetzten
/// (#484). Rein: gespeichert wird in der <see cref="EntscheidungsspielAutomatik"/>.</summary>
internal static class EntscheidungsspielAbgleich
{
    public static EntscheidungsspielAenderung Ermitteln(
        IReadOnlyList<EntscheidungsspielStand> staende, IReadOnlyList<Spiel> vorhandene)
    {
        var behalten = new HashSet<Spiel>();
        var anlegen = new List<FehlendesEntscheidungsspiel>();
        foreach (var stand in staende)
        {
            foreach (var soll in stand.Soll())
            {
                var passende = Passende(vorhandene, stand.GruppenNummer, soll);
                if (passende.Count > 0) behalten.UnionWith(passende);
                else anlegen.Add(new FehlendesEntscheidungsspiel(soll, stand.GruppenNummer));
            }
        }
        return new EntscheidungsspielAenderung([.. vorhandene.Where(s => !behalten.Contains(s))], anlegen);
    }

    /// <summary>Die Spiele dieser Paarung an dieser Grenze, sonst leer. Mit Ergebnis bleibt sie auch bei getauschtem
    /// Heimrecht (K7: gleiche Paarung behält das Ergebnis); ohne Ergebnis wird sie dann neu angesetzt, ebenso bei
    /// geändertem Spielort oder Remis.</summary>
    private static List<Spiel> Passende(IReadOnlyList<Spiel> vorhandene, int? gruppenNummer, EntscheidungsspielSoll soll)
    {
        var (besser, schlechter) = (soll.BesserPlatziert.Id, soll.SchlechterPlatziert.Id);
        var paarung = vorhandene
            .Where(s => s.GruppenNummer == gruppenNummer && s.EntscheidetPlatz == soll.Grenze.Platz
                && ((s.HeimMannschaftId == besser && s.AuswaertsMannschaftId == schlechter)
                    || (s.HeimMannschaftId == schlechter && s.AuswaertsMannschaftId == besser)))
            .ToList();

        bool vollstaendig = paarung.Count == (soll.Grenze.Regel.Format == EntscheidungsspielFormat.HinUndRueckspiel ? 2 : 1);
        bool passt = vollstaendig && (paarung.Exists(s => s.Ergebnis is not null)
            || paarung.TrueForAll(s => WieNeuAngesetzt(s, soll)));
        return passt ? paarung : [];
    }

    private static bool WieNeuAngesetzt(Spiel spiel, EntscheidungsspielSoll soll) =>
        spiel.HeimMannschaftId == (spiel.IstEntscheidungsHinspiel ? soll.SchlechterPlatziert.Id : soll.BesserPlatziert.Id)
        && spiel.EntscheidungsRemisErlaubt == soll.Grenze.Regel.RemisErlaubt
        && spiel.NeutralerSpielort == NeutralerPlatz(soll);

    private static bool NeutralerPlatz(EntscheidungsspielSoll soll) =>
        soll.Grenze.Regel.Spielort == EntscheidungsspielOrt.Neutral;

    /// <summary>Die neuen Spiele zu <paramref name="fehlend"/>, fortlaufend ab <paramref name="ersteSpielnummer"/>:
    /// ein Spiel beim besser Platzierten, oder Hinspiel beim schlechter und Rückspiel beim besser Platzierten.</summary>
    public static IReadOnlyList<Spiel> NeueSpiele(
        IEnumerable<FehlendesEntscheidungsspiel> fehlend, int turnierInstanzId, int turnierRundeId, int ersteSpielnummer)
    {
        var spiele = new List<Spiel>();
        foreach (var (soll, gruppenNummer) in fehlend)
        {
            Spiel Neu(int heimId, int auswaertsId) => new()
            {
                TurnierInstanzId = turnierInstanzId,
                TurnierRundeId = turnierRundeId,
                Spielnummer = ersteSpielnummer + spiele.Count,
                GruppenNummer = gruppenNummer,
                HeimMannschaftId = heimId,
                AuswaertsMannschaftId = auswaertsId,
                Status = SpielStatus.Geplant,
                EntscheidetPlatz = soll.Grenze.Platz,
                EntscheidungsRemisErlaubt = soll.Grenze.Regel.RemisErlaubt,
                NeutralerSpielort = NeutralerPlatz(soll)
            };

            if (soll.Grenze.Regel.Format == EntscheidungsspielFormat.Einzelspiel)
            {
                spiele.Add(Neu(soll.BesserPlatziert.Id, soll.SchlechterPlatziert.Id));
                continue;
            }

            var hinspiel = Neu(soll.SchlechterPlatziert.Id, soll.BesserPlatziert.Id);
            hinspiel.IstEntscheidungsHinspiel = true;
            spiele.Add(hinspiel);
            var rueckspiel = Neu(soll.BesserPlatziert.Id, soll.SchlechterPlatziert.Id);
            rueckspiel.IstRueckspiel = true;
            rueckspiel.Hinspiel = hinspiel;
            spiele.Add(rueckspiel);
        }
        return spiele;
    }
}
