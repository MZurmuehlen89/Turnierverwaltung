using System.Collections;
using System.Text.Json;
using Fussballturnierverwaltung.Domain;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>Textabbild aller nachverfolgten Objekte samt Verweisen und Sammlungen — damit sich der Speicherstand eines
/// Kontexts mit dem frisch gelesenen Datenbankstand vergleichen lässt (#739).</summary>
internal static class Objektnetz
{
    /// <summary>Lädt alle Tabellen nachverfolgt; EF verknüpft dabei die Verweise und Sammlungen.</summary>
    public static async Task LadenAsync(TurnierverwaltungDbContext context)
    {
        foreach (var typ in context.Model.GetEntityTypes().Where(t => !t.IsOwned()).Select(t => t.ClrType))
            await (Task)typeof(Objektnetz).GetMethod(nameof(TabelleLadenAsync))!.MakeGenericMethod(typ).Invoke(null, [context])!;
    }

    public static Task TabelleLadenAsync<T>(TurnierverwaltungDbContext context) where T : class
        => context.Set<T>().LoadAsync();

    public static List<string> Abbild(TurnierverwaltungDbContext context)
        => [.. context.ChangeTracker.Entries()
            .Select(e => $"{Kennung(e.Entity)} {string.Join("; ", Werte(e).Concat(Verweise(e)))}")
            .Order(StringComparer.Ordinal)];

    private static IEnumerable<string> Werte(EntityEntry eintrag)
        => eintrag.Properties.Select(p => $"{p.Metadata.Name}={JsonSerializer.Serialize(p.CurrentValue)}");

    private static IEnumerable<string> Verweise(EntityEntry eintrag)
        => eintrag.Navigations.Select(n => $"{n.Metadata.Name}=[{string.Join(",", Ziele(n.CurrentValue))}]");

    private static IEnumerable<string> Ziele(object? wert) => wert switch
    {
        null => [],
        IEnumerable sammlung => sammlung.Cast<object>().Select(Kennung).Order(StringComparer.Ordinal),
        _ => [Kennung(wert)],
    };

    private static string Kennung(object objekt) => $"{objekt.GetType().Name}#{((BasisEntitaet)objekt).Id}";
}
