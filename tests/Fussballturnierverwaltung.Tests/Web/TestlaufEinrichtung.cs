using Bunit;
using System.Runtime.CompilerServices;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>Stellt die parallel laufenden Web-Tests auf Last ein, einmal für die ganze Testassembly (Empfehlungen von
/// bUnit). Threadpool: Die Tests blockieren mit <c>WaitForAssertion</c> und <c>Click</c> Threads; war der Pool
/// ausgehungert, lief die wartende Prüfung nie („Check count: 0“). Wartezeit: Die voreingestellte Sekunde reicht unter
/// Last nicht (#823); gelingt die Prüfung, wartet niemand länger.</summary>
internal static class TestlaufEinrichtung
{
    [ModuleInitializer]
    internal static void Einrichten()
    {
        ThreadPool.GetMinThreads(out var arbeiter, out var ein);
        ThreadPool.SetMinThreads(Math.Max(arbeiter, Environment.ProcessorCount * 4), ein);
        BunitContext.DefaultWaitTimeout = TimeSpan.FromSeconds(10);
    }
}
