using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Fussballturnierverwaltung.Infrastructure.Zugaenge;
using Fussballturnierverwaltung.Web.Sitzung;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fussballturnierverwaltung.Tests.Zugaenge;

/// <summary>Kurzformen für Tests; der Dienst selbst kennt nur Pakete von Änderungen.</summary>
internal static class ZuordnungKurzformen
{
    /// <summary>Wer noch nicht zugeordnet ist, bekommt die Gruppe.</summary>
    public static Task ZuordnenAsync(this TurnierzuordnungService service, IReadOnlyCollection<int> benutzerIds,
        IReadOnlyCollection<int> turnierIds, Benutzergruppe gruppe, CancellationToken ct = default)
        => service.AendernAsync([.. from b in benutzerIds from t in turnierIds select new Zuordnungsaenderung(b, t, gruppe, null)], ct);

    /// <summary>Gibt einer vorhandenen Zuordnung eine andere Gruppe.</summary>
    public static Task UmstellenAsync(this TurnierzuordnungService service, int benutzerId, int turnierId,
        (Benutzergruppe Von, Benutzergruppe Nach) rolle, CancellationToken ct = default)
        => service.AendernAsync([new(benutzerId, turnierId, rolle.Nach, rolle.Von)], ct);

    public static Task EntfernenAsync(this TurnierzuordnungService service, int benutzerId, int turnierId,
        Benutzergruppe bisher, CancellationToken ct = default)
        => service.AendernAsync([new(benutzerId, turnierId, null, bisher)], ct);
}

/// <summary>Eine Uhr, die nur der Test verstellt.</summary>
internal sealed class StellbareZeit : TimeProvider
{
    public DateTimeOffset Jetzt { get; set; } = new(2027, 6, 12, 10, 0, 0, TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow() => Jetzt;
    public void Weiter(TimeSpan dauer) => Jetzt += dauer;
}

/// <summary>Die Dienste rund um die Benutzer (#658, #847) auf einer InMemory-Datenbank mit zwei Turnieren und einer Vorlage. Verwaltung und
/// Anmeldung arbeiten wie in der App in getrennten Kontexten.</summary>
internal sealed class ZugangsUmgebung
{
    public const int TURNIER = 1;
    public const int ZWEITES_TURNIER = 2;
    public const int VORLAGE = 3;

    private readonly Func<TurnierverwaltungDbContext> _neuerContext;

    public ZugangsUmgebung(Func<TurnierverwaltungDbContext>? neuerContext = null)
    {
        var datenbank = Guid.NewGuid().ToString();
        _neuerContext = neuerContext ?? (() => new(new DbContextOptionsBuilder<TurnierverwaltungDbContext>()
            .UseInMemoryDatabase(datenbank).Options));
        if (neuerContext is null) TurniereAnlegen();
    }

    public StellbareZeit Zeit { get; } = new();
    public ZugangsGeheimnisse Geheimnisse { get; } = new(new GeheimnisSchutz(new EphemeralDataProtectionProvider()));

    public DateTime Morgen => Zeit.Jetzt.UtcDateTime.AddDays(1);

    public TurnierverwaltungDbContext NeuerContext() => _neuerContext();

    /// <summary>Wie in der App eine Bremse für alle.</summary>
    public AnmeldeProtokoll Protokoll(TurnierverwaltungDbContext? context = null) =>
        new(new AnmeldeprotokollRepository(context ?? NeuerContext()), _bremse ??= new Protokollbremse(Zeit), Zeit,
            NullLogger<AnmeldeProtokoll>.Instance);

    /// <summary>Was im Anmeldeprotokoll steht, älteste zuerst.</summary>
    public async Task<List<Anmeldeeintrag>> EintraegeAsync()
    {
        await using var context = NeuerContext();
        return await context.Anmeldeprotokoll.OrderBy(e => e.Id).ToListAsync();
    }

    private Protokollbremse? _bremse;

    /// <summary>Verwaltung mit eigenem, langlebigem Kontext wie eine offene Seite.</summary>
    public BenutzerkontoService Verwaltung(IAktuellerBenutzer? benutzer = null)
    {
        var context = NeuerContext();
        return new(new BenutzerkontoRepository(context), Geheimnisse, new BenutzerkontoValidator(), benutzer ?? new HostBenutzer(),
            Protokoll(context), Zeit);
    }

    public TurnierzuordnungService Zuordnung(IAktuellerBenutzer? benutzer = null)
    {
        var context = NeuerContext();
        return new(new TurnierzuordnungRepository(context), new BenutzerkontoRepository(context), benutzer ?? new HostBenutzer());
    }

    public ZugangsAnmeldung Anmeldung()
    {
        var context = NeuerContext();
        return new(new BenutzerkontoRepository(context), new TurnierzuordnungRepository(context), Geheimnisse, Protokoll(context), Zeit);
    }

    public async Task<(int Id, ZugangCode Code)> ZugangAnlegenAsync(string name = "Feld 1 – Anna", bool appAdministrator = false)
    {
        var verwaltung = Verwaltung();
        int id = await verwaltung.AnlegenAsync(new(name, Morgen, appAdministrator));
        return (id, (await verwaltung.CodeAbrufenAsync(id))!);
    }

    /// <summary>Ein Benutzer mit dieser Gruppe in jedem der Turniere (#659).</summary>
    public static Benutzer Mitglied(Benutzergruppe gruppe, params int[] turniere) =>
        Mitglied([.. turniere.Select(t => (t, gruppe))]);

    public static Benutzer Mitglied(params (int TurnierId, Benutzergruppe Gruppe)[] turniere) =>
        Benutzer.Helfer(1, "Anna") with { Turniere = new(turniere.ToDictionary(t => t.TurnierId, t => t.Gruppe), []) };

    public static SitzungsBenutzer Als(Benutzer benutzer)
    {
        var sitzung = new SitzungsBenutzer();
        sitzung.Setzen(benutzer);
        return sitzung;
    }

    private void TurniereAnlegen()
    {
        using var context = NeuerContext();
        context.Add(new TurnierInstanz { Id = TURNIER, Name = "Sommerturnier", SaisonOderJahr = "2027" });
        context.Add(new TurnierInstanz { Id = ZWEITES_TURNIER, Name = "Winterturnier", SaisonOderJahr = "2027" });
        context.Add(new TurnierInstanz { Id = VORLAGE, Name = "Liga", Status = TurnierStatus.Vorlage });
        context.SaveChanges();
    }
}
