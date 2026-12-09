namespace Fussballturnierverwaltung.Application.Simulation;

/// <summary>Issue #507: Geometrie des kompakten Zeitstrahls (#341) ohne Oberfläche – Segmentbreiten und die
/// x-Position einer Spielminute. Segmente sind je Halbzeit bzw. Verlängerungshälfte (von, bis) in Spielminuten;
/// die Breite ist proportional zur Dauer, die Verlängerungshälften sind also je ein Drittel einer Halbzeit breit.</summary>
public sealed class ZeitstrahlLayout
{
    public const double SEGMENT_LUECKE = 3;

    private static readonly (int Von, int Bis)[] _segmenteRegulaer      = [(0, 45), (45, 90)];
    private static readonly (int Von, int Bis)[] _segmenteVerlaengerung = [(0, 45), (45, 90), (90, 105), (105, 120)];

    private readonly (int Von, int Bis)[] _segmente;

    /// <summary>Breite je Segment in Pixeln (nie negativ; 0 bei Breite 0 oder kleiner als die Lücken).</summary>
    public IReadOnlyList<double> SegmentBreiten { get; }

    public ZeitstrahlLayout(double breite, bool mitVerlaengerung)
    {
        _segmente = mitVerlaengerung ? _segmenteVerlaengerung : _segmenteRegulaer;
        double nutzbar = Math.Max(0, breite - (_segmente.Length - 1) * SEGMENT_LUECKE);
        int gesamtMinuten = _segmente[^1].Bis;
        SegmentBreiten = _segmente.Select(s => nutzbar * (s.Bis - s.Von) / gesamtMinuten).ToArray();
    }

    /// <summary>Breite der Spalte <paramref name="index"/> der Segmentleiste (Segment, Lücke, Segment, …);
    /// nicht benötigte Verlängerungsspalten sind 0 breit.</summary>
    public double SpaltenBreite(int index)
    {
        int segmentIndex = index / 2;
        return index % 2 == 0
            ? (segmentIndex < SegmentBreiten.Count ? SegmentBreiten[segmentIndex] : 0)
            : (segmentIndex + 1 < SegmentBreiten.Count ? SEGMENT_LUECKE : 0);
    }

    public double XFuerMinute(int minute)
    {
        double start = 0;
        for (int i = 0; i < _segmente.Length; i++)
        {
            var (von, bis) = _segmente[i];
            if (minute <= bis || i == _segmente.Length - 1)
            {
                double anteil = Math.Clamp((double)(minute - von) / (bis - von), 0, 1);
                return start + anteil * SegmentBreiten[i];
            }
            start += SegmentBreiten[i] + SEGMENT_LUECKE;
        }
        return start;
    }
}
