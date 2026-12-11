using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.GuiTests.Seiten;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Testturnier aus der Seed-Vorlage „Mini-Turnier, 8 Teams“ (#522): zwei Vierergruppen → Halbfinale →
/// Spiel um Platz 3 und Finale, 16 Spiele. Ohne Länderfilter, die Töpfe lassen sich daher aus einer beliebigen
/// Rangliste automatisch befüllen.</summary>
internal static class MiniTurnier
{
    public const string VORLAGE = "Mini-Turnier";
    public const string VARIANTE = "8 Teams";
    public const string RANGLISTE = "Ligapyramide Deutschland 2025/26";

    public const string GRUPPENPHASE = "Gruppenphase";
    public const string HALBFINALE = "Halbfinale";
    public const string SPIEL_UM_PLATZ_DREI = "Spiel um Platz 3";
    public const string FINALE = "Finale";

    public const int TEAMS = 8;
    public const int SPIELE_GRUPPENPHASE = 12;
    public const int SPIELE_GESAMT = 16;

    /// <summary>K.-o.-Runden nach der Gruppenphase mit ihrer Spielzahl; jede braucht eine eigene Auslosung, deren
    /// Töpfe sich mit den Qualifikanten der Vorrunde befüllen.</summary>
    public static IReadOnlyList<(string Runde, int Spiele)> KoRunden { get; } =
        [(HALBFINALE, 2), (SPIEL_UM_PLATZ_DREI, 1), (FINALE, 1)];

    /// <summary>Wie weit <see cref="Aufbauen"/> das Turnier ohne Klicks bringt.</summary>
    public enum Stand
    {
        /// <summary>Auslosung der Gruppenphase angelegt, Töpfe aus der Rangliste befüllt, nicht ausgelost.</summary>
        GruppenauslosungVorbereitet,
        GruppenAusgelost,
        GruppenSimuliert,
        HalbfinaleAusgelost,
        HalbfinaleSimuliert,
        /// <summary>Alle K.-o.-Runden ausgelost und simuliert, das Turnier ist entschieden.</summary>
        Komplett,
    }

    /// <summary>Legt ein Mini-Turnier an und bringt es über die Dienste bis <paramref name="bis"/> (#780); liefert seinen
    /// Namen. Öffnen: <c>Hauptfenster.TurnierdurchfuehrungOeffnenFuer</c>.</summary>
    public static string Aufbauen(Szenarioaufbau aufbau, Stand bis, Auslosungsart? auslosungsart = null, string rangliste = RANGLISTE)
    {
        string turnier = aufbau.TurnierAusVorlage(VORLAGE, VARIANTE);
        aufbau.AuslosungVorbereiten(turnier, GRUPPENPHASE, auslosungsart, rangliste);
        if (bis == Stand.GruppenauslosungVorbereitet) return turnier;

        aufbau.Auslosen(turnier, GRUPPENPHASE);
        if (bis == Stand.GruppenAusgelost) return turnier;

        aufbau.RundeSimulieren(turnier, GRUPPENPHASE);
        if (bis == Stand.GruppenSimuliert) return turnier;

        foreach (var (runde, _) in KoRunden)
        {
            // Die Rangliste bleibt in der Auslosungsseite gewählt, auch für die K.-o.-Runden: Der Klickweg befüllt deren
            // Töpfe mit derselben, und ohne Rangliste wäre die Automatik nicht möglich.
            aufbau.AuslosungVorbereiten(turnier, runde, rangliste: rangliste);
            aufbau.Auslosen(turnier, runde);
            if (bis == Stand.HalbfinaleAusgelost && runde == HALBFINALE) return turnier;
            aufbau.RundeSimulieren(turnier, runde);
            if (bis == Stand.HalbfinaleSimuliert && runde == HALBFINALE) return turnier;
        }
        return turnier;
    }

    /// <summary>Legt ein neues Mini-Turnier unter eindeutigem Namen an, öffnet es in der Turnierdurchführung und
    /// bereitet die Auslosung der Gruppenphase bis zu befüllten Töpfen aus <paramref name="rangliste"/> vor.</summary>
    public static (TurnierdurchfuehrungSeite Turnier, AuslosungReiter Auslosung) GruppenauslosungVorbereiten(
        Hauptfenster hauptfenster, string? auslosungsart = null, string rangliste = RANGLISTE)
    {
        var turnier = hauptfenster.TurnierAusVorlageAnlegen(VORLAGE, VARIANTE);
        var auslosung = turnier.Auslosung();
        auslosung.Anlegen(GRUPPENPHASE, auslosungsart);
        auslosung.RanglisteWaehlen(rangliste);
        auslosung.ToepfeAutomatischBefuellen();
        return (turnier, auslosung);
    }
}
