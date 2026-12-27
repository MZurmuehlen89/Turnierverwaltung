using Fussballturnierverwaltung.Application.Spiele;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Application.Turnierbaum;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Tests.Zugaenge;

internal sealed record Paarung(int? Heim, int? Auswaerts);

/// <summary>Was aus den Ergebnissen eines Turniers aus <see cref="RechteUmgebung"/> geworden ist (#659 K4).</summary>
internal sealed record Turnierverlauf(IReadOnlyList<Paarung> Halbfinale, IReadOnlyList<Paarung> Finale, int Baumknoten)
{
    /// <summary>Das Halbfinale steht wie nach der Auslosung mit Platzhaltern da.</summary>
    public static Task HalbfinaleAnlegenAsync(Func<Type, object> dienste, int turnier) =>
        ((PlatzhalterKaskadeService)dienste(typeof(PlatzhalterKaskadeService))).KaskadeAusloesenAsync(turnier);

    /// <summary>Trägt wie der Spielplan Ergebnis für Ergebnis ein, das Heimteam gewinnt mit einem Tor je Spielnummer.</summary>
    public static async Task<Turnierverlauf> EintragenAsync(Func<Type, object> dienste, int turnier)
    {
        T Dienst<T>() => (T)dienste(typeof(T));

        foreach (int runde in new[] { RechteUmgebung.Gruppenphase(turnier), RechteUmgebung.Halbfinale(turnier) })
        {
            var spiele = await Dienst<SpielErgebnisService>().AlleNachRundeAsync(runde);
            foreach (var spiel in spiele.OrderBy(s => s.Spielnummer).ToList())
            {
                await Dienst<SpielErgebnisService>().ErgebnisErfassenAsync(spiel.Id, new(spiel.Spielnummer, 0, EntscheidungArt.RegulaereSpielzeit));
                await Dienst<FinaleAutomatik>().AbgleichenAsync(turnier);
                await Dienst<TurnierBaumService>().NachSpielplanAenderungAktualisierenAsync(turnier);
            }
        }

        var context = Dienst<TurnierverwaltungDbContext>();
        Task<List<Paarung>> PaarungenAsync(int runde) => context.Spiele.AsNoTracking().Where(s => s.TurnierRundeId == runde)
            .OrderBy(s => s.Spielnummer).Select(s => new Paarung(s.HeimMannschaftId, s.AuswaertsMannschaftId)).ToListAsync();
        return new(await PaarungenAsync(RechteUmgebung.Halbfinale(turnier)), await PaarungenAsync(RechteUmgebung.Finale(turnier)),
            await context.TurnierBaumKnotenMenge.CountAsync(k => k.TurnierBaum.TurnierInstanzId == turnier));
    }
}
