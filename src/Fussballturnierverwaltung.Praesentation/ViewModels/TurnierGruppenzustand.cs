namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Welche Gruppen der Turnierliste auf- oder zugeklappt wurden (#551). Lebt so lange wie das Programm bzw. die
/// Web-Sitzung; die Schlüssel unterscheiden Vorlagen und Turniere.</summary>
public class TurnierGruppenzustand
{
    private readonly Dictionary<string, bool> _gesetzt = new(StringComparer.Ordinal);

    public bool IstAufgeklappt(string schluessel, bool standard) => _gesetzt.GetValueOrDefault(schluessel, standard);

    public void Setzen(string schluessel, bool aufgeklappt) => _gesetzt[schluessel] = aufgeklappt;
}
