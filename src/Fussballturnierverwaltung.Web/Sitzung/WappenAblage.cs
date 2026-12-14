using System.Runtime.CompilerServices;
using System.Security.Cryptography;

namespace Fussballturnierverwaltung.Web.Sitzung;

/// <summary>Spike #789, Frage c): Wappen kommen als <c>byte[]</c> aus den ViewModels. Als data-URI ginge jedes Bild
/// bei jedem Neuzeichnen als Base64 über die SignalR-Verbindung; stattdessen bekommt jedes Bild einen Inhalts-Schlüssel
/// und eine eigene Adresse, die der Browser zwischenspeichert. Schlüssel je Array-Referenz einmal berechnet.</summary>
public sealed class WappenAblage
{
    private readonly ConditionalWeakTable<byte[], string> _schluesselJeArray = [];
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte[]> _bilder = new();

    public bool AlsDataUri { get; init; }

    public string? Adresse(byte[]? daten)
    {
        if (daten is null || daten.Length == 0) return null;
        if (AlsDataUri) return $"data:{Typ(daten)};base64,{Convert.ToBase64String(daten)}";
        var schluessel = _schluesselJeArray.GetValue(daten, d =>
        {
            var s = Convert.ToHexString(SHA256.HashData(d), 0, 12);
            _bilder.TryAdd(s, d);
            return s;
        });
        return "/wappen/" + schluessel;
    }

    public IResult Ausliefern(string schluessel, HttpContext http)
    {
        if (!_bilder.TryGetValue(schluessel, out var daten)) return Results.NotFound();
        http.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        return Results.Bytes(daten, Typ(daten));
    }

    private static string Typ(byte[] d) =>
        d.Length > 4 && d[0] == 0x89 && d[1] == 0x50 ? "image/png"
        : d.Length > 3 && d[0] == 0xFF && d[1] == 0xD8 ? "image/jpeg"
        : d.Length > 0 && (d[0] == (byte)'<' || d[0] == 0xEF) ? "image/svg+xml"
        : "application/octet-stream";
}
