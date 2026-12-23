using System.IO;

namespace Fussballturnierverwaltung.Praesentation.Dialoge;

/// <summary>Eine vom Nutzer gewählte Datei zum Lesen (#807): in WinUI ein Pfad, im Web die hochgeladenen Bytes.</summary>
/// <param name="Oeffnen">Liefert einen neuen Lesestrom; der Aufrufer schließt ihn. Wirft, wenn die Datei fehlt oder
/// gesperrt ist – deshalb erst innerhalb der Fehlerbehandlung aufrufen.</param>
public sealed record DateiQuelle(Func<Stream> Oeffnen)
{
    public static DateiQuelle AusPfad(string pfad) => new(() => File.Exists(pfad)
        ? File.OpenRead(pfad)
        : throw new FileNotFoundException($"Datei nicht gefunden: {pfad}"));
}

/// <summary>Ein vom Nutzer gewähltes Ziel zum Schreiben (#807): in WinUI ein Pfad, im Web ein Download.</summary>
/// <param name="Bezeichnung">Was die Statusmeldung nennt: der volle Pfad bzw. der Dateiname.</param>
/// <param name="SchreibenAsync">Übernimmt den fertig erzeugten Inhalt ab der aktuellen Position.</param>
public sealed record DateiZiel(string Bezeichnung, Func<Stream, Task> SchreibenAsync)
{
    /// <summary>Legt ein fehlendes Verzeichnis an.</summary>
    public static DateiZiel AusPfad(string pfad) => new(pfad, async inhalt =>
    {
        var verzeichnis = Path.GetDirectoryName(pfad);
        if (!string.IsNullOrWhiteSpace(verzeichnis))
            Directory.CreateDirectory(verzeichnis);

        await using var datei = File.Create(pfad);
        await inhalt.CopyToAsync(datei);
    });
}
