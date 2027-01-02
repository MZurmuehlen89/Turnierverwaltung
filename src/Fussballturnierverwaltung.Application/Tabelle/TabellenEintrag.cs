using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;

namespace Fussballturnierverwaltung.Application.Tabelle;

public sealed class TabellenEintrag
{
    public required Mannschaft Mannschaft { get; init; }
    public required int Spiele { get; init; }
    public required int Siege { get; init; }
    public required int Unentschieden { get; init; }
    public required int Niederlagen { get; init; }
    public required int Tore { get; init; }
    public required int Gegentore { get; init; }
    public required int Punkte { get; init; }
    public int Tordifferenz => Tore - Gegentore;
    public int Rang { get; set; }

    /// <summary>Platznummer, bei offenem Platz mit Fragezeichen (#484).</summary>
    public string RangAnzeige => PlatzOffen ? $"{Rang}?" : $"{Rang}";

    /// <summary>Wie <see cref="RangAnzeige"/>, zum Vorlesen.</summary>
    public string RangBeschreibung => PlatzOffen ? $"{Rang}, Platz offen" : $"{Rang}";

    /// <summary>Der übernommene Startwert aus der Quellrunde (#355); <c>null</c> ohne Punkteübernahme oder solange das Team noch
    /// nicht feststeht. Die Punkte stecken schon in <see cref="Punkte"/>.</summary>
    public Vortragswert? Vortrag { get; init; }

    /// <summary>Text der Spalte „Vortrag“: die Punkte (↓/↑ bei gerundetem Wert), „–“ solange das Team nicht feststeht.</summary>
    public string VortragAnzeige => Vortrag?.Anzeige ?? "–";

    /// <summary>Herleitung für den Tooltip der Spalte „Vortrag“; <c>null</c> ohne Vortrag.</summary>
    public string? VortragBeschreibung => Vortrag?.Beschreibung;

    /// <summary>Buchholz-Zahl (Schweizer System): Summe der aktuellen Punkte aller bisherigen Gegner —
    /// Standard-Tiebreaker bei Punktgleichheit, höherer Wert deutet auf eine stärkere Gegnerschaft hin.</summary>
    public int Buchholz { get; set; }

    /// <summary>Der Rang kann sich durch kein Ergebnis der verbleibenden offenen Spiele mehr ändern
    /// (Issue #202). Ob nur die Zone feststeht, zeigt <see cref="PunktFarbe"/>.</summary>
    public bool SicherPositioniert { get; set; }

    /// <summary>Teams mit derselben Zahl sind nach allen Kriterien vor dem Entscheidungsspiel gleich (#484);
    /// <c>null</c> ohne dieses Kriterium.</summary>
    public int? Gleichstandsstufe { get; set; }

    /// <summary>Alle regulären Spiele sind gespielt, der Platz hängt noch an einem Entscheidungsspiel (#484).</summary>
    public bool PlatzOffen { get; set; }

    /// <summary>Bester und schlechtester Rang, der mit den verbleibenden offenen Spielen noch möglich ist
    /// (Issue #358) — <c>null</c>, solange das nicht bestimmbar ist (offene Platzhalter, historischer
    /// Tabellenstand, Teilansichten).</summary>
    public int? BesterRang { get; set; }
    public int? SchlechtesterRang { get; set; }

    /// <summary>Farbe der Tabellenzone des aktuellen Rangs (Issue #358), <c>null</c> = keine Zone.</summary>
    public ZonenFarbe? ZonenFarbe { get; set; }

    /// <summary>Farbe des Sicher-Punkts (Issue #358): gesetzt, sobald feststeht, in welche Zielrunde das Team
    /// kommt (deren Zonenfarbe) bzw. dass es ausscheidet (<see cref="Tabelle.ZonenFarbe.Rot"/>).</summary>
    public ZonenFarbe? PunktFarbe { get; set; }
}
