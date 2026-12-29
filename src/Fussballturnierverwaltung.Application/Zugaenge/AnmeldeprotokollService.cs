using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;

namespace Fussballturnierverwaltung.Application.Zugaenge;

/// <param name="HatMehr">Es gibt noch ältere Einträge.</param>
public sealed record AnmeldeprotokollAusschnitt(IReadOnlyList<Anmeldeeintrag> Eintraege, bool HatMehr);

/// <summary>Liest das Anmeldeprotokoll (#846), nur für den App-Administrator.</summary>
public sealed class AnmeldeprotokollService(IAnmeldeprotokollRepository repository, IAktuellerBenutzer benutzer)
{
    public const int JE_SEITE = 100;

    /// <param name="vorId">Id des ältesten schon gezeigten Eintrags; null = die neuesten.</param>
    public async Task<AnmeldeprotokollAusschnitt> SeiteAbrufenAsync(int? vorId = null, CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.ProtokollAnsehen);
        var eintraege = await repository.NeuesteAsync(vorId, JE_SEITE + 1, ct);
        return new([.. eintraege.Take(JE_SEITE)], eintraege.Count > JE_SEITE);
    }
}
