using Fussballturnierverwaltung.Application.Webzugang;

namespace Fussballturnierverwaltung.Praesentation.Dialoge;

/// <summary>Die Rückfrage vor dem Beenden und vor dem Neustart der App (#52, K7): Ein Dialog nennt alles, was dabei
/// verloren geht. Einmal je Programm, weil nur ein Dialog offen sein kann.</summary>
public sealed class BeendenRueckfrage(IDialogService dialog, WebZugang webZugang)
{
    public const string WEB_ZUGANG = "Web-Zugang wird mit beendet. Alle Geräte im Browser verlieren die Verbindung.";
    public const string UNGESPEICHERT = "Ungespeicherte Änderungen und Eingaben gehen verloren.";
    public const string TROTZDEM_BEENDEN = "Trotzdem beenden";

    private bool _offen;

    /// <returns>Den Text der Rückfrage, oder <c>null</c>, wenn nichts verloren geht.</returns>
    public static string? Text(bool webZugang, bool ungespeichert) => (webZugang, ungespeichert) switch
    {
        (true, true) => $"{WEB_ZUGANG}\n\n{UNGESPEICHERT}",
        (true, false) => WEB_ZUGANG,
        (false, true) => UNGESPEICHERT,
        _ => null,
    };

    public bool IstNoetig(bool ungespeichert) => Text(webZugang.IstEingeschaltet, ungespeichert) is not null;

    /// <returns>Ob beendet werden darf. Solange die Rückfrage offen ist, nein.</returns>
    public async Task<bool> ErlaubtAsync(bool ungespeichert)
    {
        if (Text(webZugang.IstEingeschaltet, ungespeichert) is not { } text) return true;
        if (_offen) return false;

        _offen = true;
        try
        {
            return await dialog.BestaetigenAsync("Programm beenden?", text, TROTZDEM_BEENDEN);
        }
        finally
        {
            _offen = false;
        }
    }
}
