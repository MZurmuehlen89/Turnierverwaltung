using System.Collections;
using System.Reflection;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;

namespace Fussballturnierverwaltung.Tests.Turniere;

/// <summary>#511 (K1/K2): Die Felder einer <see cref="TurnierRunde"/> werden beim Klonen
/// (<c>TurnierKlonService.RundeKopieren</c>) und beim Speichern (<c>TurnierInstanzRepository.RundeUebernehmen</c>)
/// von Hand aufgezählt. Dieser Helfer erzeugt eine Runde, in der jedes einfache Feld einen vom Standard
/// abweichenden Wert hat, und vergleicht zwei Runden Feld für Feld — kommt ein Feld dazu, das eine der Listen
/// vergisst, wird der Test rot. Ein Feld, das der Helfer nicht behandeln kann, lässt den Test ebenfalls scheitern,
/// bis es hier behandelt oder mit Grund in <see cref="Ausnahmen"/> aufgenommen ist.</summary>
internal static class RundenFeldAbdeckung
{
    /// <summary>Die einzige Ausnahmeliste, jeweils mit Grund.</summary>
    private static readonly Dictionary<string, string> Ausnahmen = new()
    {
        [nameof(TurnierRunde.Id)]               = "wird von der Datenbank vergeben",
        [nameof(TurnierRunde.TurnierInstanzId)] = "Fremdschlüssel zum Turnier, wird beim Klonen/Speichern gesetzt",
        [nameof(TurnierRunde.TurnierInstanz)]   = "Navigation",
        [nameof(TurnierRunde.Regelwerk)]        = "Navigation (der Fremdschlüssel RegelwerkId wird geprüft)",
        [nameof(TurnierRunde.StandardRangliste)] = "Navigation (der Fremdschlüssel wird geprüft)",
        [nameof(TurnierRunde.LaenderRangliste)] = "Navigation (der Fremdschlüssel wird geprüft)",
        [nameof(TurnierRunde.Spiele)]           = "Spiele werden nie geklont, Sammlung gehört nicht zur Rundendefinition",
        [nameof(TurnierRunde.Uebergangsregeln)] = "eigener Abgleich bzw. eigene Kopie nach allen Runden, eigene Tests",
        [nameof(TurnierRunde.TabellenBereiche)] = "tiefe Kopie bzw. Abgleich, eigene Prüfung (K3, Tabellenbereich-Tests)"
    };

    /// <summary>Alle Eigenschaften, die dieser Helfer prüft (ohne Ausnahmen).</summary>
    public static IReadOnlyList<PropertyInfo> GeprueftEigenschaften() =>
        [.. typeof(TurnierRunde).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanWrite && !Ausnahmen.ContainsKey(p.Name))];

    /// <summary>Eine Runde, in der jedes geprüfte Feld vom Standard (<c>new TurnierRunde()</c>) abweicht.</summary>
    public static TurnierRunde AbweichendeRunde()
    {
        var runde = new TurnierRunde();
        var standard = new TurnierRunde();
        int index = 0;
        foreach (var eigenschaft in GeprueftEigenschaften())
        {
            index++;
            eigenschaft.SetValue(runde, AbweichenderWert(eigenschaft, eigenschaft.GetValue(standard), index));
        }
        return runde;
    }

    /// <summary>Namen aller Felder, deren Wert in <paramref name="ist"/> von <paramref name="soll"/> abweicht.</summary>
    public static IReadOnlyList<string> Abweichungen(TurnierRunde soll, TurnierRunde ist) =>
        [.. GeprueftEigenschaften()
            .Where(p => !GleicherWert(p.GetValue(soll), p.GetValue(ist)))
            .Select(p => p.Name)];

    private static bool GleicherWert(object? soll, object? ist) =>
        soll is IEnumerable sollListe and not string && ist is IEnumerable istListe
            ? sollListe.Cast<object>().SequenceEqual(istListe.Cast<object>())
            : Equals(soll, ist);

    private static object? AbweichenderWert(PropertyInfo eigenschaft, object? standard, int index)
    {
        var typ = Nullable.GetUnderlyingType(eigenschaft.PropertyType) ?? eigenschaft.PropertyType;

        if (typ == typeof(int)) return 100 + index;
        if (typ == typeof(bool)) return !(standard is true);
        if (typ == typeof(string)) return $"Wert-{eigenschaft.Name}";
        if (typ.IsEnum)
            return Enum.GetValues(typ).Cast<object>().First(w => !Equals(w, standard));
        if (typ == typeof(List<int>)) return new List<int> { index, index + 1 };
        if (typ.IsGenericType && typ.GetGenericTypeDefinition() == typeof(List<>) && typ.GetGenericArguments()[0].IsEnum)
        {
            var liste = (IList)Activator.CreateInstance(typ)!;
            liste.Add(Enum.GetValues(typ.GetGenericArguments()[0]).GetValue(0));
            return liste;
        }

        throw new NotSupportedException(
            $"TurnierRunde.{eigenschaft.Name} ({eigenschaft.PropertyType.Name}) ist neu und wird weder geprüft noch ausgenommen: " +
            "in RundenFeldAbdeckung behandeln oder mit Grund in Ausnahmen aufnehmen und prüfen, dass TurnierKlonService.RundeKopieren " +
            "und TurnierInstanzRepository.RundeUebernehmen das Feld berücksichtigen.");
    }
}
