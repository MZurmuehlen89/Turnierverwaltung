using System.Globalization;
using System.Security.Claims;
using Fussballturnierverwaltung.Application.Zugaenge;

namespace Fussballturnierverwaltung.Web.Anmeldung;

/// <summary>Inhalt des Anmelde-Cookies (#658): nur Verweise. Was der Benutzer heißt und ob er noch darf, steht in der
/// Datenbank und wird bei jeder Anfrage gelesen (<see cref="AnmeldePruefung"/>).</summary>
/// <param name="Kennung">Beim Helfer die Kennung des Geräts, beim Administrator die des Serverlaufs.</param>
public sealed record Anmeldedaten(BenutzerArt Art, string Kennung, int? ZugangId = null)
{
    private const string ART = "art";
    private const string KENNUNG = "kennung";
    private const string ZUGANG = "zugang";

    public ClaimsPrincipal AlsPrincipal()
    {
        List<Claim> angaben = [new(ART, Art.ToString()), new(KENNUNG, Kennung)];
        if (ZugangId is { } id) angaben.Add(new(ZUGANG, id.ToString(CultureInfo.InvariantCulture)));
        return new ClaimsPrincipal(new ClaimsIdentity(angaben, nameof(Anmeldung)));
    }

    /// <returns><c>null</c>, wenn niemand angemeldet ist.</returns>
    public static Anmeldedaten? Aus(ClaimsPrincipal? benutzer) =>
        benutzer?.Identity?.IsAuthenticated == true
        && Enum.TryParse<BenutzerArt>(benutzer.FindFirstValue(ART), out var art)
        && benutzer.FindFirstValue(KENNUNG) is { } kennung
            ? new(art, kennung, int.TryParse(benutzer.FindFirstValue(ZUGANG), CultureInfo.InvariantCulture, out int id) ? id : null)
            : null;
}
