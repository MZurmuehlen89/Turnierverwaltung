using Fussballturnierverwaltung.Application.Spiele;
using Fussballturnierverwaltung.Application.Spiele.Eingaben;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Tests.Praesentation;
using Fussballturnierverwaltung.Tests.Zugaenge;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>Zwei Geräte auf einer PostgreSQL-Datenbank (#656), Anna und Ben, jedes mit eigenem, langlebigem Kontext wie eine
/// offene Seite. Das Turnier stammt aus <see cref="RechteUmgebung"/>, Gruppenphase und Halbfinale sind erzeugt.</summary>
internal sealed class Geraete : IDisposable
{
    public const int TURNIER = RechteUmgebung.TURNIER;
    public const int ANNA = 1;
    public const int BEN = 2;

    private Geraete(PostgresDatenbank datenbank)
    {
        Anna = Geraet(datenbank, ANNA, "Anna");
        Ben = Geraet(datenbank, BEN, "Ben");
    }

    public ViewModelUmgebung Anna { get; }
    public ViewModelUmgebung Ben { get; }

    /// <param name="mitHalbfinale">Ohne ist die Auslosung des Halbfinales fertig, seine Spiele fehlen noch.</param>
    public static async Task<Geraete> ErstellenAsync(PostgresDatenbank datenbank, bool mitHalbfinale = true)
    {
        var ct = TestContext.Current.CancellationToken;
        await datenbank.LeerenAsync(ct);
        await using (var context = datenbank.NeuerContext())
        {
            RechteUmgebung.Anlegen(context, TURNIER);
            context.AddRange(
                new Benutzerkonto { Id = ANNA, Name = "Anna", IstAppAdministrator = true },
                new Benutzerkonto { Id = BEN, Name = "Ben", IstAppAdministrator = true });
            await context.SaveChangesAsync(ct);
        }
        await datenbank.SequenzenNachrueckenAsync(ct);

        using var aufbau = new ViewModelUmgebung(postgres: datenbank);
        await RechteUmgebung.SpielplaeneErzeugenAsync(aufbau.Erzeugen<SpielplanService>(), TURNIER);
        if (mitHalbfinale) await Turnierverlauf.HalbfinaleAnlegenAsync(aufbau.Erzeugen, TURNIER);
        return new(datenbank);
    }

    private static ViewModelUmgebung Geraet(PostgresDatenbank datenbank, int konto, string name) => new(
        d => d.AddSingleton<IAktuellerBenutzer>(ZugangsUmgebung.Als(new(BenutzerArt.Administrator, name, konto))), datenbank);

    public void Dispose()
    {
        Anna.Dispose();
        Ben.Dispose();
    }
}

internal static class GeraeteKurzformen
{
    public static async Task<List<Spiel>> SpieleAsync(this ViewModelUmgebung geraet, int runde) =>
        [.. (await geraet.Erzeugen<SpielErgebnisService>().AlleNachRundeAsync(runde)).OrderBy(s => s.Spielnummer)];

    public static Task EintragenAsync(
        this ViewModelUmgebung geraet, int spielId, int heim, int auswaerts, Application.Konflikte.Spielstand? gesehen = null) =>
        geraet.Erzeugen<SpielErgebnisService>().ErgebnisErfassenAsync(spielId, Tore(heim, auswaerts), gesehen: gesehen);

    public static Task LoeschenAsync(this ViewModelUmgebung geraet, int spielId) =>
        geraet.Erzeugen<SpielErgebnisService>().ErgebnisLoeschenAsync(spielId);

    private static ErgebnisErfassenEingabe Tore(int heim, int auswaerts) => new(heim, auswaerts, EntscheidungArt.RegulaereSpielzeit);
}
