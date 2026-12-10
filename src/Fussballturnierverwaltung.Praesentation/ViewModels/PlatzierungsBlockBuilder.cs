using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Ein Platz im Block „Platzierungen“; <paramref name="Erlaeuterung"/> nennt, wodurch er feststeht.</summary>
public record PlatzierungsZeile(int Platz, Mannschaft Mannschaft, string Erlaeuterung)
{
    public string PlatzText => $"{Platz}.";
    public bool IstSieger => Platz == 1;
    public double NamensGroesse => IstSieger ? 16 : 13;

    /// <summary>Der Sieger bekommt eine eigene Kennung, damit GUI-Tests ihn direkt lesen können (#527).</summary>
    public string AutomationId => IstSieger ? "Statistik.Turniersieger" : "Statistik.Platzierung";
}

/// <summary>Block „Platzierungen“ bzw. „Meister“ oben auf der Turnierseite der Statistik (#527).
/// <paramref name="Hinweis"/> steht, solange der Sieger offen ist.</summary>
public record PlatzierungsBlock(string Titel, IReadOnlyList<PlatzierungsZeile> Zeilen, string? Hinweis)
{
    public bool HatHinweis => Hinweis is not null;
}

/// <summary>Baut den <see cref="PlatzierungsBlock"/> aus dem <see cref="Turnierausgang"/>; die Texte kommen aus
/// <see cref="TurnierausgangText"/>.</summary>
public static class PlatzierungsBlockBuilder
{
    /// <summary><c>null</c>, wenn das Turnier keinen Sieger kürt.</summary>
    public static PlatzierungsBlock? Erstellen(Turnierausgang ausgang) => ausgang.Art == TurnierausgangArt.Keiner
        ? null
        : new PlatzierungsBlock(
            ausgang.Art == TurnierausgangArt.Tabelle ? "Meister" : "Platzierungen",
            [.. ausgang.Plaetze.Select(p => new PlatzierungsZeile(p.Platz, p.Mannschaft, TurnierausgangText.Erlaeuterung(p, ausgang)))],
            TurnierausgangText.Hinweis(ausgang));
}
