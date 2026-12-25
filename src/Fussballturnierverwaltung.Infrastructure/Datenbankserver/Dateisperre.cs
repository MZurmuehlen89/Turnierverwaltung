namespace Fussballturnierverwaltung.Infrastructure.Datenbankserver;

/// <summary>Sperren zwischen Instanzen der App über geöffnete Dateien (#52). Endet ein Programm, auch hart, gibt
/// Windows sie frei.</summary>
internal static class Dateisperre
{
    private static readonly TimeSpan _pruefabstand = TimeSpan.FromMilliseconds(100);

    /// <param name="freigabe"><see cref="FileShare.Read"/>: gemeinsam mit anderen; <see cref="FileShare.None"/>:
    /// exklusiv.</param>
    /// <returns>Die gehaltene Sperre, oder <c>null</c>, wenn eine andere sie verhindert.</returns>
    public static FileStream? Versuchen(string pfad, FileShare freigabe)
    {
        try
        {
            return new FileStream(pfad, FileMode.OpenOrCreate, FileAccess.Read, freigabe);
        }
        catch (IOException ex) when (ex is not DirectoryNotFoundException)
        {
            return null;
        }
    }

    public static async Task<FileStream> HaltenAsync(string pfad, FileShare freigabe, CancellationToken ct)
    {
        while (true)
        {
            if (Versuchen(pfad, freigabe) is { } sperre)
                return sperre;
            await Task.Delay(_pruefabstand, ct);
        }
    }
}
