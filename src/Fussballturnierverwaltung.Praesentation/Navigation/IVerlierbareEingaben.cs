namespace Fussballturnierverwaltung.Praesentation.Navigation;

/// <summary>Eingaben, die sich nicht zwischenspeichern lassen (begonnene Vorbelegung, #800): Sie zählen nicht als
/// <see cref="IHatUngespeicherteAenderungen"/> — die Seite fragt selbst —, beim Neuladen oder Schließen des Tabs gingen
/// sie aber verloren.</summary>
public interface IVerlierbareEingaben
{
    bool HatVerlierbareEingaben { get; }
}
