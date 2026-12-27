using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;

namespace Fussballturnierverwaltung.Application.Zugaenge;

/// <param name="GueltigBis">UTC.</param>
public sealed record TurnierZugangEingabe(string Bezeichnung, DateTime GueltigBis);

public enum ZugangsZustand { Frei, Angemeldet, Abgelaufen, Gesperrt }

/// <summary>Ein Zugang für die Liste des Administrators, ohne Geheimnisse.</summary>
public sealed record ZugangAnzeige(int Id, string Bezeichnung, DateTime GueltigBis, ZugangsZustand Zustand);

/// <summary>Verwaltung der Helfer-Zugänge (#658), nur für den Administrator. Meldungen nennen nie einen Code.</summary>
public sealed class TurnierZugangService(
    ITurnierZugangRepository repository,
    ZugangsGeheimnisse geheimnisse,
    TurnierZugangValidator validator,
    IAktuellerBenutzer benutzer,
    TimeProvider zeit)
{
    public async Task<IReadOnlyList<ZugangAnzeige>> AlleAbrufenAsync(int turnierInstanzId, CancellationToken ct = default)
    {
        NurAdministrator();
        return [.. (await repository.AlleAsync(turnierInstanzId, ct))
            .Select(z => new ZugangAnzeige(z.Id, z.Bezeichnung, z.GueltigBis, Zustand(z)))];
    }

    public async Task<int> AnlegenAsync(int turnierInstanzId, TurnierZugangEingabe eingabe, CancellationToken ct = default)
    {
        NurAdministrator();
        ValidationException.WerfenWennUngueltig(validator.Validieren(eingabe, Jetzt));
        var zugang = new TurnierZugang
        {
            TurnierInstanzId = turnierInstanzId,
            Bezeichnung = eingabe.Bezeichnung.Trim(),
            GueltigBis = eingabe.GueltigBis
        };
        geheimnisse.NeuVergeben(zugang, await repository.AlleAsync(ct: ct));
        await repository.HinzufuegenAsync(zugang, ct);
        return zugang.Id;
    }

    /// <summary>Bezeichnung und Frist. Der Code gilt weiter, der Helfer bleibt angemeldet.</summary>
    public Task AktualisierenAsync(int id, TurnierZugangEingabe eingabe, CancellationToken ct = default)
        => AendernAsync(id, zugang =>
        {
            // Umbenennen geht auch nach Ablauf: Nur eine neue Frist muss in der Zukunft liegen
            bool neueFrist = zugang.GueltigBis != eingabe.GueltigBis;
            ValidationException.WerfenWennUngueltig(validator.Validieren(eingabe, neueFrist ? Jetzt : null));
            // Das Gerät hat sein Cookie mit dem Ablauf verloren, sein Platz muss wieder frei werden
            if (neueFrist && ZugangsPruefung.IstAbgelaufen(zugang, Jetzt)) zugang.GeraeteKennung = null;
            zugang.Bezeichnung = eingabe.Bezeichnung.Trim();
            zugang.GueltigBis = eingabe.GueltigBis;
        }, ct);

    /// <summary>Sperrt sofort und meldet das Gerät ab; nach dem Entsperren gilt derselbe Code wieder.</summary>
    public Task SperreSetzenAsync(int id, bool gesperrt, CancellationToken ct = default)
        => AendernAsync(id, zugang =>
        {
            zugang.Gesperrt = gesperrt;
            if (gesperrt) zugang.GeraeteKennung = null;
        }, ct);

    /// <summary>Neuer QR-Code und neue PIN; der alte Code und das angemeldete Gerät gelten nicht mehr.</summary>
    public async Task CodeErneuernAsync(int id, CancellationToken ct = default)
    {
        NurAdministrator();
        var alle = await repository.AlleAsync(ct: ct);
        await AendernAsync(id, zugang =>
        {
            geheimnisse.NeuVergeben(zugang, alle);
            zugang.GeraeteKennung = null;
        }, ct);
    }

    /// <summary>null, wenn der Code auf diesem Rechner nicht lesbar ist; dann einen neuen erzeugen.</summary>
    public async Task<ZugangCode?> CodeAbrufenAsync(int id, CancellationToken ct = default)
    {
        NurAdministrator();
        return geheimnisse.Oeffnen(await repository.FindenAsync(id, ct) ?? throw NichtGefunden());
    }

    public Task LoeschenAsync(int id, CancellationToken ct = default)
    {
        NurAdministrator();
        return repository.LoeschenAsync(id, ct);
    }

    /// <summary>Ende des letzten Turniertags; ohne Enddatum oder nach dem Turnier das Ende des heutigen Tages.</summary>
    /// <returns>UTC.</returns>
    public DateTime Fristvorschlag(DateOnly? enddatum)
    {
        var heute = DateOnly.FromDateTime(zeit.GetLocalNow().DateTime);
        var tag = enddatum is { } ende && ende > heute ? ende : heute;
        return TimeZoneInfo.ConvertTimeToUtc(tag.ToDateTime(new TimeOnly(23, 59)), zeit.LocalTimeZone);
    }

    private async Task AendernAsync(int id, Action<TurnierZugang> aendern, CancellationToken ct)
    {
        NurAdministrator();
        bool gefunden = await repository.AendernAsync(id, zugang =>
        {
            aendern(zugang);
            return true;
        }, ct);
        if (!gefunden) throw NichtGefunden();
    }

    private ZugangsZustand Zustand(TurnierZugang zugang) => ZugangsPruefung.Fehler(zugang, Jetzt) switch
    {
        ZugangsFehler.Gesperrt => ZugangsZustand.Gesperrt,
        ZugangsFehler.Abgelaufen => ZugangsZustand.Abgelaufen,
        _ => zugang.GeraeteKennung is null ? ZugangsZustand.Frei : ZugangsZustand.Angemeldet
    };

    private DateTime Jetzt => zeit.GetUtcNow().UtcDateTime;

    private void NurAdministrator()
    {
        if (!benutzer.Aktuell.IstAdministrator) throw new KeinZugriffException(KeinZugriffException.NUR_ADMINISTRATOR);
    }

    private static InvalidOperationException NichtGefunden() => new("Diesen Zugang gibt es nicht mehr.");
}
