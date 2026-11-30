using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;

namespace Fussballturnierverwaltung.Application.Spielplan;

/// <summary>Anzeigetext eines Gruppen-Platzhalters (#710). Der gespeicherte Name bleibt der Schlüssel mit
/// Buchstaben („1. Gruppe C“); hat die Quellrunde Nummern, wird nur die Anzeige übersetzt („1. Gruppe 3“).
/// Quellrunde ist dieselbe wie bei der Auflösung (<see cref="Gruppenbezeichnungen.VorhergehendeGruppenphase"/>).</summary>
public static class PlatzhalterAnzeige
{
    public static string? Text(string? name, TurnierRunde zielrunde, IReadOnlyList<TurnierRunde> alleRunden)
    {
        if (string.IsNullOrWhiteSpace(name)) return name;

        var quelle = Gruppenbezeichnungen.VorhergehendeGruppenphase(zielrunde, alleRunden);
        if (quelle is null || Gruppenbezeichnungen.Bestimmen(quelle, alleRunden) != Gruppenbezeichnung.Nummern)
            return name;

        return Uebersetzen(name);
    }

    private static string Uebersetzen(string name)
    {
        if (Kombinationstabelle.KandidatenGruppen(name) is { } kandidaten)
            return name[..(name.LastIndexOf(' ') + 1)] + string.Join('/', kandidaten.Select(Nummer));

        if (PlatzhalterNamen.Erkennen(name) is PlatzhalterBezug.GruppenRang rang && EinBuchstabe(rang.GruppenKennung))
            return name[..(name.LastIndexOf(' ') + 1)] + Nummer(rang.GruppenKennung);

        return name;
    }

    private static bool EinBuchstabe(string kennung) => kennung.Length == 1 && char.IsLetter(kennung[0]);

    private static string Nummer(string buchstabe) => (char.ToUpperInvariant(buchstabe[0]) - 'A' + 1).ToString();
}
