using System.Globalization;
using System.Security.Claims;

namespace Fussballturnierverwaltung.Web.Anmeldung;

/// <summary>Inhalt des Anmelde-Cookies (#658): nur Verweise. Was der Benutzer heißt und ob er noch darf, steht in der
/// Datenbank und wird bei jeder Anfrage gelesen (<see cref="AnmeldePruefung"/>).</summary>
/// <param name="Kennung">Mit Benutzerkonto die Kennung des Geräts, sonst die des Serverlaufs.</param>
/// <param name="KontoId">null = über einen Einmal-Link vom Host angemeldet.</param>
public sealed record Anmeldedaten(string Kennung, int? KontoId = null)
{
    private const string KENNUNG = "kennung";
    // Heißt weiter wie der Zugang aus #658: Damals ausgestellte Cookies gelten so weiter (#847 K4)
    private const string KONTO = "zugang";

    public ClaimsPrincipal AlsPrincipal()
    {
        List<Claim> angaben = [new(KENNUNG, Kennung)];
        if (KontoId is { } id) angaben.Add(new(KONTO, id.ToString(CultureInfo.InvariantCulture)));
        return new ClaimsPrincipal(new ClaimsIdentity(angaben, nameof(Anmeldung)));
    }

    /// <returns><c>null</c>, wenn niemand angemeldet ist.</returns>
    public static Anmeldedaten? Aus(ClaimsPrincipal? benutzer) =>
        benutzer?.Identity?.IsAuthenticated == true
        && benutzer.FindFirstValue(KENNUNG) is { } kennung
            ? new(kennung, int.TryParse(benutzer.FindFirstValue(KONTO), CultureInfo.InvariantCulture, out int id) ? id : null)
            : null;
}
