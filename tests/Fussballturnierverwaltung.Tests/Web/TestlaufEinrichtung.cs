using Bunit;
using System.Runtime.CompilerServices;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>Stellt die parallel laufenden Web-Tests auf Last ein, einmal für die ganze Testassembly (Empfehlungen von
/// bUnit). Threadpool (#817): Rechnende Tests belegen alle Threads der Vorgabe (einer je Kern), und bei ausgelasteter CPU
/// legt .NET nur langsam neue an – nachgestellt stand der Pool 12 s still. Dann läuft weder die wartende Prüfung noch
/// der Ablauf der Wartezeit; welcher zuerst einen Thread bekommt, ist Zufall („The wait condition was never checked“).
/// Eine längere Wartezeit allein hilft dagegen nicht. Wartezeit: Die voreingestellte Sekunde reicht unter Last nicht
/// (#823); gelingt die Prüfung, wartet niemand länger.</summary>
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
