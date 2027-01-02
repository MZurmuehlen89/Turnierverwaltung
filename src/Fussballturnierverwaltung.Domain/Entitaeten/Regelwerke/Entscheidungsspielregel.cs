using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;

/// <summary>Regel eines <see cref="RankingRegelSet"/> für das Entscheidungsspiel um einen <see cref="Anlass"/> (#484).
/// Ohne Zeile für einen Anlass wird um ihn nicht gespielt, dann entscheiden die folgenden Kriterien.</summary>
public class Entscheidungsspielregel : BasisEntitaet
{
    public int RankingRegelSetId { get; set; }
    public RankingRegelSet RankingRegelSet { get; set; } = null!;
    public EntscheidungsspielAnlass Anlass { get; set; }
    public EntscheidungsspielFormat Format { get; set; }
    public EntscheidungsspielOrt Spielort { get; set; }

    /// <summary>Darf das Spiel (nach Verlängerung) remis enden? Dann entscheiden die folgenden Kriterien (WM 1958).</summary>
    public bool RemisErlaubt { get; set; }
}
