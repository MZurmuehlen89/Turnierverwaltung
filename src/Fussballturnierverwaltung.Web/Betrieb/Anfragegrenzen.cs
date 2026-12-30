using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.SignalR;

namespace Fussballturnierverwaltung.Web.Betrieb;

/// <summary>Obergrenzen je Gerät (Netzwerkadresse) und insgesamt (#843 K6), damit ein einzelnes Gerät den Server nicht
/// lahmlegt. „Spitze“ darf auf einmal kommen, „je Sekunde“ füllt wieder auf. Gemessen (Chromium, Seed): Start 11 Anfragen,
/// die schwerste Seite „Mannschaften“ 39 beim Öffnen und rund 640, wenn man sie ganz durchrollt (je Wappen eine).</summary>
public sealed record Anfragegrenzen
{
    public int AnfragenJeGeraetSpitze { get; init; } = 1200;
    public int AnfragenJeGeraetJeSekunde { get; init; } = 100;
    public int AnfragenGesamtSpitze { get; init; } = 6000;
    public int AnfragenGesamtJeSekunde { get; init; } = 1000;

    /// <summary>Gleichzeitig offene Sitzungen (Tabs); je Gerät reichlich für mehrere Fenster am Host.</summary>
    public int SitzungenJeGeraet { get; init; } = 12;
    public int SitzungenGesamt { get; init; } = 150;

    public static string Geraet(HttpContext? http) => http?.Connection.RemoteIpAddress?.ToString() ?? "";
}

public static class AnfrageBegrenzung
{
    /// <summary>Begrenzt jede HTTP-Anfrage je Gerät und insgesamt (429). Die Zahl der Sitzungen begrenzt
    /// <see cref="SitzungsGrenze"/>.</summary>
    public static IServiceCollection AddAnfrageBegrenzung(this IServiceCollection services)
    {
        services.AddSingleton(new Anfragegrenzen());
        services.AddSingleton<SitzungsGrenze>();
        services.AddSignalR(optionen => optionen.AddFilter<SitzungsGrenze>());
        services.AddRateLimiter(_ => { });
        services.AddOptions<RateLimiterOptions>().Configure<Anfragegrenzen>(Einrichten);
        return services;
    }

    private static void Einrichten(RateLimiterOptions optionen, Anfragegrenzen grenzen)
    {
        optionen.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        // Erst je Gerät: Eines, das seine Grenze erreicht, verbraucht vom Gesamten nichts mehr
        optionen.GlobalLimiter = PartitionedRateLimiter.CreateChained(
            PartitionedRateLimiter.Create<HttpContext, string>(http => Eimer(Anfragegrenzen.Geraet(http),
                grenzen.AnfragenJeGeraetSpitze, grenzen.AnfragenJeGeraetJeSekunde)),
            PartitionedRateLimiter.Create<HttpContext, string>(_ => Eimer("",
                grenzen.AnfragenGesamtSpitze, grenzen.AnfragenGesamtJeSekunde)));
    }

    private static RateLimitPartition<string> Eimer(string schluessel, int spitze, int jeSekunde) =>
        RateLimitPartition.GetTokenBucketLimiter(schluessel, _ => new TokenBucketRateLimiterOptions
        {
            TokenLimit = spitze,
            TokensPerPeriod = jeSekunde,
            ReplenishmentPeriod = TimeSpan.FromSeconds(1),
            QueueLimit = 0,
        });
}
