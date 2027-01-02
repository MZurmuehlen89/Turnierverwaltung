using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;

namespace Fussballturnierverwaltung.Domain.Entitaeten.Spiele;

public class Spiel : ProtokollierteEntitaet
{
    public int TurnierInstanzId { get; set; }
    public TurnierInstanz TurnierInstanz { get; set; } = null!;
    public int TurnierRundeId { get; set; }
    public TurnierRunde TurnierRunde { get; set; } = null!;
    public int Spielnummer { get; set; }
    public int? Spieltag { get; set; }

    /// <summary>Gruppe innerhalb einer Gruppenphase (1 = Gruppe A, …), beim Generieren gesetzt (Issue #397).
    /// <c>null</c> außerhalb von Gruppenphasen und bei vor #397 generierten Spielen — dort rekonstruiert der
    /// TabellenService die Gruppen weiterhin aus den Paarungen.</summary>
    public int? GruppenNummer { get; set; }
    public DateOnly? Datum { get; set; }
    public int? HeimMannschaftId { get; set; }
    public Mannschaft? HeimMannschaft { get; set; }
    public string? HeimPlatzhalterName { get; set; }
    public int? AuswaertsMannschaftId { get; set; }
    public Mannschaft? AuswaertsMannschaft { get; set; }
    public string? AuswaertsPlatzhalterName { get; set; }
    public SpielStatus Status { get; set; }
    public bool IstRueckspiel { get; set; }
    public int? HinspielId { get; set; }
    public Spiel? Hinspiel { get; set; }

    public int? HeimQuellSpielId { get; set; }
    public Spiel? HeimQuellSpiel { get; set; }
    public SpielQuellErgebnisTyp? HeimQuellErgebnis { get; set; }

    public int? AuswaertsQuellSpielId { get; set; }
    public Spiel? AuswaertsQuellSpiel { get; set; }
    public SpielQuellErgebnisTyp? AuswaertsQuellErgebnis { get; set; }

    /// <summary>Nur bei einem Entscheidungsspiel (#484): der obere Platz der Grenze, um die gespielt wird
    /// (Platz 17 bei der Grenze 17/18). <c>null</c> = reguläres Spiel.</summary>
    public int? EntscheidetPlatz { get; set; }

    /// <summary>Hinspiel eines Entscheidungsspiels mit Rückspiel – es darf remis enden (#484).</summary>
    public bool IstEntscheidungsHinspiel { get; set; }

    /// <summary>Entscheidungsspiel, das nach der Verlängerung remis enden darf; dann entscheiden die folgenden Kriterien
    /// (#484, WM 1958).</summary>
    public bool EntscheidungsRemisErlaubt { get; set; }

    /// <summary>Spielort abweichend von der Runde (#484, Entscheidungsspiel auf neutralem Platz);
    /// <c>null</c> = Angabe der Runde.</summary>
    public bool? NeutralerSpielort { get; set; }

    public bool IstEntscheidungsspiel => EntscheidetPlatz is not null;

    /// <summary>Ob das Spiel auf neutralem Platz stattfindet: die eigene Angabe, sonst die der Runde.</summary>
    public bool AufNeutralemPlatz(TurnierRunde? runde) => NeutralerSpielort ?? runde?.NeutralerSpielort ?? false;

    public SpielErgebnis? Ergebnis { get; set; }
    public ICollection<SpielEreignis> Ereignisse { get; set; } = new List<SpielEreignis>();
}
