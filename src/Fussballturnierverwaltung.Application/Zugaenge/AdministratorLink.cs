using System.Globalization;

namespace Fussballturnierverwaltung.Application.Zugaenge;

/// <summary>Der Einmal-Link, mit dem sich der Administrator im Browser des Hosts anmeldet (#658 K3). Ausstellen kann ihn,
/// wer den Schlüsselring im Datenordner lesen darf: die App oder der Startbefehl des Web-Servers. Einlösen tut ihn der
/// laufende Server, einmal und nur kurz nach dem Ausstellen. Einmal je Programm.</summary>
public sealed class AdministratorLink
{
    /// <summary>Pfad der Seite, die den Code aus dem Teil hinter <c>#</c> liest; der gelangt nie in ein Log.</summary>
    public const string PFAD = "administrator";
    public static readonly TimeSpan GUELTIG = TimeSpan.FromMinutes(2);

    private const string ZWECK = "AdministratorLink";

    private readonly IGeheimnisSchutz _schutz;
    private readonly TimeProvider _zeit;
    private readonly DateTimeOffset _gestartet;
    private readonly Dictionary<string, DateTimeOffset> _benutzt = [];
    private readonly Lock _sperre = new();

    public AdministratorLink(IGeheimnisSchutz schutz, TimeProvider zeit)
    {
        _schutz = schutz;
        _zeit = zeit;
        // Benutzte Codes merkt sich nur dieser Lauf: Was davor ausgestellt wurde, könnte schon benutzt sein.
        _gestartet = zeit.GetUtcNow();
    }

    /// <param name="server">Adresse des Web-Servers, z. B. <c>http://localhost:5080</c>.</param>
    public Uri Ausstellen(Uri server) => new(server, $"/{PFAD}#{NeuerCode()}");

    public bool Einloesen(string code)
    {
        if (_schutz.Oeffnen(ZWECK, code)?.Split('|') is not [var kennung, var ticks]) return false;
        var ausgestellt = new DateTimeOffset(long.Parse(ticks, CultureInfo.InvariantCulture), TimeSpan.Zero);
        var jetzt = _zeit.GetUtcNow();
        if (ausgestellt < _gestartet || ausgestellt > jetzt || jetzt - ausgestellt >= GUELTIG) return false;

        lock (_sperre)
        {
            foreach (var alt in _benutzt.Where(b => jetzt - b.Value >= GUELTIG).Select(b => b.Key).ToList())
                _benutzt.Remove(alt);
            return _benutzt.TryAdd(kennung, ausgestellt);
        }
    }

    private string NeuerCode() =>
        _schutz.Schuetzen(ZWECK, string.Create(CultureInfo.InvariantCulture,
            $"{ZugangsGeheimnisse.NeuerZufallstext()}|{_zeit.GetUtcNow().Ticks}"));
}
