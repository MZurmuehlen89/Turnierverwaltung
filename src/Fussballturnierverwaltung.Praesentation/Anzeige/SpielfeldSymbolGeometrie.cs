namespace Fussballturnierverwaltung.Praesentation.Anzeige;

public enum SpielfeldDarstellung
{
    /// <summary>Wo der Block steht, mit Pfeil in die Richtung (Stufe −2 … 2).</summary>
    Grundausrichtung,
    /// <summary>Der Block in der Mitte, blasse Kopien und eine Spanne zeigen, wie weit er sich bewegt (Stufe −1 starr
    /// … 1 flexibel); starr bekommt einen Fixpunkt.</summary>
    Flexibilitaet
}

/// <summary>Was eine Form im Symbol darstellt: das Spielfeld mit seinem Tor oder der Mannschaftsblock mit Pfeil und Spanne.</summary>
public enum SpielfeldFormRolle
{
    Feld,
    Block
}

public readonly record struct SpielfeldPunkt(double X, double Y);

/// <summary>Eine Form des Spielfeld-Symbols auf der Fläche 64 × 24; Farbe und Zustand legt die Oberfläche fest.</summary>
public abstract record SpielfeldForm(SpielfeldFormRolle Rolle, double Deckkraft);

/// <summary>Rechteck, gefüllt oder nur als Rahmen (Strichstärke 1).</summary>
public sealed record SpielfeldRechteck(
    SpielfeldFormRolle Rolle, double Deckkraft, double X, double Y, double Breite, double Hoehe, double Radius, bool Gefuellt)
    : SpielfeldForm(Rolle, Deckkraft);

/// <summary>Linienzug durch mindestens zwei Punkte.</summary>
public sealed record SpielfeldLinienzug(
    SpielfeldFormRolle Rolle, double Deckkraft, double Strichstaerke, IReadOnlyList<SpielfeldPunkt> Punkte)
    : SpielfeldForm(Rolle, Deckkraft);

/// <summary>
/// Geometrie des Spielfeld-Symbols der Spielweise (#667, #797): ein kleines Spielfeld (64 × 24, eigenes Tor links) mit
/// dem Mannschaftsblock. Rein rechnerisch, damit WinUI (Canvas) und Web (SVG) dieselbe Zeichnung bekommen.
/// </summary>
public static class SpielfeldSymbolGeometrie
{
    public const double BREITE = 64;
    public const double HOEHE = 24;

    private const double FELD_DECKKRAFT = 0.45;
    private const double MITTE = 27;
    private const double LINIE = 1.2;

    public static IReadOnlyList<SpielfeldForm> Formen(SpielfeldDarstellung darstellung, int stufe)
    {
        var formen = new List<SpielfeldForm>
        {
            new SpielfeldRechteck(SpielfeldFormRolle.Feld, FELD_DECKKRAFT, 1, 1, 62, 22, 2, false),
            new SpielfeldLinienzug(SpielfeldFormRolle.Feld, FELD_DECKKRAFT, 1, [new(32, 1), new(32, 23)]),
            new SpielfeldRechteck(SpielfeldFormRolle.Feld, FELD_DECKKRAFT, 1, 8, 3, 8, 0, true)
        };
        if (darstellung == SpielfeldDarstellung.Grundausrichtung) GrundausrichtungHinzu(formen, stufe);
        else FlexibilitaetHinzu(formen, stufe);
        return formen;
    }

    private static void GrundausrichtungHinzu(List<SpielfeldForm> formen, int stufe)
    {
        double x = 6 + (stufe + 2) * 9;
        formen.Add(Block(x, 1));
        if (stufe < 0) PfeilHinzu(formen, x - 1, -1);
        else if (stufe > 0) PfeilHinzu(formen, x + 11, 1);
    }

    private static void PfeilHinzu(List<SpielfeldForm> formen, double x, int richtung)
    {
        formen.Add(Linie(new(x, 12), new(x + 4 * richtung, 12)));
        formen.Add(Linie(new(x + 2 * richtung, 10), new(x + 4 * richtung, 12), new(x + 2 * richtung, 14)));
    }

    private static void FlexibilitaetHinzu(List<SpielfeldForm> formen, int stufe)
    {
        double weite = (stufe + 1) * 9;
        if (weite == 0)
        {
            formen.Add(Linie(new(30, 21), new(34, 21)));
            formen.Add(Linie(new(32, 19), new(32, 23)));
        }
        else
        {
            formen.Add(Block(MITTE - weite, 0.25));
            formen.Add(Block(MITTE + weite, 0.25));
            formen.Add(Linie(new(MITTE - weite, 21), new(MITTE + 10 + weite, 21)));
            formen.Add(Linie(new(MITTE - weite, 19), new(MITTE - weite, 23)));
            formen.Add(Linie(new(MITTE + 10 + weite, 19), new(MITTE + 10 + weite, 23)));
        }
        formen.Add(Block(MITTE, 1));
    }

    private static SpielfeldRechteck Block(double x, double deckkraft) =>
        new(SpielfeldFormRolle.Block, deckkraft, x, 5, 10, 14, 1.5, true);

    private static SpielfeldLinienzug Linie(params SpielfeldPunkt[] punkte) =>
        new(SpielfeldFormRolle.Block, 1, LINIE, punkte);
}
