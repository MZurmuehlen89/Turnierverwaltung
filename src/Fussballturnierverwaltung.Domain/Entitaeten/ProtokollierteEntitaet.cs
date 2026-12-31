namespace Fussballturnierverwaltung.Domain.Entitaeten;

/// <summary>Wer wann angelegt und zuletzt geändert hat (#660). Gesetzt ausschließlich vom DbContext beim Speichern, nie
/// von einem Dienst. Alles null: Bestand von vor #660.</summary>
public abstract class ProtokollierteEntitaet : BasisEntitaet
{
    /// <summary>Nummer für den Host ohne eigenes Benutzerkonto; Konten zählen ab 1.</summary>
    public const int ADMINISTRATOR_NUMMER = 0;

    /// <summary>UTC.</summary>
    public DateTime? AngelegtAm { get; set; }

    /// <summary>Id des Benutzerkontos ohne Fremdschlüssel; null = von der App selbst (Seed).</summary>
    public int? AngelegtVonNummer { get; set; }

    /// <summary>UTC.</summary>
    public DateTime? GeaendertAm { get; set; }

    public int? GeaendertVonNummer { get; set; }
}
