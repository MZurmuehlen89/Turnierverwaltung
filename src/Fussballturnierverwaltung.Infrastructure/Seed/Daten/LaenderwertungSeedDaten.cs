namespace Fussballturnierverwaltung.Infrastructure.Seed.Daten;

/// <summary>UEFA-Länderwertung nach Bert Kassies, „UEFA Country Ranking 2026“ (Fünfjahreswertung bis einschließlich
/// 2025/26), abgerufen am 28.11.2026 — fester Stand im Seed (Issue #729). Alle 55 UEFA-Mitglieder in der Reihenfolge der
/// Liste, die Punkte mit drei Nachkommastellen wie in der Quelle. Der Rang ergibt sich aus der Position — fortlaufend,
/// auch bei Gleichstand (Belarus und Luxemburg haben beide 6,625). Schlüssel ist der FIFA-Code des Landes.</summary>
internal static class LaenderwertungSeedDaten
{
    public const string RANGLISTE = "UEFA-Länderwertung (Kassies)";
    public static readonly DateOnly DATUM = new(2026, 11, 28);
    public const string QUELLE_TEXT = "UEFA Country Ranking 2026 (Bert Kassies, kassiesa.net/uefa/data/method5/crank2026.html), abgerufen am 28.11.2026";

    public sealed record Eintrag(string FifaCode, decimal Punkte);

    public static readonly IReadOnlyList<Eintrag> Eintraege =
    [
        /*   1 */ new("ENG", 119.519m), new("ITA", 99.946m), new("ESP", 97.046m), new("GER", 92.902m),
        /*   5 */ new("FRA", 83.498m), new("POR", 73.166m), new("NED", 67.929m), new("BEL", 62.250m),
        /*   9 */ new("TUR", 51.875m), new("CZE", 48.525m), new("GRE", 48.412m), new("POL", 46.750m),
        /*  13 */ new("DEN", 42.106m), new("NOR", 41.237m), new("CYP", 35.693m), new("SUI", 34.700m),
        /*  17 */ new("AUT", 33.850m), new("SCO", 32.050m), new("SWE", 29.625m), new("CRO", 28.156m),
        /*  21 */ new("ISR", 27.500m), new("HUN", 27.187m), new("UKR", 25.912m), new("SRB", 25.750m),
        /*  25 */ new("ROU", 25.250m), new("SVN", 24.468m), new("AZE", 22.937m), new("RUS", 22.632m),
        /*  29 */ new("SVK", 22.375m), new("BUL", 21.062m), new("IRL", 17.343m), new("ISL", 16.520m),
        /*  33 */ new("ARM", 15.062m), new("MDA", 14.625m), new("FIN", 14.000m), new("KVX", 13.989m),
        /*  37 */ new("KAZ", 13.750m), new("BIH", 13.718m), new("LVA", 12.875m), new("FRO", 9.750m),
        /*  41 */ new("MLT", 9.000m), new("LIE", 8.500m), new("EST", 8.207m), new("ALB", 8.125m),
        /*  45 */ new("MKD", 7.759m), new("LTU", 7.750m), new("NIR", 7.250m), new("GIB", 7.124m),
        /*  49 */ new("AND", 6.832m), new("BLR", 6.625m), new("LUX", 6.625m), new("MNE", 6.583m),
        /*  53 */ new("GEO", 6.000m), new("WAL", 5.624m), new("SMR", 2.831m)
    ];
}
