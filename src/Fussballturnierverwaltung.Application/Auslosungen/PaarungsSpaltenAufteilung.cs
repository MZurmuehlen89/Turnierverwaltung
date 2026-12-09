namespace Fussballturnierverwaltung.Application.Auslosungen;

/// <summary>Vorgaben der Spaltenansicht: höchstens <paramref name="ZeilenJeSpalte"/> Paarungen je Spalte, die
/// Spaltenbreite liegt zwischen Mindest- (bestimmt, wie viele Spalten Platz haben) und Höchstbreite.</summary>
public sealed record PaarungsSpaltenGrenzen(int ZeilenJeSpalte, double MinSpaltenBreite, double MaxSpaltenBreite);

/// <summary>Issue #507: Aufteilung der Paarungen auf Seiten, Spalten und Zeilen (#407) ohne Oberfläche.
/// Zwei Spalten stehen immer nebeneinander, weitere nur bei genügend Breite — sonst wird geblättert.</summary>
/// <param name="Seiten">Anzahl der Seiten zum Blättern.</param>
/// <param name="Spalten">Spalten je Seite.</param>
/// <param name="Zeilen">Paarungen je Spalte.</param>
/// <param name="SpaltenBreite">Breite einer Spalte ohne Abstand, zwischen 0 und der Höchstbreite.</param>
public sealed record PaarungsSpaltenAufteilung(int Seiten, int Spalten, int Zeilen, double SpaltenBreite)
{
    public const double SPALTEN_ABSTAND = 32;

    /// <param name="anzahl">Anzahl der Paarungen (mindestens 1).</param>
    /// <param name="breite">Verfügbare Breite; vor dem ersten Layout 0 — dann mit zwei Spalten beginnen.</param>
    public static PaarungsSpaltenAufteilung Berechnen(int anzahl, double breite, PaarungsSpaltenGrenzen grenzen)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(anzahl, 1);

        int zeilenMax = Math.Max(1, grenzen.ZeilenJeSpalte);
        int spaltenGesamt = (int)Math.Ceiling(anzahl / (double)zeilenMax);
        int passend = breite <= 0
            ? 2
            : Math.Max(2, (int)Math.Floor((breite + SPALTEN_ABSTAND) / (grenzen.MinSpaltenBreite + SPALTEN_ABSTAND)));

        // Seiten und Spalten ausgleichen: 32 Paarungen bei Platz für drei Spalten → 2 Seiten mit je zwei
        // Spalten (16 + 16) statt 24 + 8; 12 Paarungen → 6 + 6 statt 8 + 4.
        int seiten = (int)Math.Ceiling(spaltenGesamt / (double)passend);
        int spalten = (int)Math.Ceiling(spaltenGesamt / (double)seiten);
        int zeilen = (int)Math.Ceiling(anzahl / (double)(seiten * spalten));

        double spaltenBreite = breite <= 0
            ? grenzen.MinSpaltenBreite
            : Math.Clamp((breite - SPALTEN_ABSTAND * (spalten - 1)) / spalten, 0, grenzen.MaxSpaltenBreite);

        return new PaarungsSpaltenAufteilung(seiten, spalten, zeilen, spaltenBreite);
    }

    /// <summary>Index der ersten Paarung auf <paramref name="seite"/> (0-basiert).</summary>
    public int ErsterIndex(int seite) => seite * Spalten * Zeilen;
}
