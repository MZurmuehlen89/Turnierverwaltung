using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;

namespace Fussballturnierverwaltung.Application.Zugaenge;

/// <summary>Ein angemeldetes Gerät: Was das Cookie trägt.</summary>
public sealed record AngemeldetesGeraet(Benutzer Benutzer, string Geraet);

/// <summary>Entweder ein Gerät oder der Grund der Ablehnung, bei abgelaufener Frist mit deren Ende.</summary>
public sealed record AnmeldeErgebnis(AngemeldetesGeraet? Geraet, ZugangsFehler? Fehler, DateTime? AbgelaufenUtc = null)
{
    public static implicit operator AnmeldeErgebnis(ZugangsFehler fehler) => new(null, fehler);
    public static implicit operator AnmeldeErgebnis(AngemeldetesGeraet geraet) => new(geraet, null);
}

/// <summary>Anmeldung eines Benutzers mit QR-Schlüssel oder PIN und die laufende Prüfung (#658). Arbeitet vor der Anmeldung
/// und läuft deshalb im Scope des Servers.</summary>
public sealed class ZugangsAnmeldung(
    IBenutzerkontoRepository repository, ITurnierzuordnungRepository zuordnungen, ZugangsGeheimnisse geheimnisse, TimeProvider zeit)
{
    /// <param name="bisherigesGeraet">Kennung aus einem vorhandenen Cookie: Wer erneut scannt, bleibt angemeldet.</param>
    public Task<AnmeldeErgebnis> MitSchluesselAsync(string schluessel, string? bisherigesGeraet, CancellationToken ct = default)
        => AnmeldenAsync(z => geheimnisse.SchluesselPasst(z, schluessel), bisherigesGeraet, ct);

    public Task<AnmeldeErgebnis> MitPinAsync(string pin, string? bisherigesGeraet, CancellationToken ct = default)
    {
        // Vom Bildschirm abgelesen, oft in Gruppen getippt: „1234 5678“
        var ziffern = string.Concat(pin.Where(char.IsAsciiDigit));
        return AnmeldenAsync(z => geheimnisse.PinPasst(z, ziffern), bisherigesGeraet, ct);
    }

    /// <summary>Gilt die Anmeldung dieses Geräts noch? Liefert Name und Rechte von jetzt mit.</summary>
    public async Task<AnmeldeErgebnis> PruefenAsync(int kontoId, string geraet, CancellationToken ct = default)
    {
        var konto = await repository.FindenAsync(kontoId, ct);
        if (ZugangsPruefung.Fehler(konto, Jetzt) is { } fehler) return Abgelehnt(fehler, konto);
        // Mit einem neuen Code ist das alte Gerät abgemeldet
        if (konto!.GeraeteKennung != geraet) return ZugangsFehler.Unbekannt;
        return new AngemeldetesGeraet(await MitTurnierenAsync(Benutzer.Von(konto), ct), geraet);
    }

    /// <summary>Gibt den Code für ein anderes Gerät frei.</summary>
    public Task AbmeldenAsync(int kontoId, string geraet, CancellationToken ct = default)
        => repository.AendernAsync(kontoId, konto =>
        {
            if (konto.GeraeteKennung == geraet) konto.GeraeteKennung = null;
            return true;
        }, ct);

    private async Task<AnmeldeErgebnis> AnmeldenAsync(
        Func<Benutzerkonto, bool> passt, string? bisherigesGeraet, CancellationToken ct)
    {
        var treffer = (await repository.AlleAsync(ct)).FirstOrDefault(passt);
        if (treffer is null) return ZugangsFehler.Unbekannt;

        return await repository.AendernAsync<AnmeldeErgebnis>(treffer.Id, konto =>
        {
            // Noch einmal mit dem frischen Stand: Der Code kann in diesem Augenblick ersetzt worden sein
            if (!passt(konto)) return ZugangsFehler.Unbekannt;
            if (ZugangsPruefung.Fehler(konto, Jetzt) is { } fehler) return Abgelehnt(fehler, konto);
            if (konto.GeraeteKennung is { } geraet && geraet != bisherigesGeraet) return ZugangsFehler.AnderesGeraet;
            konto.GeraeteKennung ??= ZugangsGeheimnisse.NeuerZufallstext();
            konto.LetzteAnmeldung = Jetzt;
            // Noch ohne Turniere: Die Seite entsteht erst nach PruefenAsync
            return new AngemeldetesGeraet(Benutzer.Von(konto), konto.GeraeteKennung);
        }, ct) ?? ZugangsFehler.Unbekannt;
    }

    private static AnmeldeErgebnis Abgelehnt(ZugangsFehler fehler, Benutzerkonto? konto) =>
        new(null, fehler, fehler == ZugangsFehler.Abgelaufen ? konto!.GueltigBis : null);

    /// <summary>Der App-Administrator braucht keine Zuordnung, er darf überall alles.</summary>
    private async Task<Benutzer> MitTurnierenAsync(Benutzer benutzer, CancellationToken ct) =>
        benutzer.IstAdministrator
            ? benutzer
            : benutzer with { Turniere = await zuordnungen.ZugangAsync(benutzer.KontoId!.Value, ct) };

    private DateTime Jetzt => zeit.GetUtcNow().UtcDateTime;
}
