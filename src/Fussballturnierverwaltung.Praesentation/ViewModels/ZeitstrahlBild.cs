using Fussballturnierverwaltung.Application.Simulation;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Ein Ereignis auf dem Zeitstrahl; die Beschreibung steht als Hinweistext am Marker.</summary>
public sealed record ZeitstrahlEintrag(EinzelspielEreignisZeile Zeile, string Beschreibung);

/// <summary>Was der kompakte Zeitstrahl (#341) aus den Zeilen der Zeitleiste zeigt, für beide Oberflächen (#805):
/// die Marker und das Elfmeterschießen je Seite (<c>true</c> = verwandelt). Die Geometrie liefert
/// <see cref="ZeitstrahlLayout"/>.</summary>
public sealed record ZeitstrahlBild(
    bool MitVerlaengerung,
    IReadOnlyList<ZeitstrahlEintrag> Marker,
    IReadOnlyList<bool> HeimElfmeter,
    IReadOnlyList<bool> AuswaertsElfmeter)
{
    public bool HatElfmeter => HeimElfmeter.Count > 0 || AuswaertsElfmeter.Count > 0;

    public static ZeitstrahlBild Aus(IEnumerable<EinzelspielEreignisZeile> ereignisse)
    {
        var zeilen = ereignisse.ToList();
        var schuesse = zeilen.Where(z => z.IstElfmeterschuss).OrderBy(z => z.MinuteWert).ToList();
        return new ZeitstrahlBild(
            HatVerlaengerung(zeilen),
            MarkerAus(zeilen),
            schuesse.Where(z => z.IstHeimSeite).Select(z => z.IstTor).ToList(),
            schuesse.Where(z => !z.IstHeimSeite).Select(z => z.IstTor).ToList());
    }

    // Verlängerung fand statt, sobald ein Abschnittstrenner jenseits der 90. Minute existiert
    // (HALBZEIT VERLÄNGERUNG/ENDE VERLÄNGERUNG, siehe Zeitleiste.Aufbau.SchwellenPruefen) —
    // unabhängig davon, ob in der Verlängerung selbst ein Ereignis fiel.
    private static bool HatVerlaengerung(List<EinzelspielEreignisZeile> zeilen) =>
        zeilen.Any(z => z.IstTrenner && z.MinuteWert > 90);

    // #361: Taktikwechsel stehen nur im Spielbericht – auf dem kompakten Zeitstrahl wären sie Marker ohne Symbol.
    private static List<ZeitstrahlEintrag> MarkerAus(List<EinzelspielEreignisZeile> zeilen) => zeilen
        .Where(z => !z.IstTrenner && !z.IstElfmeterschuss && !z.IstTaktikwechsel)
        .Select(z => new ZeitstrahlEintrag(z, Beschreibung(z)))
        .ToList();

    private static string Beschreibung(EinzelspielEreignisZeile zeile)
    {
        string detail = zeile.Detail is null ? "" : $" {zeile.Detail}";
        return $"{zeile.Minute} {zeile.Art}{detail} – {zeile.Seite}";
    }
}
