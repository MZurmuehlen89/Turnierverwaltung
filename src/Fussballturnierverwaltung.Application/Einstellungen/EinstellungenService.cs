using System.Text.Json;

namespace Fussballturnierverwaltung.Application.Einstellungen;

public class EinstellungenService
{
    private static readonly JsonSerializerOptions _jsonOptionen = new() { WriteIndented = true };

    private readonly string _pfad;

    public EinstellungenService() : this(Path.Combine(Datenpfade.Basis, "einstellungen.json"))
    {
    }

    /// <summary>Für Tests, die Einstellungen schreiben (#52), ohne die des Nutzers zu berühren.</summary>
    public EinstellungenService(string pfad) => _pfad = pfad;

    public string LogPfad => Datenpfade.Logs;

    public BenutzerEinstellungen Laden()
    {
        if (!File.Exists(_pfad))
            return new BenutzerEinstellungen();

        try
        {
            var json = File.ReadAllText(_pfad);
            return JsonSerializer.Deserialize<BenutzerEinstellungen>(json, _jsonOptionen)
                   ?? new BenutzerEinstellungen();
        }
        catch
        {
            return new BenutzerEinstellungen();
        }
    }

    public void Speichern(BenutzerEinstellungen einstellungen)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_pfad)!);
        File.WriteAllText(_pfad, JsonSerializer.Serialize(einstellungen, _jsonOptionen));
    }
}
