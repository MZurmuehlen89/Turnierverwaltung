using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Application.Auslosungen;

/// <summary>Ausgang eines Regel-Schalters (#714). <paramref name="Abgehakt"/>: Gegenregeln, die bereits
/// gespeichert abgehakt sind (bleiben es auch bei einem späteren Fehler). <paramref name="Fehlermeldung"/>:
/// gesetzt, wenn die angeklickte Regel nicht gespeichert wurde — der Schalter zeigt dann wieder den alten Stand.</summary>
public sealed record RegelSchalterErgebnis(IReadOnlyList<AuslosungsRegelArt> Abgehakt, string? Fehlermeldung)
{
    public bool Gespeichert => Fehlermeldung is null;
}

/// <summary>Speichert einen Regel-Schalter der Auslosung samt gegenseitigem Ausschluss (#423/#705) und sagt,
/// was gespeichert ist und was die Oberfläche zurücksetzen muss. Gegenregeln werden erst abgehakt, dann die
/// angeklickte Regel gespeichert — nacheinander, ein DbContext verträgt keine zwei gleichzeitigen Operationen.</summary>
public class RegelSchalterSpeicherung(AuslosungService auslosungService)
{
    /// <param name="aktiveRegeln">Die Regeln, die in der Oberfläche gerade angehakt sind.</param>
    public async Task<RegelSchalterErgebnis> SpeichernAsync(
        int auslosungId, AuslosungsRegelArt art, bool aktiv, IReadOnlyCollection<AuslosungsRegelArt> aktiveRegeln)
    {
        var abgehakt = new List<AuslosungsRegelArt>();
        try
        {
            if (aktiv)
            {
                foreach (var andere in aktiveRegeln.Where(r => AuslosungsRegelKompatibilitaet.SchliessenSichAus(art, r)).ToList())
                {
                    await auslosungService.RegelDeaktivierenAsync(auslosungId, andere);
                    abgehakt.Add(andere);
                }
                await auslosungService.RegelHinzufuegenOderAktivierenAsync(
                    auslosungId, art, AuslosungsRegelKompatibilitaet.AnzeigeName(art));
            }
            else
            {
                await auslosungService.RegelDeaktivierenAsync(auslosungId, art);
            }
            return new RegelSchalterErgebnis(abgehakt, null);
        }
        catch (Exception ex)
        {
            return new RegelSchalterErgebnis(abgehakt, ex.Message);
        }
    }
}
