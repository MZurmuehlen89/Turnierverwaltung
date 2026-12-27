namespace Fussballturnierverwaltung.Infrastructure.Webzugang;

/// <summary>Die Web-exe im Quellbaum für den Start aus der Entwicklungsumgebung (#845). Je nach Solution-Plattform baut
/// Visual Studio nach <c>bin\Debug</c> oder <c>bin\x64\Debug</c>: Es gilt der zuletzt gebaute Stand.</summary>
public static class EntwicklungsWebProgramm
{
    public static string? Neuestes(string binOrdner) =>
        !Directory.Exists(binOrdner)
            ? null
            : Directory.EnumerateFiles(binOrdner, WebServerProzess.PROGRAMMNAME, SearchOption.AllDirectories)
                .Where(IstDebugAusgabe)
                .OrderByDescending(Baustand)
                .FirstOrDefault();

    // Alle eigenen Bibliotheken: Ändert sich nur Infrastructure oder Praesentation, bleibt Web.dll unverändert liegen
    private static DateTime Baustand(string programm) =>
        Directory.EnumerateFiles(Path.GetDirectoryName(programm)!, "Fussballturnierverwaltung.*.dll")
            .Select(File.GetLastWriteTimeUtc)
            .DefaultIfEmpty()
            .Max();

    // …\Debug\net10.0\<exe>; ein publish-Unterordner zählt nicht
    private static bool IstDebugAusgabe(string programm) =>
        new FileInfo(programm).Directory?.Parent?.Name == "Debug";
}
