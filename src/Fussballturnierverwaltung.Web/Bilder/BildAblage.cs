using System.Runtime.CompilerServices;
using System.Security.Cryptography;

namespace Fussballturnierverwaltung.Web.Bilder;

/// <summary>Bilder der Stammdaten (Wappen, Flaggen, Logos) unter ihrem Inhalts-Hash (#797, K4): Die Praesentation liefert
/// <c>byte[]</c>, das Markup bekommt <c>/bild/{schlüssel}</c> statt einer data-URI, die ganze Liste über den Circuit
/// schickte sonst Megabyte an Base64. Gleicher Inhalt gibt gleichen Schlüssel, deshalb darf der Browser ihn unbegrenzt
/// cachen. <b>Anmelde-Zählung (#814):</b> Ein Bild liegt nur so lange hier, wie eine <c>Bild</c>-Komponente es anzeigt,
/// sonst blieben auch verworfene Vorschauen bis zum Serverende liegen. Keine Obergrenze nach Bytes: Sie verdrängte
/// angezeigte Bilder, und aus der Datenbank wäre ein Hash nicht nachzuladen. Singleton für den ganzen Server, weil
/// <c>/bild/…</c> außerhalb der Circuits abgerufen wird.</summary>
public sealed class BildAblage
{
    private readonly Dictionary<string, (byte[] Inhalt, int Anzahl)> _bilder = [];
    private readonly Lock _sperre = new();
    // Je Array-Instanz einmal hashen: Ein Neuaufbau der Liste liefert dieselben Instanzen, 5 MB je Zeichnen wären zu viel.
    private readonly ConditionalWeakTable<byte[], string> _schluessel = new();

    /// <summary>Legt das Bild ab und zählt den Anzeigenden; jedem Aufruf gehört ein <see cref="Abmelden"/>.</summary>
    public string Anmelden(byte[] inhalt)
    {
        var schluessel = _schluessel.GetValue(inhalt, Hashen);
        lock (_sperre)
        {
            _bilder[schluessel] = _bilder.TryGetValue(schluessel, out var bild) ? (bild.Inhalt, bild.Anzahl + 1) : (inhalt, 1);
        }
        return schluessel;
    }

    public void Abmelden(string schluessel)
    {
        lock (_sperre)
        {
            if (!_bilder.TryGetValue(schluessel, out var bild)) return;
            if (bild.Anzahl > 1) _bilder[schluessel] = (bild.Inhalt, bild.Anzahl - 1);
            else _bilder.Remove(schluessel);
        }
    }

    public bool Holen(string schluessel, out byte[] inhalt)
    {
        lock (_sperre)
        {
            var bekannt = _bilder.TryGetValue(schluessel, out var bild);
            inhalt = bild.Inhalt;
            return bekannt;
        }
    }

    private static string Hashen(byte[] inhalt) =>
        Convert.ToBase64String(SHA256.HashData(inhalt)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    /// <summary>Der Typ aus der Dateisignatur, nie aus einer Angabe des Absenders.</summary>
    public static string ContentType(byte[] inhalt) => inhalt switch
    {
        [0x89, 0x50, 0x4E, 0x47, ..] => "image/png",
        [0xFF, 0xD8, 0xFF, ..] => "image/jpeg",
        _ => "application/octet-stream"
    };
}
