namespace Fussballturnierverwaltung.Application.Validierung;

/// <summary>Fachliche Obergrenzen der Eingaben, von denen Rechenzeit oder Speicher abhängen (#862). Gelten in den
/// Validatoren und in den Berechnungen selbst, nicht nur im Eingabefeld.</summary>
public static class Obergrenzen
{
    /// <summary>Je Turnier und je Runde (Eingang und Ausgang).</summary>
    public const int MANNSCHAFTEN = 256;

    /// <summary>Je Runde.</summary>
    public const int GRUPPEN = 64;

    /// <summary>Schweizer System.</summary>
    public const int SPIELTAGE = 50;

    public const int LOSTOEPFE = 32;

    /// <summary>Je Turnier.</summary>
    public const int RUNDEN = 32;

    /// <summary>Je Turnier.</summary>
    public const int UEBERGANGSREGELN = 1000;

    /// <summary>Je Mannschaft und Eingabefeld.</summary>
    public const int TORE = 199;

    /// <summary>Meldung zu <see cref="TORE"/> – dieselbe im Validator und in den Formularen.</summary>
    public static string ToreMeldung => $"Höchstens {TORE} Tore je Mannschaft sind möglich.";

    /// <summary>Meldung zu <see cref="LOSTOEPFE"/> – dieselbe im Dienst und in den Formularen.</summary>
    public static string LostoepfeMeldung => $"Höchstens {LOSTOEPFE} Lostöpfe sind möglich.";
}
