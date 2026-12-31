using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Simulation;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;

namespace Fussballturnierverwaltung.Domain.Entitaeten.Turniere;

public class TurnierInstanz : ProtokollierteEntitaet
{
    public string Name { get; set; } = string.Empty;
    public string Beschreibung { get; set; } = string.Empty;
    // Kurze Formatangabe, z. B. "32 Teams · 1998–2022" (Issue #367) — unterscheidet gleichnamige Vorlagen.
    public string Variante { get; set; } = string.Empty;
    public string SaisonOderJahr { get; set; } = string.Empty;
    public TurnierKategorie Kategorie { get; set; }
    public int? ZielMannschaftsanzahl { get; set; }
    public byte[]? Logo { get; set; }
    public DateOnly? Startdatum { get; set; }
    public DateOnly? Enddatum { get; set; }
    public TurnierStatus Status { get; set; }

    /// <summary>#679: Seed der verborgenen Turnierstärke je Team (<c>Turnierstaerke.Wert</c>). null = noch nicht gezogen;
    /// die erste Simulation setzt ihn, ein neuer Durchlauf (alle Ergebnisse gelöscht) zieht einen neuen. Wird nie angezeigt
    /// und nicht in Klone kopiert.</summary>
    public int? StaerkeSeed { get; set; }

    /// <summary>#359: Schalter „Dynamische Teamstärke“ – Erfolge und Überraschungen verändern die Stärke der Teams im
    /// Turnierverlauf (Elo-Modell, <c>DynamischeTeamstaerke</c>). Standard aus; der Stand wird nicht gespeichert, sondern aus den
    /// Ergebnissen berechnet. Wird in Klone kopiert.</summary>
    public bool DynamischeTeamstaerkeAktiv { get; set; }

    /// <summary>#659: Schalter „Für alle Zuschauer sichtbar“ – jeder angemeldete Benutzer darf das Turnier ansehen, auch ohne
    /// Zuordnung. Standard aus; wird nicht in Klone kopiert und gilt nie für Vorlagen.</summary>
    public bool FuerAlleSichtbar { get; set; }

    public int? StandardRegelwerkId { get; set; }
    public Regelwerk? StandardRegelwerk { get; set; }

    public int? VerbandId { get; set; }
    public Verband? Verband { get; set; }
    public int? LandId { get; set; }
    public Land? Land { get; set; }
    public MannschaftsartFilter MannschaftsartFilter { get; set; } = MannschaftsartFilter.Alle;

    // Titelverteidiger (Issue #349, ab #577 eine Liste wie die Gastgeber) — kommen bei Runden mit einer Topfregel
    // ab TitelverteidigerUndRangliste in Topf 1. Meist einer, bei der CL bis 2023/24 zwei.
    public ICollection<TurnierTitelverteidiger> Titelverteidiger { get; set; } = new List<TurnierTitelverteidiger>();

    // Gastgeber (Issue #352) — behalten auf neutralem Platz (TurnierRunde.NeutralerSpielort) ihren Heimvorteil.
    // Mehrere möglich (WM 2026, EM 2008/2012); bei Vereinen z.B. der Klub, in dessen Stadion das Finale stattfindet.
    public ICollection<TurnierGastgeber> Gastgeber { get; set; } = new List<TurnierGastgeber>();

    public ICollection<TurnierRunde> Runden { get; set; } = new List<TurnierRunde>();
    public ICollection<Spiel> Spiele { get; set; } = new List<Spiel>();
    public ICollection<Auslosung> Auslosungen { get; set; } = new List<Auslosung>();
    public ICollection<SimulationsLauf> SimulationsLaeufe { get; set; } = new List<SimulationsLauf>();
    public ICollection<VerbandsQuote> VerbandsQuoten { get; set; } = new List<VerbandsQuote>();
    public ICollection<LandesQuote> LandesQuoten { get; set; } = new List<LandesQuote>();

    // #778: Der UIA-Name eines (noch nicht angezeigten) Eintrags einer Auswahlliste ist ToString() des gebundenen
    // Objekts; Name und Variante, wie die Vorlagenauswahl sie zeigt, lassen die GUI-Tests einen Eintrag exakt finden.
    public override string ToString() => string.IsNullOrEmpty(Variante) ? Name : $"{Name} {Variante}";
}
