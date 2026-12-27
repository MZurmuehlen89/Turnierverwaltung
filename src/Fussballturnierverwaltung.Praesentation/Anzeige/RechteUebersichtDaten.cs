using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Praesentation.Anzeige;

/// <param name="Darf">Je Spalte von <see cref="RechteUebersichtDaten.Rollen"/>.</param>
public sealed record RechteZeile(string Aktion, IReadOnlyList<bool> Darf);

public sealed record RechteModul(string Name, IReadOnlyList<RechteZeile> Zeilen);

/// <summary>Die Tabelle „Was darf welche Rolle?“ beider Oberflächen (#659), erzeugt aus der
/// <see cref="Rechtetabelle"/>, die auch die Dienste prüfen.</summary>
public static class RechteUebersichtDaten
{
    public const string TITEL = "Was darf welche Rolle?";

    /// <summary>Die Spalten: die Gruppen im Turnier, dahinter der App-Administrator, der alles darf.</summary>
    public static IReadOnlyList<string> Rollen { get; } = [.. RollenOption.Alle.Select(r => r.Name), "App-Administrator"];

    public static IReadOnlyList<RechteModul> Module { get; } =
    [
        .. Rechtetabelle.Alle
            .GroupBy(r => r.Modul)
            .Select(g => new RechteModul(g.Key, [.. g.Select(Zeile)])),
    ];

    private static RechteZeile Zeile(Recht recht) =>
        new(recht.Aktion, [.. RollenOption.Alle.Select(r => recht.GiltFuer(r.Wert)), true]);
}
