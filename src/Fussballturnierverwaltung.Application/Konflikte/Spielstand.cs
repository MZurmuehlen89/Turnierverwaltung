using Fussballturnierverwaltung.Application.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;

namespace Fussballturnierverwaltung.Application.Konflikte;

/// <summary>Was der Nutzer von einem Spiel gesehen hat, als er zu bearbeiten begann (#656): Paarung und Ergebnis. Als Wert
/// festgehalten, weil das geladene <see cref="Spiel"/> vor jedem Speichern auf den Stand der Datenbank gebracht wird.</summary>
public sealed record Spielstand(int? HeimMannschaftId, int? AuswaertsMannschaftId, int? ErgebnisId, DateTime? ErgebnisGeaendertAm)
{
    public static Spielstand Von(Spiel spiel) => new(
        spiel.HeimMannschaftId, spiel.AuswaertsMannschaftId, spiel.Ergebnis?.Id, spiel.Ergebnis?.GeaendertAm);

    /// <summary>Wirft, wenn <paramref name="spiel"/> (frisch geladen) nicht mehr diesem Stand entspricht.</summary>
    public void Verlangen(Spiel spiel)
    {
        var aktuell = Von(spiel);
        if (aktuell == this) return;

        if ((aktuell.HeimMannschaftId, aktuell.AuswaertsMannschaftId) != (HeimMannschaftId, AuswaertsMannschaftId))
            throw new KonfliktException(new(Konfliktgegenstand.Spiel) { Stand = Paarung(spiel) });
        if (spiel.Ergebnis is not { } ergebnis)
            throw new KonfliktException(new(Konfliktgegenstand.Ergebnis, Geloescht: true) { Aktuell = aktuell });

        throw new KonfliktException(new(Konfliktgegenstand.Ergebnis)
        {
            VonNummer = ergebnis.GeaendertVonNummer, Am = ergebnis.GeaendertAm, Aktuell = aktuell,
            Stand = $"{ergebnis.HeimToreGesamt}:{ergebnis.AuswaertsToreGesamt} {SpielErgebnisFormatierer.DetailText(ergebnis)}".TrimEnd()
        });
    }

    private static string Paarung(Spiel spiel) =>
        $"{spiel.HeimMannschaft?.Name ?? spiel.HeimPlatzhalterName} – {spiel.AuswaertsMannschaft?.Name ?? spiel.AuswaertsPlatzhalterName}";
}
