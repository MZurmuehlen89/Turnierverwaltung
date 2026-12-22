using Fussballturnierverwaltung.Application.Turnierbaum;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Karte der Gesamtübersicht mit ihrer linken oberen Ecke.</summary>
public record GesamtbaumKarte(BracketKnotenAnzeige Knoten, double X, double Oben);

/// <summary>Siegerfeld der Gesamtübersicht mit seiner linken oberen Ecke.</summary>
public record GesamtbaumSiegerfeld(SiegerfeldAnzeige Anzeige, double X, double Oben);

/// <summary>Die Gesamtübersicht des Turnierbaums bei einer Streckung, fertig zum Zeichnen: Fläche, Karten,
/// Linienzüge, Beschriftungen und Siegerfeld (#804: aus dem Code-Behind der WinUI-Ansicht herausgelöst). Kartengröße ist
/// fest (<see cref="TurnierBaumViewModel.KOMPAKT_W"/> × <see cref="TurnierBaumViewModel.KOMPAKT_H"/>), die Linien
/// ergeben sich deshalb aus den Positionen. Alle Maße in Pixeln.</summary>
public record GesamtbaumBild(
    double Breite,
    double Hoehe,
    IReadOnlyList<GesamtbaumKarte> Karten,
    IReadOnlyList<IReadOnlyList<Punkt>> Linien,
    IReadOnlyList<GesamtbaumBeschriftungAnzeige> Beschriftungen,
    GesamtbaumSiegerfeld? Siegerfeld)
{
    public static GesamtbaumBild Aus(TurnierBaumViewModel baum, double streckungsFaktor)
    {
        var streckung = new GesamtbaumStreckung(TurnierBaumViewModel.GESAMT_KOPF_H, streckungsFaktor);
        var knoten = baum.GesamtKnoten;
        return new(
            baum.GesamtBreite,
            streckung.FlaechenHoehe(baum.GesamtHoehe, TurnierBaumViewModel.GESAMT_RAND),
            [.. knoten.Select(k => new GesamtbaumKarte(k, k.GesamtX, KartenOben(streckung, k.GesamtY)))],
            LinienZu(knoten, streckung),
            [.. baum.GesamtBeschriftungen.Select(b => Gestreckt(b, streckung))],
            SiegerfeldZu(baum, streckung));
    }

    private static double KartenOben(GesamtbaumStreckung streckung, double kartenY) =>
        streckung.KartenOben(kartenY, TurnierBaumViewModel.KOMPAKT_H);

    private static List<IReadOnlyList<Punkt>> LinienZu(
        IReadOnlyList<BracketKnotenAnzeige> knoten, GesamtbaumStreckung streckung)
    {
        const double halbeHoehe = TurnierBaumViewModel.KOMPAKT_H / 2;
        var knotenJeId = knoten.ToDictionary(k => k.Id);
        return
        [
            .. from eltern in knoten
               from kindId in new[] { eltern.LinkerKindKnotenId, eltern.RechterKindKnotenId }
               where kindId is int id && knotenJeId.ContainsKey(id)
               let kind = knotenJeId[kindId.Value]
               select Verbindungslinien.ZwischenKarten(kind.GesamtX, streckung.Strecken(kind.GesamtY + halbeHoehe),
                   eltern.GesamtX, streckung.Strecken(eltern.GesamtY + halbeHoehe), TurnierBaumViewModel.KOMPAKT_W)
        ];
    }

    // Spaltenköpfe stehen fest oben; Beschriftungen über einer Karte (Finale, Spiel um Platz 3) wandern mit ihr.
    private static GesamtbaumBeschriftungAnzeige Gestreckt(
        GesamtbaumBeschriftungAnzeige beschriftung, GesamtbaumStreckung streckung)
    {
        const double abstand = TurnierBaumViewModel.GESAMT_BESCHRIFTUNG_ABSTAND;
        return beschriftung.GehoertZuKarte
            ? beschriftung with { Y = KartenOben(streckung, beschriftung.Y + abstand) - abstand }
            : beschriftung;
    }

    // #527: über dem Finale, auf Höhe der gestreckten Finalkarte.
    private static GesamtbaumSiegerfeld? SiegerfeldZu(TurnierBaumViewModel baum, GesamtbaumStreckung streckung) =>
        baum.Siegerfeld is { } anzeige && baum.FinaleKnoten is { IstInGesamtbaum: true } finale
            ? new(anzeige, finale.GesamtX,
                KartenOben(streckung, finale.GesamtY) - TurnierBaumViewModel.SIEGERFELD_UEBER_FINALE)
            : null;
}
