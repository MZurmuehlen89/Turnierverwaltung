using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Application.Zugaenge;

/// <param name="GueltigBis">UTC; null = unbefristet.</param>
public sealed record BenutzerkontoEingabe(string Name, DateTime? GueltigBis = null, bool IstAppAdministrator = false);

public enum BenutzerZustand { NichtAngemeldet, Angemeldet, Abgelaufen, Deaktiviert, Anonymisiert }

/// <summary>Ein Benutzer für die Liste des Administrators, ohne Geheimnisse.</summary>
/// <param name="GueltigBis">UTC; null = unbefristet.</param>
/// <param name="IstZugeordnet">Gehört zu mindestens einem Turnier.</param>
public sealed record BenutzerAnzeige(
    int Id, string Name, DateTime? GueltigBis, bool IstAppAdministrator, bool IstZugeordnet, BenutzerZustand Zustand,
    DateTime? LetzteAnmeldung = null)
{
    public bool IstLoeschbar => !IstZugeordnet;
}

/// <summary>Verwaltung der Benutzer (#847), nur für den App-Administrator. Meldungen nennen nie einen Code. Turniere ordnet
/// <see cref="TurnierzuordnungService"/> zu.</summary>
#pragma warning disable S107 // Verwaltung, Code, Prüfung, Recht, Protokoll und Uhr: eine Aufgabe, je Abhängigkeit ein Teil davon
public sealed class BenutzerkontoService(
    IBenutzerkontoRepository repository,
    ZugangsGeheimnisse geheimnisse,
    BenutzerkontoValidator validator,
    IAktuellerBenutzer benutzer,
    AnmeldeProtokoll protokoll,
    TimeProvider zeit)
#pragma warning restore S107
{
    /// <summary>So lange gilt ein neu erzeugter Code mindestens.</summary>
    public static readonly TimeSpan NEUER_CODE_GILT = TimeSpan.FromHours(24);

    public const string NOCH_ZUGEORDNET =
        "Dieser Benutzer ist noch einem Turnier zugeordnet. Entferne ihn dort, dann lässt er sich löschen.";

    public async Task<IReadOnlyList<BenutzerAnzeige>> AlleAbrufenAsync(CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.BenutzerVerwalten);
        var zugeordnet = await repository.ZugeordneteAsync(ct);
        return [.. (await repository.AlleAsync(ct)).Select(k => new BenutzerAnzeige(
            k.Id, k.Name, k.GueltigBis, k.IstAppAdministrator, zugeordnet.Contains(k.Id), Zustand(k), k.LetzteAnmeldung))];
    }

    public async Task<int> AnlegenAsync(BenutzerkontoEingabe eingabe, CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.BenutzerVerwalten);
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
    /// <param name="bisher">Der Stand, mit dem das Formular gefüllt wurde: Geschrieben wird nur, was davon abweicht. App und
    /// Web-Server ändern gleichzeitig, sonst holte ein Umbenennen ein inzwischen entzogenes Recht zurück.</param>
    public Task AktualisierenAsync(
        int id, BenutzerkontoEingabe eingabe, BenutzerkontoEingabe? bisher = null, CancellationToken ct = default)
        => AendernAsync(id, konto =>
        {
            var neu = bisher is null ? eingabe : NurGeaendert(konto, bisher, eingabe);
            // Umbenennen geht auch nach Ablauf: Nur eine neue Frist muss in der Zukunft liegen
            bool neueFrist = konto.GueltigBis != neu.GueltigBis;
            ValidationException.WerfenWennUngueltig(validator.Validieren(neu, neueFrist ? Jetzt : null));
            // Das Gerät hat sein Cookie mit dem Ablauf verloren, sein Platz muss wieder frei werden
            if (neueFrist && ZugangsPruefung.IstAbgelaufen(konto, Jetzt)) konto.GeraeteKennung = null;
            konto.Name = neu.Name.Trim();
            konto.GueltigBis = neu.GueltigBis;
            konto.IstAppAdministrator = neu.IstAppAdministrator;
        }, ct);

    private static BenutzerkontoEingabe NurGeaendert(Benutzerkonto konto, BenutzerkontoEingabe bisher, BenutzerkontoEingabe eingabe)
        => new(
            eingabe.Name == bisher.Name ? konto.Name : eingabe.Name,
            eingabe.GueltigBis == bisher.GueltigBis ? konto.GueltigBis : eingabe.GueltigBis,
            eingabe.IstAppAdministrator == bisher.IstAppAdministrator ? konto.IstAppAdministrator : eingabe.IstAppAdministrator);

    /// <summary>Deaktivieren wirkt sofort und meldet das Gerät ab; nach dem Aktivieren gilt derselbe Code wieder.</summary>
    public async Task DeaktiviertSetzenAsync(int id, bool deaktiviert, CancellationToken ct = default)
    {
        var name = "";
        await AendernAsync(id, konto =>
        {
            konto.Deaktiviert = deaktiviert;
            if (deaktiviert) konto.GeraeteKennung = null;
            name = konto.Name;
        }, ct);
        if (deaktiviert) await protokoll.ZugangGeaendertAsync(AnmeldeEreignis.Deaktiviert, id, name, ct);
    }

    /// <summary>Neuer QR-Code und neue PIN; der alte Code und das angemeldete Gerät gelten nicht mehr. Eine Frist, die früher
    /// endet, wird bis <see cref="NEUER_CODE_GILT"/> ab jetzt verlängert, sonst liefe der neue Code ins Leere; eine spätere
    /// Frist und „unbefristet“ bleiben.</summary>
    public async Task CodeErneuernAsync(int id, CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.BenutzerVerwalten);
        var alle = await repository.AlleAsync(ct);
        var name = "";
        await AendernAsync(id, konto =>
        {
            name = konto.Name;
            geheimnisse.NeuVergeben(konto, alle);
            konto.GeraeteKennung = null;
            if (konto.GueltigBis < Jetzt + NEUER_CODE_GILT) konto.GueltigBis = Jetzt + NEUER_CODE_GILT;
        }, ct);
        await protokoll.ZugangGeaendertAsync(AnmeldeEreignis.NeuerCode, id, name, ct);
    }

    /// <summary>null, wenn der Code auf diesem Rechner nicht lesbar ist; dann einen neuen erzeugen.</summary>
    public async Task<ZugangCode?> CodeAbrufenAsync(int id, CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.BenutzerVerwalten);
        return geheimnisse.Oeffnen(await repository.FindenAsync(id, ct) ?? throw NichtGefunden());
    }

    /// <summary>Nur ohne Turnierzuordnung: Wer noch bei einem Turnier mitmacht, verliert seinen Code nicht aus Versehen.
    /// Eine frühere Anmeldung sperrt nicht.</summary>
    public Task LoeschenAsync(int id, CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.BenutzerVerwalten);
        return repository.LoeschenAsync(id, zugeordnet =>
        {
            if (zugeordnet) throw new InvalidOperationException(NOCH_ZUGEORDNET);
        }, ct);
    }

    /// <summary>Entfernt endgültig Name, Code und Turniere und meldet das Gerät ab. Die Id bleibt.</summary>
    public async Task AnonymisierenAsync(int id, CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.BenutzerVerwalten);
        bool gefunden = await repository.AendernOhneTurniereAsync(id, konto =>
        {
            konto.Anonymisiert = konto.Deaktiviert = true;
            konto.IstAppAdministrator = false;
            konto.Name = "";
            konto.SchluesselGeschuetzt = konto.PinGeschuetzt = konto.GeraeteKennung = null;
        }, ct);
        if (!gefunden) throw NichtGefunden();
        await protokoll.ZugangGeaendertAsync(AnmeldeEreignis.Anonymisiert, id, Anmeldeeintrag.AnonymerName(id), ct);
    }

    private async Task AendernAsync(int id, Action<Benutzerkonto> aendern, CancellationToken ct)
    {
        benutzer.Verlangen(Berechtigung.BenutzerVerwalten);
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
