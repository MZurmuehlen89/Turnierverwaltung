using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Helpers;
using Microsoft.JSInterop;

namespace Fussballturnierverwaltung.Web.Sitzung;

/// <summary>Der Hell-/Dunkel-Modus je Browser in einem Cookie (#794 K9), nicht in <c>einstellungen.json</c>: Dort teilten
/// ihn alle Sitzungen (Spike #789). Den Startwert liest <c>App</c> beim ersten Abruf aus dem Cookie und reicht ihn über
/// das Wurzel-Bauteil herein (<see cref="StartwertSetzen"/>), bevor jemand den <see cref="ThemeService"/> anlegt.
/// Gespeichert wird per JS, weil im Circuit keine HTTP-Antwort mehr offen ist.</summary>
public sealed class BrowserThemeSpeicher(IJSRuntime js) : IThemeSpeicher
{
    public const string COOKIE = "turnierverwaltung-theme";

    private ThemeModus _startwert = ThemeModus.Hell;

    /// <summary>Standard ist Hell; nur der genaue Wert „Dunkel“ schaltet um.</summary>
    public static ThemeModus AusCookie(string? wert) =>
        string.Equals(wert, nameof(ThemeModus.Dunkel), StringComparison.Ordinal) ? ThemeModus.Dunkel : ThemeModus.Hell;

    public void StartwertSetzen(ThemeModus modus) => _startwert = modus;

    public ThemeModus Laden() => _startwert;

    public void Speichern(ThemeModus modus) => _ = SpeichernAsync(modus);

    private async Task SpeichernAsync(ThemeModus modus)
    {
        try
        {
            await js.InvokeVoidAsync("turnierverwaltung.cookieSetzen", COOKIE, modus.ToString());
        }
        catch (JSDisconnectedException)
        {
            // Der Browser ist weg; der Modus gilt dort ohnehin nicht mehr
        }
    }
}
