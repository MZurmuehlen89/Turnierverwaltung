using FluentAssertions;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>Ohne die Reserve im Threadpool wird der Gesamtlauf sporadisch rot (#817). Der Wettlauf selbst lässt sich
/// nicht verlässlich als Test nachstellen, darum prüft dieser die Voraussetzung.</summary>
public sealed class TestlaufEinrichtungTests
{
    [Fact]
    public void Threadpool_HatMehrSofortVerfuegbareThreads_AlsTestsParallelLaufen()
    {
        ThreadPool.GetMinThreads(out var arbeiter, out _);

        // xunit führt höchstens einen Test je Kern gleichzeitig aus
        arbeiter.Should().BeGreaterThanOrEqualTo(Environment.ProcessorCount * 2);
    }
}
