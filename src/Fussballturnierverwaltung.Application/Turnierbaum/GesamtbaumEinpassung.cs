namespace Fussballturnierverwaltung.Application.Turnierbaum;

/// <summary>Streckung der Kartenabstände und Zoom, mit denen die Gesamtübersicht in ein Fenster passt (#804: aus dem
/// Code-Behind der WinUI-Ansicht herausgelöst, die Web-Oberfläche rechnet damit ebenso). Der Zoom richtet sich nach der
/// Breite; die bei diesem Zoom sichtbare Höhe füllen die gestreckten Abstände. Alle Maße in Pixeln.</summary>
public readonly record struct GesamtbaumEinpassung(double Streckung, double Zoom)
{
    /// <summary>Grenzen des Zooms. Eingepasst wird höchstens in Originalgröße, von Hand auch darüber.</summary>
    public const double MIN_ZOOM = 0.2;
    public const double MAX_ZOOM = 2.0;
    public const double MAX_STRECKUNG = 3.0;

    /// <param name="baum">Größe des ungestreckten Baums samt Spaltenkopf und unterem Rand.</param>
    public static GesamtbaumEinpassung Berechnen(
        (double Breite, double Hoehe) fenster, (double Breite, double Hoehe) baum, double kopf, double rand)
    {
        double breitenFaktor = Math.Clamp(fenster.Breite / baum.Breite, MIN_ZOOM, 1.0);
        double streckung = GesamtbaumStreckung.FaktorZumEinpassen(
            fenster.Hoehe / breitenFaktor, baum.Hoehe, kopf, rand, MAX_STRECKUNG);

        double flaechenHoehe = new GesamtbaumStreckung(kopf, streckung).FlaechenHoehe(baum.Hoehe, rand);
        double zoom = Math.Min(fenster.Breite / baum.Breite, fenster.Hoehe / flaechenHoehe);
        return new(streckung, Math.Clamp(zoom, MIN_ZOOM, 1.0));
    }
}
