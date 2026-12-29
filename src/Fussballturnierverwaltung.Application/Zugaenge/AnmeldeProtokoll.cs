using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Application.Zugaenge;

/// <summary>Schreibt das Anmeldeprotokoll (#846). Verlangt kein Recht: Geschrieben wird auch für jemanden, der noch nicht
/// angemeldet ist. Lesen geht nur über <see cref="AnmeldeprotokollService"/>. Keine Methode nimmt einen Code entgegen.</summary>
public sealed class AnmeldeProtokoll(IAnmeldeprotokollRepository repository, Protokollbremse bremse, TimeProvider zeit)
{
    /// <summary>So lange bleiben Einträge.</summary>
    public const int AUFBEWAHRUNG_JAHRE = 1;

    public Task AngemeldetAsync(
        AnmeldeWeg weg, Benutzer benutzer, string netzadresse, string? geraet, bool neuesGeraet, CancellationToken ct = default)
        => SchreibenAsync(new()
        {
            Ereignis = AnmeldeEreignis.Angemeldet,
            Weg = weg,
            BenutzerNummer = benutzer.KontoId,
            Name = benutzer.Anzeigename,
            Netzadresse = netzadresse,
            Geraet = geraet ?? "",
            NeuesGeraet = neuesGeraet
        }, ct);

    /// <param name="konto">null, wenn der Code zu keinem Benutzer passt.</param>
    public Task AbgelehntAsync(
        AnmeldeWeg weg, Benutzerkonto? konto, string grund, string netzadresse, string? geraet, CancellationToken ct = default)
        => !bremse.Zulassen(netzadresse) ? Task.CompletedTask : SchreibenAsync(new()
        {
            Ereignis = AnmeldeEreignis.Abgelehnt,
            Weg = weg,
            BenutzerNummer = konto?.Id,
            Name = konto?.Name ?? "",
            Netzadresse = netzadresse,
            Geraet = geraet ?? "",
            Grund = grund
        }, ct);

    /// <summary>Die PIN ist für diese Quelle gesperrt. Je Zeitraum nur ein Eintrag.</summary>
    public Task GesperrtAsync(string netzadresse, CancellationToken ct = default)
        => !bremse.Zulassen("gesperrt " + netzadresse, 1) ? Task.CompletedTask : SchreibenAsync(new()
        {
            Ereignis = AnmeldeEreignis.Gesperrt,
            Weg = AnmeldeWeg.Pin,
            Netzadresse = netzadresse,
            Grund = "Zu viele falsche PINs"
        }, ct);

    public Task AbgemeldetAsync(Benutzer benutzer, string netzadresse, string? geraet, CancellationToken ct = default)
        => SchreibenAsync(new()
        {
            Ereignis = AnmeldeEreignis.Abgemeldet,
            BenutzerNummer = benutzer.KontoId,
            Name = benutzer.Anzeigename,
            Netzadresse = netzadresse,
            Geraet = geraet ?? ""
        }, ct);

    /// <summary>Eine Änderung durch den Administrator, die den Zugang sperrt.</summary>
    public Task ZugangGeaendertAsync(AnmeldeEreignis ereignis, int nummer, string name, CancellationToken ct = default)
        => SchreibenAsync(new() { Ereignis = ereignis, BenutzerNummer = nummer, Name = name }, ct);

    public Task AlteLoeschenAsync(CancellationToken ct = default)
        => repository.AelterLoeschenAsync(Jetzt.AddYears(-AUFBEWAHRUNG_JAHRE), ct);

    private Task SchreibenAsync(Anmeldeeintrag eintrag, CancellationToken ct)
    {
        eintrag.ZeitUtc = Jetzt;
        eintrag.Netzadresse = Gekuerzt(eintrag.Netzadresse, Anmeldeeintrag.MAX_NETZADRESSE);
        eintrag.Geraet = Gekuerzt(eintrag.Geraet, Anmeldeeintrag.GERAET_ZEICHEN);
        return repository.HinzufuegenAsync(eintrag, ct);
    }

    private static string Gekuerzt(string text, int laenge) => text.Length <= laenge ? text : text[..laenge];

    private DateTime Jetzt => zeit.GetUtcNow().UtcDateTime;
}
