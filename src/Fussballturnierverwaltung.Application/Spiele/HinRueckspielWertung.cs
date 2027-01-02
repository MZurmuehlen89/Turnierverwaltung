using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Application.Spiele;

/// <summary>
/// Gesamtwertung einer Paarung mit Hin- und Rückspiel (Issue #346: K.-o., #484: Entscheidungsspiel) und die Fragen, die
/// an beide Arten gestellt werden: Hinspiel, Rückspiel, braucht es eine Entscheidung. Gemeinsam genutzt von
/// <see cref="SiegerErmittlung"/>, <see cref="Simulation.SimulationsService"/>
/// (Entscheidungsverfahren nur bei ausgeglichenem Gesamtergebnis) und der WinUi-Ergebniseingabe
/// (Vorschlag der Entscheidungsart). Im Rückspiel sind die Rollen vertauscht: dessen Heimteam war im
/// Hinspiel das Auswärtsteam.
/// </summary>
public static class HinRueckspielWertung
{
    /// <summary>Hinspiel einer Paarung mit Rückspiel — entscheidet für sich allein nichts.</summary>
    public static bool IstHinspiel(Spiel spiel, TurnierRunde runde) =>
        spiel.IstEntscheidungsHinspiel
        || (!spiel.IstRueckspiel && runde.MitRueckspiel && runde.Rundenart.IstKoRunde());

    /// <summary>Rückspiel einer Paarung — sein Ergebnis trägt den Gesamtsieger.</summary>
    public static bool IstRueckspiel(Spiel spiel, TurnierRunde runde) =>
        spiel.IstRueckspiel && spiel.HinspielId is not null && (spiel.IstEntscheidungsspiel || runde.Rundenart.IstKoRunde());

    /// <summary>Ob ein Gleichstand noch entschieden wird (Verlängerung, Elfmeterschießen …): im K.-o.-Einzel- und
    /// -Rückspiel und im entscheidenden Entscheidungsspiel.</summary>
    public static bool BrauchtEntscheidung(Spiel spiel, TurnierRunde runde) =>
        !IstHinspiel(spiel, runde) && (spiel.IstEntscheidungsspiel || runde.Rundenart.IstKoRunde());

    /// <summary>Wie <see cref="BrauchtEntscheidung"/>, aber ohne die Entscheidungsspiele, die remis enden dürfen.</summary>
    public static bool BrauchtSieger(Spiel spiel, TurnierRunde runde) =>
        BrauchtEntscheidung(spiel, runde) && !spiel.EntscheidungsRemisErlaubt;

    /// <summary>Die Auswärtstorregel der Runde (AD-001); bei Entscheidungsspielen gibt es keine.</summary>
    public static bool AuswaertstorRegel(Spiel spiel, TurnierRunde runde) =>
        runde.AuswaertstorRegelAktiv && !spiel.IstEntscheidungsspiel;

    /// <summary>Tore einer Seite des Hinspiels. Altbestand kann noch Hinspiele mit Verlängerung
    /// enthalten (vor #346 lief dort das Entscheidungsverfahren) — die zählen mit.</summary>
    public static int HinspielTore(SpielErgebnis hinspiel, bool heim) => heim
        ? hinspiel.HeimToreRegulaer      + (hinspiel.HeimToreVerlaengerung      ?? 0)
        : hinspiel.AuswaertsToreRegulaer + (hinspiel.AuswaertsToreVerlaengerung ?? 0);

    /// <summary>Gesamtergebnis einer entschiedenen oder laufenden Paarung aus Sicht des Hinspiels (Issue #340):
    /// Tore des Hinspiel-Heimteams (Team A) und des Hinspiel-Auswärtsteams (Team B) über beide Spiele, jeweils
    /// inklusive Verlängerung, ohne Elfmeterschießen.</summary>
    public static (int TeamA, int TeamB) GesamtTore(SpielErgebnis hinspiel, SpielErgebnis rueckspiel) =>
        (HinspielTore(hinspiel, heim: true)  + rueckspiel.AuswaertsToreGesamt,
         HinspielTore(hinspiel, heim: false) + rueckspiel.HeimToreGesamt);

    /// <summary>True, wenn nach der regulären Spielzeit des Rückspiels weder das Gesamtergebnis noch —
    /// bei aktiver Auswärtstorregel (AD-001) — die Auswärtstore entscheiden, also das
    /// Entscheidungsverfahren (Verlängerung/Elfmeterschießen) im Rückspiel fällig ist.</summary>
    public static bool EntscheidungsverfahrenNoetig(
        int hinspielHeimTore, int hinspielAuswaertsTore,
        int rueckspielHeimTore, int rueckspielAuswaertsTore,
        bool auswaertstorRegelAktiv)
        => Gesamtwertung(hinspielHeimTore, hinspielAuswaertsTore, rueckspielHeimTore, rueckspielAuswaertsTore,
                         auswaertstorRegelAktiv) == 0;

    /// <summary>Wer nach der regulären Spielzeit des Rückspiels weiter ist: &gt; 0 das Rückspiel-Heimteam, &lt; 0 der
    /// Rückspiel-Gast, 0 keiner (Entscheidungsverfahren). Erst der Gesamtstand, bei Gleichstand und aktiver Regel
    /// die Auswärtstore (AD-001). Die Risikostufe im Rückspiel bemisst sich danach (#671).</summary>
    public static int Gesamtwertung(
        int hinspielHeimTore, int hinspielAuswaertsTore,
        int rueckspielHeimTore, int rueckspielAuswaertsTore,
        bool auswaertstorRegelAktiv)
    {
        // Team A = Hinspiel-Heim = Rückspiel-Auswärts; Team B umgekehrt.
        int teamA = hinspielHeimTore      + rueckspielAuswaertsTore;
        int teamB = hinspielAuswaertsTore + rueckspielHeimTore;
        if (teamA != teamB) return Math.Sign(teamB - teamA);

        // Auswärtstore: Team B traf auswärts im Hinspiel, Team A auswärts im Rückspiel.
        return auswaertstorRegelAktiv ? Math.Sign(hinspielAuswaertsTore - rueckspielAuswaertsTore) : 0;
    }
}
