using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;

namespace Fussballturnierverwaltung.Application.Zugaenge;

/// <param name="GueltigBis">UTC; null = unbefristet.</param>
public sealed record BenutzerkontoEingabe(string Name, DateTime? GueltigBis = null, bool IstAppAdministrator = false);

public enum BenutzerZustand { NichtAngemeldet, Angemeldet, Abgelaufen, Deaktiviert, Anonymisiert }

/// <summary>Ein Benutzer für die Liste des Administrators, ohne Geheimnisse.</summary>
/// <param name="GueltigBis">UTC; null = unbefristet.</param>
/// <param name="LetzteAnmeldung">UTC; null = noch nie, nur dann lässt er sich löschen.</param>
public sealed record BenutzerAnzeige(
    int Id, string Name, DateTime? GueltigBis, bool IstAppAdministrator, DateTime? LetzteAnmeldung, BenutzerZustand Zustand)
{
    public bool IstLoeschbar => LetzteAnmeldung is null;
}

/// <summary>Verwaltung der Benutzer (#847), nur für den App-Administrator. Meldungen nennen nie einen Code. Turniere ordnet
/// <see cref="TurnierzuordnungService"/> zu.</summary>
public sealed class BenutzerkontoService(
    IBenutzerkontoRepository repository,
    ZugangsGeheimnisse geheimnisse,
    BenutzerkontoValidator validator,
    IAktuellerBenutzer benutzer,
    TimeProvider zeit)
{
    public const string SCHON_ANGEMELDET =
        "Dieser Benutzer hat sich schon angemeldet und lässt sich nicht mehr löschen. Du kannst ihn deaktivieren oder anonymisieren.";

    public async Task<IReadOnlyList<BenutzerAnzeige>> AlleAbrufenAsync(CancellationToken ct = default)
    {
        benutzer.NurAdministrator();
        return [.. (await repository.AlleAsync(ct)).Select(k => new BenutzerAnzeige(
            k.Id, k.Name, k.GueltigBis, k.IstAppAdministrator, k.LetzteAnmeldung, Zustand(k)))];
    }

    public async Task<int> AnlegenAsync(BenutzerkontoEingabe eingabe, CancellationToken ct = default)
    {
        benutzer.NurAdministrator();
        ValidationException.WerfenWennUngueltig(validator.Validieren(eingabe, Jetzt));
        var konto = new Benutzerkonto
        {
            Name = eingabe.Name.Trim(),
            GueltigBis = eingabe.GueltigBis,
            IstAppAdministrator = eingabe.IstAppAdministrator
        };
        geheimnisse.NeuVergeben(konto, await repository.AlleAsync(ct));
        await repository.HinzufuegenAsync(konto, ct);
        return konto.Id;
    }

    /// <summary>Name, Frist und App-Administrator. Der Code gilt weiter, der Benutzer bleibt angemeldet.</summary>
    public Task AktualisierenAsync(int id, BenutzerkontoEingabe eingabe, CancellationToken ct = default)
        => AendernAsync(id, konto =>
        {
            // Umbenennen geht auch nach Ablauf: Nur eine neue Frist muss in der Zukunft liegen
            bool neueFrist = konto.GueltigBis != eingabe.GueltigBis;
            ValidationException.WerfenWennUngueltig(validator.Validieren(eingabe, neueFrist ? Jetzt : null));
            // Das Gerät hat sein Cookie mit dem Ablauf verloren, sein Platz muss wieder frei werden
            if (neueFrist && ZugangsPruefung.IstAbgelaufen(konto, Jetzt)) konto.GeraeteKennung = null;
            konto.Name = eingabe.Name.Trim();
            konto.GueltigBis = eingabe.GueltigBis;
            konto.IstAppAdministrator = eingabe.IstAppAdministrator;
        }, ct);

    /// <summary>Deaktivieren wirkt sofort und meldet das Gerät ab; nach dem Aktivieren gilt derselbe Code wieder.</summary>
    public Task DeaktiviertSetzenAsync(int id, bool deaktiviert, CancellationToken ct = default)
        => AendernAsync(id, konto =>
        {
            konto.Deaktiviert = deaktiviert;
            if (deaktiviert) konto.GeraeteKennung = null;
        }, ct);

    /// <summary>Neuer QR-Code und neue PIN; der alte Code und das angemeldete Gerät gelten nicht mehr.</summary>
    public async Task CodeErneuernAsync(int id, CancellationToken ct = default)
    {
        benutzer.NurAdministrator();
        var alle = await repository.AlleAsync(ct);
        await AendernAsync(id, konto =>
        {
            geheimnisse.NeuVergeben(konto, alle);
            konto.GeraeteKennung = null;
        }, ct);
    }

    /// <summary>null, wenn der Code auf diesem Rechner nicht lesbar ist; dann einen neuen erzeugen.</summary>
    public async Task<ZugangCode?> CodeAbrufenAsync(int id, CancellationToken ct = default)
    {
        benutzer.NurAdministrator();
        return geheimnisse.Oeffnen(await repository.FindenAsync(id, ct) ?? throw NichtGefunden());
    }

    /// <summary>Nur wer noch nie angemeldet war: Später verweisen Ergebnisse auf den Benutzer.</summary>
    public Task LoeschenAsync(int id, CancellationToken ct = default)
    {
        benutzer.NurAdministrator();
        return repository.LoeschenAsync(id, konto =>
        {
            if (konto.LetzteAnmeldung is not null) throw new InvalidOperationException(SCHON_ANGEMELDET);
        }, ct);
    }

    /// <summary>Entfernt endgültig Name, Code und Turniere und meldet das Gerät ab. Die Id bleibt.</summary>
    public async Task AnonymisierenAsync(int id, CancellationToken ct = default)
    {
        benutzer.NurAdministrator();
        bool gefunden = await repository.AendernOhneTurniereAsync(id, konto =>
        {
            konto.Anonymisiert = konto.Deaktiviert = true;
            konto.IstAppAdministrator = false;
            konto.Name = "";
            konto.SchluesselGeschuetzt = konto.PinGeschuetzt = konto.GeraeteKennung = null;
        }, ct);
        if (!gefunden) throw NichtGefunden();
    }

    /// <summary>Ende des letzten Turniertags; ohne Enddatum oder nach dem Turnier das Ende des heutigen Tages.</summary>
    /// <returns>UTC.</returns>
    public DateTime Fristvorschlag(DateOnly? enddatum)
    {
        var heute = DateOnly.FromDateTime(zeit.GetLocalNow().DateTime);
        var tag = enddatum is { } ende && ende > heute ? ende : heute;
        return TimeZoneInfo.ConvertTimeToUtc(tag.ToDateTime(new TimeOnly(23, 59)), zeit.LocalTimeZone);
    }

    private async Task AendernAsync(int id, Action<Benutzerkonto> aendern, CancellationToken ct)
    {
        benutzer.NurAdministrator();
        bool gefunden = await repository.AendernAsync(id, konto =>
        {
            if (konto.Anonymisiert)
                throw new InvalidOperationException("Dieser Benutzer ist anonymisiert und lässt sich nicht mehr ändern.");
            aendern(konto);
            return true;
        }, ct);
        if (!gefunden) throw NichtGefunden();
    }

    private BenutzerZustand Zustand(Benutzerkonto konto) => ZugangsPruefung.Fehler(konto, Jetzt) switch
    {
        _ when konto.Anonymisiert => BenutzerZustand.Anonymisiert,
        ZugangsFehler.Deaktiviert => BenutzerZustand.Deaktiviert,
        ZugangsFehler.Abgelaufen => BenutzerZustand.Abgelaufen,
        _ => konto.GeraeteKennung is null ? BenutzerZustand.NichtAngemeldet : BenutzerZustand.Angemeldet
    };

    private DateTime Jetzt => zeit.GetUtcNow().UtcDateTime;

    private static InvalidOperationException NichtGefunden() => new("Diesen Benutzer gibt es nicht mehr.");
}
