namespace Fussballturnierverwaltung.Web.Sitzung;

/// <summary>Spike #789, Frage d): welche Komponentenbibliothek diese Sitzung zeigt (<c>?ui=mud|fluent|eigen</c>).
/// Je Circuit, damit zwei Browser die Varianten nebeneinander zeigen können.</summary>
public sealed class OberflaechenVariante
{
    public const string EIGEN = "eigen";
    public const string MUD = "mud";
    public const string FLUENT = "fluent";

    public string Name { get; set; } = EIGEN;
}
