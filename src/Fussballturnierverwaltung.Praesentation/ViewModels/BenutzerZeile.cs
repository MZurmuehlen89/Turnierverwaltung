using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Ein Benutzer in der Liste (#847). Erbt <see cref="BasisEntitaet"/> nur für <see cref="AuswahlWechsel{T}"/>.
/// Gleiche Namen bleiben über die <see cref="Kennung"/> unterscheidbar.</summary>
public sealed class BenutzerZeile : BasisEntitaet
{
    /// <summary>Leer bei Anonymisierten.</summary>
    public required string Name { get; init; }

    /// <summary>UTC; null = unbefristet.</summary>
    public required DateTime? GueltigBis { get; init; }

    /// <summary>Frist in Ortszeit, z. B. „bis 12.06.2027 23:59“, oder „unbefristet“.</summary>
    public required string Frist { get; init; }

    public required BenutzerZustand Zustand { get; init; }

    public required bool IstAppAdministrator { get; init; }

    /// <summary>Nur wer noch nie angemeldet war (K6).</summary>
    public required bool IstLoeschbar { get; init; }

    /// <summary>In Ortszeit; null = noch nie angemeldet.</summary>
    public required DateTime? LetzteAnmeldung { get; init; }

    /// <summary>Warum sich der Benutzer nicht löschen lässt und was stattdessen geht; null, wenn er sich löschen lässt.</summary>
    public string? LoeschHinweis => IstLoeschbar || LetzteAnmeldung is not { } zuletzt
        ? null
        : $"Nicht löschbar: Die letzte Anmeldung war am {zuletzt:dd.MM.yyyy HH:mm}." + Zustand switch
        {
            BenutzerZustand.Anonymisiert => "",
            BenutzerZustand.Deaktiviert => " Du kannst ihn anonymisieren.",
            _ => " Du kannst ihn deaktivieren oder anonymisieren.",
        };

    public bool IstAnonymisiert => Zustand == BenutzerZustand.Anonymisiert;

    public bool IstDeaktiviert => Zustand is BenutzerZustand.Deaktiviert or BenutzerZustand.Anonymisiert;

    public string Kennung => $"#{Id}";

    public string Titel => IstAnonymisiert ? $"Anonymisiert {Kennung}" : Name;

    public string Untertitel => IstAnonymisiert
        ? "Anonymisiert"
        : string.Join(" · ", new[] { Kennung, ZustandText, Frist, IstAppAdministrator ? "App-Administrator" : null }
            .Where(t => t is not null));

    public string ZustandText => Zustand switch
    {
        BenutzerZustand.Angemeldet => "Angemeldet",
        BenutzerZustand.Abgelaufen => "Abgelaufen",
        BenutzerZustand.Deaktiviert => "Deaktiviert",
        BenutzerZustand.Anonymisiert => "Anonymisiert",
        _ => "Nicht angemeldet",
    };

    public override string ToString() => IstAnonymisiert ? Titel : $"{Name} {Kennung}";
}
