using System.Windows.Input;

namespace Fussballturnierverwaltung.Praesentation.Ribbon;

/// <summary>Die Befehle der Knöpfe, die eine Oberfläche gerade aus <see cref="IRibbonAware.NeuUnterpunkte"/> und
/// <see cref="IRibbonAware.RibbonZusatzGruppen"/> gebaut hat (#746). WinUI baut diese Knöpfe verzögert neu (#338) – solange
/// dürfen sie nur stehen bleiben, wenn der neue Stand dieselben Befehle hat. Andere Befehle heißt: Ein Klick träfe den
/// vorigen Stand (andere Seite, anderer Reiter, andere Runde).
/// <para><see cref="RibbonAktion.ToggleUnterpunkte"/> zählen nicht: <see cref="RibbonToggleAktion.Setzen"/> ist je Aufruf
/// ein neues Delegate, und ihr Flyout öffnet erst ein eigener Klick.</para></summary>
public sealed class GezeigteBefehle
{
    private ICommand?[] _befehle = [];

    public void Merken(IReadOnlyList<RibbonAktion> neuUnterpunkte, IReadOnlyList<RibbonGruppe> gruppen) =>
        _befehle = Sammeln(neuUnterpunkte, gruppen);

    public bool WeichenAb(IReadOnlyList<RibbonAktion> neuUnterpunkte, IReadOnlyList<RibbonGruppe> gruppen) =>
        !_befehle.SequenceEqual(Sammeln(neuUnterpunkte, gruppen), ReferenceEqualityComparer.Instance);

    /// <summary>Gehört <paramref name="befehl"/> zum zuletzt gemerkten Stand?</summary>
    public bool Enthaelt(ICommand? befehl) => _befehle.Contains(befehl, ReferenceEqualityComparer.Instance);

    private static ICommand?[] Sammeln(IReadOnlyList<RibbonAktion> neuUnterpunkte, IReadOnlyList<RibbonGruppe> gruppen) =>
        [.. neuUnterpunkte.Concat(gruppen.SelectMany(g => g.Aktionen)).SelectMany(Befehle)];

    private static IEnumerable<ICommand?> Befehle(RibbonAktion aktion) =>
        [aktion.Befehl, .. aktion.Unteraktionen?.Select(u => u.Befehl) ?? []];
}
