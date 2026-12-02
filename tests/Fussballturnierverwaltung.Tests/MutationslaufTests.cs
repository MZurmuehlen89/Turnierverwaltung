using System.Reflection;
using FluentAssertions;

namespace Fussballturnierverwaltung.Tests;

/// <summary>
/// #753 K7: Stryker führt bei der Abdeckungsmessung auch <c>Explicit</c>-Tests aus. Messwerkzeuge überschreiten dort den
/// Timeout, werden <c>Dubious</c> und hängen an jedem Mutanten, sodass überlebende Mutanten als Timeout enden; schnelle
/// Messwerkzeuge töten Mutanten, obwohl sie im normalen Lauf nie laufen. Deshalb muss jeder <c>Explicit</c>-Test im
/// Mutationslauf aussetzen.
/// </summary>
public class MutationslaufTests
{
    [Fact]
    public void ExplicitTests_SetzenImMutationslaufAus()
    {
        var explicitTests = typeof(MutationslaufTests).Assembly.GetTypes()
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static |
                                          BindingFlags.DeclaredOnly))
            .Select(m => (Methode: m, Fact: m.GetCustomAttribute<FactAttribute>()))
            .Where(x => x.Fact is { Explicit: true })
            .ToList();

        explicitTests.Should().NotBeEmpty("sonst prüft die Regel nichts mehr (umbenanntes Attribut, verschobene Tests)");
        explicitTests
            .Where(x => x.Fact!.SkipWhen != nameof(Mutationslauf.Aktiv) || x.Fact.SkipType != typeof(Mutationslauf))
            .Select(x => $"{x.Methode.DeclaringType!.Name}.{x.Methode.Name}")
            .Should().BeEmpty($"Explicit-Tests brauchen Skip = {nameof(Mutationslauf)}.{nameof(Mutationslauf.MESSWERKZEUG)}, " +
                              $"SkipWhen = nameof({nameof(Mutationslauf)}.{nameof(Mutationslauf.Aktiv)}), " +
                              $"SkipType = typeof({nameof(Mutationslauf)})");
    }
}
