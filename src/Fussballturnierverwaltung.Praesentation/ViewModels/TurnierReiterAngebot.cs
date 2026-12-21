namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Welche Reiter der Turnierdurchführung die Oberfläche hat (#803): Das Web hat Simulation (#805) und
/// Statistik (#806) noch nicht. Befehle dorthin entfallen dann, und die Reiter werden nicht geladen.</summary>
public sealed record TurnierReiterAngebot(bool Simulation, bool Statistik)
{
    public static readonly TurnierReiterAngebot ALLE = new(Simulation: true, Statistik: true);
}
