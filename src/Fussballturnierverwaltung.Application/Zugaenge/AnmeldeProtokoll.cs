using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;
using Fussballturnierverwaltung.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Fussballturnierverwaltung.Application.Zugaenge;

/// <summary>Woher eine Anfrage kam; die Gerätekennung darf ungekürzt sein.</summary>
public sealed record Herkunft(string Netzadresse, string? Geraet = null);

/// <summary>Schreibt das Anmeldeprotokoll (#846). Verlangt kein Recht: Geschrieben wird auch für jemanden, der noch nicht
/// angemeldet ist. Lesen geht nur über <see cref="AnmeldeprotokollService"/>. Keine Methode nimmt einen Code entgegen.</summary>
public sealed class AnmeldeProtokoll(
    IAnmeldeprotokollRepository repository, Protokollbremse bremse, TimeProvider zeit, ILogger<AnmeldeProtokoll> logger)
{
    /// <summary>So lange bleiben Einträge.</summary>
    public const int AUFBEWAHRUNG_JAHRE = 1;

    public Task AngemeldetAsync(
        AnmeldeWeg weg, Benutzer benutzer, Herkunft herkunft, bool neuesGeraet, CancellationToken ct = default)
        => SchreibenAsync(new()
        {
            Ereignis = AnmeldeEreignis.Angemeldet,
            Weg = weg,
            BenutzerNummer = benutzer.KontoId,
            Name = benutzer.Anzeigename,
            Netzadresse = herkunft.Netzadresse,
            Geraet = herkunft.Geraet ?? "",
            NeuesGeraet = neuesGeraet
        }, ct);

    /// <param name="konto">null, wenn der Code zu keinem Benutzer passt.</param>
    public Task AbgelehntAsync(
        AnmeldeWeg weg, Benutzerkonto? konto, string grund, Herkunft herkunft, CancellationToken ct = default)
        // Eigenes Kontingent für echte Benutzer: Sinnlose Codes verdrängten sonst deren Ablehnungen
        => !bremse.Zulassen(konto is null ? weg.ToString() : $"{weg} bekannt", herkunft.Netzadresse) ? Task.CompletedTask : SchreibenAsync(new()
        {
            Ereignis = AnmeldeEreignis.Abgelehnt,
            Weg = weg,
            BenutzerNummer = konto?.Id,
            Name = konto?.Name ?? "",
            Netzadresse = herkunft.Netzadresse,
            Geraet = herkunft.Geraet ?? "",
            Grund = grund
        }, ct);

    /// <summary>Die PIN ist für diese Quelle gesperrt. Je Zeitraum nur ein Eintrag.</summary>
    public Task GesperrtAsync(string netzadresse, CancellationToken ct = default)
        => !bremse.Zulassen(nameof(AnmeldeEreignis.Gesperrt), netzadresse, 1) ? Task.CompletedTask : SchreibenAsync(new()
        {
            Ereignis = AnmeldeEreignis.Gesperrt,
            Weg = AnmeldeWeg.Pin,
            Netzadresse = netzadresse,
            Grund = "Zu viele falsche PINs"
        }, ct);

    public Task AbgemeldetAsync(Benutzer benutzer, Herkunft herkunft, CancellationToken ct = default)
        => SchreibenAsync(new()
        {
            Ereignis = AnmeldeEreignis.Abgemeldet,
            BenutzerNummer = benutzer.KontoId,
            Name = benutzer.Anzeigename,
            Netzadresse = herkunft.Netzadresse,
            Geraet = herkunft.Geraet ?? ""
        }, ct);

    /// <summary>Eine Änderung durch den Administrator, die den Zugang sperrt.</summary>
    public Task ZugangGeaendertAsync(AnmeldeEreignis ereignis, int nummer, string name, CancellationToken ct = default)
        => SchreibenAsync(new() { Ereignis = ereignis, BenutzerNummer = nummer, Name = name }, ct);

    public Task AlteLoeschenAsync(CancellationToken ct = default)
        => repository.AelterLoeschenAsync(Jetzt.AddYears(-AUFBEWAHRUNG_JAHRE), ct);

    /// <summary>Scheitert das Schreiben, gilt der Vorgang trotzdem: Er ist schon gespeichert. Ein Abbruch hier ließe das Gerät
    /// gebunden zurück, ohne dass es seine Kennung je bekäme.</summary>
    private async Task SchreibenAsync(Anmeldeeintrag eintrag, CancellationToken ct)
    {
        eintrag.ZeitUtc = Jetzt;
        eintrag.Netzadresse = Gekuerzt(eintrag.Netzadresse, Anmeldeeintrag.MAX_NETZADRESSE);
        eintrag.Geraet = Gekuerzt(eintrag.Geraet, Anmeldeeintrag.GERAET_ZEICHEN);
        try
        {
            await repository.HinzufuegenAsync(eintrag, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Anmeldeprotokoll: Eintrag {Ereignis} nicht geschrieben", eintrag.Ereignis);
        }
    }

    private static string Gekuerzt(string text, int laenge) => text.Length <= laenge ? text : text[..laenge];

    private DateTime Jetzt => zeit.GetUtcNow().UtcDateTime;
}
