using Fussballturnierverwaltung.Application.Einstellungen;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace Fussballturnierverwaltung.Praesentation.Helpers;

/// <summary>Serilog für beide Oberflächen an einer Stelle (#795): Tagesdatei unter <see cref="Datenpfade.Logs"/>, sieben
/// Dateien Aufbewahrung, Schwelle der eigenen Namensräume aus dem <see cref="Ablaufprotokoll"/>.</summary>
public static class ProtokollEinrichtung
{
    /// <param name="dateiPraefix">Beginn des Dateinamens (<c>turnierverwaltung</c>, <c>turnierverwaltung-web</c>): App und
    /// Web-Server laufen nebeneinander und dürfen nicht in dieselbe Datei schreiben.</param>
    public static void Einrichten(
        IServiceCollection services, IConfiguration konfiguration, Ablaufprotokoll ablaufprotokoll, string dateiPraefix)
    {
        var logPfad = Path.Combine(Datenpfade.Logs, $"{dateiPraefix}-.log");
        services.AddSerilog((_, lc) => lc
            .ReadFrom.Configuration(konfiguration)
            .MinimumLevel.Override(Ablaufprotokoll.KATEGORIE, ablaufprotokoll.Schwelle)
            .WriteTo.File(
                path: logPfad,
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 7,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {Message:lj}{NewLine}{Exception}"));
    }
}
