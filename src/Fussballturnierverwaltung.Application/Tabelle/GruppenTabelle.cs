using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;

namespace Fussballturnierverwaltung.Application.Tabelle;

public record GruppenTabelle(int GruppenNummer, IReadOnlyList<TabellenEintrag> Tabelle)
{
    /// <summary>Wie die Gruppen der Runde heißen (#710). Der <c>TabellenService</c> kennt nur die eigene Runde und
    /// lässt Buchstaben stehen; die Anzeige setzt die Art über <see cref="FuerAnzeige"/>.</summary>
    public Gruppenbezeichnung Bezeichnungsart { get; init; } = Gruppenbezeichnung.Buchstaben;

    /// <summary>Anzeigename der Gruppe („Gruppe A“ bzw. „Gruppe 3“) – überall derselbe wie in Auslosung und
    /// Platzhaltern (#544, #710).</summary>
    public string Bezeichnung => GruppenKennung.Name(GruppenNummer, Bezeichnungsart);

    /// <summary>Noch nicht aufgelöste Teilnehmerplätze der Gruppe (z.B. „Sieger Quali 6“), in der Reihenfolge
    /// ihres ersten Spiels — für die Anzeige unterhalb der Tabelle (Issue #397).</summary>
    public IReadOnlyList<string> OffenePlaetze { get; init; } = [];

    /// <summary>Sätze unter der Tabelle zu den Entscheidungsspielen der Gruppe (#484).</summary>
    public IReadOnlyList<string> Entscheidungshinweise { get; init; } = [];

    /// <summary>Die Tabelle für die Anzeige (#710): Gruppenbezeichnung und Platzhalter der offenen Plätze nach der
    /// Regel der Runde. Liefert ein neues Objekt – erst umwandeln, dann Auswahl und Listen füllen.</summary>
    public GruppenTabelle FuerAnzeige(TurnierRunde runde, IReadOnlyList<TurnierRunde> alleRunden) => this with
    {
        Bezeichnungsart = Gruppenbezeichnungen.Bestimmen(runde, alleRunden),
        OffenePlaetze   = [.. OffenePlaetze.Select(p => PlatzhalterAnzeige.Text(p, runde, alleRunden) ?? p)],
    };
}
