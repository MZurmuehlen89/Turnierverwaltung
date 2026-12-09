using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Application.Tabelle;

/// <summary>Warum eine Runde keine Punkte übernehmen kann (#355).</summary>
public enum PunkteuebernahmeHindernis
{
    ZielOhneTabelle,
    NichtGenauEineQuelle,
    QuelleOhneTabelle
}

/// <summary>Die Bedingung der Punkteübernahme (#355, #725): Die Runde hat eine Tabelle und wird über Übergangsregeln aus
/// genau einer Runde mit Tabelle gespeist. Formular und <c>UebergangsregelValidator</c> prüfen damit dieselbe Regel; welche
/// Quellen zählen, bestimmt jeder selbst (das Formular schon Blöcke ohne Zeilen, der Validator nur gültige Regeln).</summary>
public static class PunkteuebernahmeVoraussetzung
{
    /// <summary><c>null</c>, wenn die Übernahme möglich ist; sonst das erste Hindernis in der Reihenfolge Ziel, Anzahl
    /// der Quellen, Quelle. <paramref name="quellArten"/> enthält die Rundenart jeder verschiedenen Quellrunde einmal.</summary>
    public static PunkteuebernahmeHindernis? Pruefen(Rundenart zielArt, IReadOnlyList<Rundenart> quellArten)
    {
        if (!TabellenZonen.HatTabelle(zielArt)) return PunkteuebernahmeHindernis.ZielOhneTabelle;
        if (quellArten.Count != 1) return PunkteuebernahmeHindernis.NichtGenauEineQuelle;
        return TabellenZonen.HatTabelle(quellArten[0]) ? null : PunkteuebernahmeHindernis.QuelleOhneTabelle;
    }
}
