using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Ein Zugang in der Liste (#658). Erbt <see cref="BasisEntitaet"/> nur für <see cref="AuswahlWechsel{T}"/>.
/// Gleiche Bezeichnungen bleiben über die <see cref="Kennung"/> unterscheidbar (K13).</summary>
public sealed class HelferZugangZeile : BasisEntitaet
{
    public required string Bezeichnung { get; init; }

    /// <summary>UTC; null = unbefristet.</summary>
    public required DateTime? GueltigBis { get; init; }

    /// <summary>Frist in Ortszeit, z. B. „bis 12.06.2027 23:59“, oder „unbefristet“.</summary>
    public required string Frist { get; init; }

    public required BenutzerZustand Zustand { get; init; }

    public required bool IstAppAdministrator { get; init; }

    public string Kennung => $"#{Id}";

    public string ZustandText => Zustand switch
    {
        BenutzerZustand.Angemeldet => "Angemeldet",
        BenutzerZustand.Abgelaufen => "Abgelaufen",
        BenutzerZustand.Deaktiviert => "Gesperrt",
        _ => "Nicht angemeldet",
    };

    public override string ToString() => $"{Bezeichnung} {Kennung}";
}
