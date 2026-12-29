using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Infrastructure.Persistenz;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>Ein Turnier und drei Verbände mit je einem Land (Ids 1–3), für Tests mit Verbands- und Landesquoten.</summary>
internal static class QuotenStammdaten
{
    public static void Anlegen(TurnierverwaltungDbContext context, int turnier)
    {
        context.Add(new TurnierInstanz { Id = turnier, Name = "Turnier", SaisonOderJahr = "2027" });
        foreach (int id in new[] { 1, 2, 3 })
        {
            context.Add(new Verband { Id = id, Name = $"Verband {id}", Kurzname = $"V{id}" });
            context.Add(new Land { Id = id, Name = $"Land {id}", Kurzname = $"L{id}", FifaCode = $"LA{id}", VerbandId = id });
        }
    }
}
