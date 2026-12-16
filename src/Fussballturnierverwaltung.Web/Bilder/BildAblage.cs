using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;

namespace Fussballturnierverwaltung.Web.Bilder;

/// <summary>Bilder der Stammdaten (Wappen, Flaggen, Logos) unter ihrem Inhalts-Hash (#797, K4): Die Praesentation liefert
/// <c>byte[]</c>, das Markup bekommt <c>/bild/{schlüssel}</c> statt einer data-URI, die ganze Liste über den Circuit
/// schickte sonst Megabyte an Base64. Gleicher Inhalt gibt gleichen Schlüssel, deshalb darf der Browser ihn unbegrenzt
/// cachen. <b>Keine Verdrängung:</b> Die Ablage wächst höchstens auf die Bildmenge der Stammdaten plus geänderte Bilder
/// (heute rund 5 MB); eine Verdrängung bräuchte eine Sitzungszuordnung, die hier nichts bringt. Singleton für den ganzen
/// Server, weil <c>/bild/…</c> außerhalb der Circuits abgerufen wird.</summary>
public sealed class BildAblage
{
    private readonly ConcurrentDictionary<string, byte[]> _bilder = new();
    // Je Array-Instanz einmal hashen: Ein Neuzeichnen der Liste liefert dieselben Instanzen, 5 MB je Zeichnen wären zu viel.
    private readonly ConditionalWeakTable<byte[], string> _schluessel = new();

    public string Schluessel(byte[] inhalt)
    {
        if (_schluessel.TryGetValue(inhalt, out var bekannt)) return bekannt;
        var schluessel = Convert.ToBase64String(SHA256.HashData(inhalt)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        _bilder.TryAdd(schluessel, inhalt);
        _schluessel.TryAdd(inhalt, schluessel);
        return schluessel;
    }

    public bool Holen(string schluessel, out byte[] inhalt) => _bilder.TryGetValue(schluessel, out inhalt!);

    /// <summary>Der Typ aus der Dateisignatur, nie aus einer Angabe des Absenders.</summary>
    public static string ContentType(byte[] inhalt) => inhalt switch
    {
        [0x89, 0x50, 0x4E, 0x47, ..] => "image/png",
        [0xFF, 0xD8, 0xFF, ..] => "image/jpeg",
        _ => "application/octet-stream"
    };
}
