using System.Security.Claims;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Web.Sitzung;

namespace Fussballturnierverwaltung.Web.Anmeldung;

/// <summary>Entweder der Benutzer oder der Grund, warum die Anmeldung nicht mehr gilt.</summary>
public sealed record Pruefergebnis(Benutzer? Benutzer, ZugangsFehler? Fehler = null);

/// <summary>Prüft, ob eine Anmeldung noch gilt (#658): bei jeder HTTP-Anfrage und laufend für offene Seiten. Einmal je
/// Server: Die Anmeldung des Administrators endet mit ihm, spätestens wenn er sich abmeldet.</summary>
public sealed class AnmeldePruefung(IServiceProvider dienste)
{
    private volatile string _adminKennung = ZugangsGeheimnisse.NeuerZufallstext();

    public Anmeldedaten Administrator() => new(BenutzerArt.Administrator, _adminKennung);

    /// <summary>Beendet alle Anmeldungen des Administrators: Sonst blieben weitere Tabs offen bedienbar, auch die aus
    /// einem früheren Einmal-Link.</summary>
    public void AdministratorAbmelden() => _adminKennung = ZugangsGeheimnisse.NeuerZufallstext();

    public async Task<Pruefergebnis> PruefenAsync(ClaimsPrincipal? angemeldet, CancellationToken ct = default) =>
        Anmeldedaten.Aus(angemeldet) switch
        {
            { Art: BenutzerArt.Administrator } daten when daten.Kennung == _adminKennung => new(Benutzer.Administrator),
            { Art: BenutzerArt.Helfer, ZugangId: { } id } daten => await HelferPruefenAsync(id, daten.Kennung, ct),
            _ => new(null)
        };

    private async Task<Pruefergebnis> HelferPruefenAsync(int zugangId, string geraet, CancellationToken ct)
    {
        await using var scope = dienste.ServerScopeAnlegen();
        var ergebnis = await scope.ServiceProvider.GetRequiredService<ZugangsAnmeldung>().PruefenAsync(zugangId, geraet, ct);
        return new(ergebnis.Geraet?.Benutzer, ergebnis.Fehler);
    }
}
