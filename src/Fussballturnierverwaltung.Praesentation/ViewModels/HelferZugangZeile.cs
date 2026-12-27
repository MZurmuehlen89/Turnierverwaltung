using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Ein Zugang in der Liste (#658). Erbt <see cref="BasisEntitaet"/> nur für <see cref="AuswahlWechsel{T}"/>.
/// Gleiche Bezeichnungen bleiben über die <see cref="Kennung"/> unterscheidbar (K13).</summary>
public sealed class HelferZugangZeile : BasisEntitaet
{
    public required string Bezeichnung { get; init; }

    /// <summary>UTC.</summary>
    public required DateTime GueltigBis { get; init; }

    /// <summary>Frist in Ortszeit, z. B. „bis 12.06.2027 23:59“.</summary>
    public required string Frist { get; init; }

    public required ZugangsZustand Zustand { get; init; }

    public string Kennung => $"#{Id}";

    public string ZustandText => Zustand switch
    {
        ZugangsZustand.Angemeldet => "Angemeldet",
        ZugangsZustand.Abgelaufen => "Abgelaufen",
        ZugangsZustand.Gesperrt => "Gesperrt",
        _ => "Nicht angemeldet",
    };

    public override string ToString() => $"{Bezeichnung} {Kennung}";
}
