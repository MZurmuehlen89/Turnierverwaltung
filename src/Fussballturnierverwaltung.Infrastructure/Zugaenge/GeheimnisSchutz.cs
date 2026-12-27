using System.Security.Cryptography;
using Fussballturnierverwaltung.Application.Zugaenge;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Infrastructure.Zugaenge;

/// <summary>Schutz über ASP.NET Data Protection (#658). Derselbe Schlüsselring trägt auch die Anmelde-Cookies des
/// Web-Servers, die so einen Neustart überstehen.</summary>
public sealed class GeheimnisSchutz(IDataProtectionProvider anbieter) : IGeheimnisSchutz
{
    public string Schuetzen(string zweck, string klartext) => anbieter.CreateProtector(zweck).Protect(klartext);

    public string? Oeffnen(string zweck, string geschuetzt)
    {
        try
        {
            return anbieter.CreateProtector(zweck).Unprotect(geschuetzt);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    /// <summary>Gemeinsamer Schlüsselring von App und Web-Server unter <paramref name="ordner"/>. Der feste Name ist nötig:
    /// Ohne ihn trennt Data Protection nach Programmordner. Unter Windows sind die Schlüssel an das Benutzerkonto
    /// gebunden (DPAPI), unter Linux schützen sie nur die Rechte des Datenordners.</summary>
    public static IServiceCollection Registrieren(IServiceCollection services, string ordner)
    {
        var schutz = services.AddDataProtection()
            .SetApplicationName("Turnierverwaltung")
            .PersistKeysToFileSystem(new DirectoryInfo(ordner));
        if (OperatingSystem.IsWindows()) schutz.ProtectKeysWithDpapi();
        return services.AddSingleton<IGeheimnisSchutz, GeheimnisSchutz>();
    }
}
