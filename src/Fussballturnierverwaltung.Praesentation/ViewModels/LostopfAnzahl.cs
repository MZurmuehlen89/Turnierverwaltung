using Fussballturnierverwaltung.Application.Abstraktionen;
using Fussballturnierverwaltung.Application.Validierung;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>#862: Prüfung der Lostopfanzahl für „Neue Auslosung“ und die Kopfdaten.</summary>
internal static class LostopfAnzahl
{
    public const string FELD = "AnzahlLostoepfe";

    public static IReadOnlyList<Feldfehler> Pruefen(int anzahl) =>
        anzahl > Obergrenzen.LOSTOEPFE ? [new Feldfehler(Obergrenzen.LostoepfeMeldung, FELD)] : [];
}
