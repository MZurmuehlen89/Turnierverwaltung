using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;

namespace Fussballturnierverwaltung.Application.Zugaenge;

/// <summary>Ein angemeldetes Gerät: Was das Cookie trägt.</summary>
public sealed record AngemeldetesGeraet(Benutzer Benutzer, string Geraet);

/// <summary>Entweder ein Gerät oder der Grund der Ablehnung.</summary>
public sealed record AnmeldeErgebnis(AngemeldetesGeraet? Geraet, ZugangsFehler? Fehler)
{
    public static implicit operator AnmeldeErgebnis(ZugangsFehler fehler) => new(null, fehler);
    public static implicit operator AnmeldeErgebnis(AngemeldetesGeraet geraet) => new(geraet, null);
}

/// <summary>Anmeldung eines Benutzers mit QR-Schlüssel oder PIN und die laufende Prüfung (#658). Arbeitet vor der Anmeldung
/// und läuft deshalb im Scope des Servers.</summary>
public sealed class ZugangsAnmeldung(IBenutzerkontoRepository repository, ZugangsGeheimnisse geheimnisse, TimeProvider zeit)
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
        if (ZugangsPruefung.Fehler(konto, Jetzt) is { } fehler) return fehler;
        // Mit einem neuen Code ist das alte Gerät abgemeldet
        return konto!.GeraeteKennung == geraet ? Angemeldet(konto) : ZugangsFehler.Unbekannt;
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
            if (ZugangsPruefung.Fehler(konto, Jetzt) is { } fehler) return fehler;
            if (konto.GeraeteKennung is { } geraet && geraet != bisherigesGeraet) return ZugangsFehler.AnderesGeraet;
            konto.GeraeteKennung ??= ZugangsGeheimnisse.NeuerZufallstext();
            konto.LetzteAnmeldung = Jetzt;
            return Angemeldet(konto);
        }, ct) ?? ZugangsFehler.Unbekannt;
    }

    private DateTime Jetzt => zeit.GetUtcNow().UtcDateTime;

    private static AngemeldetesGeraet Angemeldet(Benutzerkonto konto) =>
        new(Benutzer.Von(konto), konto.GeraeteKennung!);
}
