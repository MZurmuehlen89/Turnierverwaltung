using System.Runtime.CompilerServices;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>Hebt das Mindestmaß des Threadpools für die ganze Testassembly an (Empfehlung von bUnit): Die parallelen
/// Web-Tests blockieren mit <c>WaitForAssertion</c> und <c>Click</c> Threads; war der Pool ausgehungert, lief die
/// wartende Prüfung nie („Check count: 0“) und ein beliebiger Test des Gesamtlaufs wurde rot.</summary>
internal static class ThreadPoolEinrichtung
{
    [ModuleInitializer]
    internal static void MindestzahlAnheben()
    {
        ThreadPool.GetMinThreads(out var arbeiter, out var ein);
        ThreadPool.SetMinThreads(Math.Max(arbeiter, Environment.ProcessorCount * 4), ein);
    }
}
