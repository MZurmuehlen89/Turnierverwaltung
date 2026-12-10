using Fussballturnierverwaltung.Application.Einstellungen;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Praesentation.Helpers;

/// <summary>Lädt, wechselt und speichert den Hell-/Dunkel-Modus (#610: ohne UI-Typen). Den Wechsel setzt die
/// Oberfläche selbst um: <c>MainWindow</c> übernimmt den Startwert und hört auf <see cref="ModusGeaendert"/>.</summary>
public class ThemeService
{
    private readonly EinstellungenService _einstellungenService;

    // Sofort im Konstruktor geladen, nicht erst beim Anwenden im MainWindow: MainViewModel liest
    // AktuellerModus bereits in seinem eigenen Konstruktor, der per DI VOR MainWindow aufgelöst wird — sonst
    // bliebe IstDunkelModus im ViewModel auf dem Default "Hell" hängen, bis der Nutzer den Toggle einmal betätigt.
    public ThemeModus AktuellerModus { get; private set; }

    public ThemeService(EinstellungenService einstellungenService)
    {
        _einstellungenService = einstellungenService;
        AktuellerModus = _einstellungenService.Laden().ThemeModus;
    }

    /// <summary>Der Modus hat gewechselt; die Oberfläche setzt ihn um. Kommt vor dem Speichern.</summary>
    public event Action<ThemeModus>? ModusGeaendert;

    public void Umschalten()
    {
        var neuerModus = AktuellerModus == ThemeModus.Hell ? ThemeModus.Dunkel : ThemeModus.Hell;
        AktuellerModus = neuerModus;
        ModusGeaendert?.Invoke(neuerModus);

        var einstellungen = _einstellungenService.Laden();
        einstellungen.ThemeModus = neuerModus;
        _einstellungenService.Speichern(einstellungen);
    }
}
