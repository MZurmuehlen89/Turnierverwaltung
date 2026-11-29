using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;

namespace Fussballturnierverwaltung.Application.Spielplan;

/// <summary>Speichert generierte Spiele; Rückspiele verweisen auf ihr Hinspiel.</summary>
internal static class SpielplanSpeicherung
{
    /// <summary>Speichert das Ergebnis eines Generators — mit Hin- und Rückspielen erst die Hinspiele, dann die
    /// Rückspiele, jeweils in Spiel-Reihenfolge, in einem Speichervorgang.</summary>
    public static Task ErgebnisSpeichernAsync(ISpielRepository spielRepository, SpielplanErgebnis ergebnis, CancellationToken ct)
    {
        if (!ergebnis.HatHinUndRueckspiele)
            return HinUndRueckspieleSpeichernAsync(spielRepository, ergebnis.Spiele, [], ct);

        var hinspielIndizes      = ergebnis.HinRueckspielPaare.Select(p => p.HinspielIndex).ToHashSet();
        var hinspielJeRueckspiel = ergebnis.HinRueckspielPaare.ToDictionary(p => p.RueckspielIndex, p => p.HinspielIndex);

        var hinspiele   = ergebnis.Spiele.Where((_, i) => hinspielIndizes.Contains(i)).ToList();
        var rueckspiele = ergebnis.Spiele
            .Select((spiel, i) => (Spiel: spiel, Index: i))
            .Where(x => hinspielJeRueckspiel.ContainsKey(x.Index))
            .Select(x => (Hinspiel: ergebnis.Spiele[hinspielJeRueckspiel[x.Index]], Rueckspiel: x.Spiel))
            .ToList();
        return HinUndRueckspieleSpeichernAsync(spielRepository, hinspiele, rueckspiele, ct);
    }

    /// <summary>Speichert <paramref name="hinspiele"/> (ohne Rückspiele: alle Spiele) und die Rückspiele in einem
    /// Speichervorgang, damit es nie Hinspiele ohne Rückspiele gibt (#740). Die HinspielId vergibt EF über den
    /// Verweis <see cref="Spiel.Hinspiel"/>.</summary>
    public static Task HinUndRueckspieleSpeichernAsync(
        ISpielRepository spielRepository, IReadOnlyList<Spiel> hinspiele,
        IReadOnlyList<(Spiel Hinspiel, Spiel Rueckspiel)> rueckspiele, CancellationToken ct)
    {
        foreach (var (hinspiel, rueckspiel) in rueckspiele)
            rueckspiel.Hinspiel = hinspiel;
        return spielRepository.HinzufuegenMehrfachAsync([.. hinspiele, .. rueckspiele.Select(r => r.Rueckspiel)], ct);
    }
}
