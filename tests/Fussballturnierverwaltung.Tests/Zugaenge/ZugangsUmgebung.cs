using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Fussballturnierverwaltung.Infrastructure.Zugaenge;
using Fussballturnierverwaltung.Web.Sitzung;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Tests.Zugaenge;

/// <summary>Eine Uhr, die nur der Test verstellt.</summary>
internal sealed class StellbareZeit : TimeProvider
{
    public DateTimeOffset Jetzt { get; set; } = new(2027, 6, 12, 10, 0, 0, TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow() => Jetzt;
    public void Weiter(TimeSpan dauer) => Jetzt += dauer;
}

/// <summary>Die Dienste rund um die Helfer-Zugänge (#658) auf einer InMemory-Datenbank mit einem Turnier. Verwaltung und
/// Anmeldung arbeiten wie in der App in getrennten Kontexten.</summary>
internal sealed class ZugangsUmgebung
{
    public const int TURNIER = 1;

    private readonly Func<TurnierverwaltungDbContext> _neuerContext;

    public ZugangsUmgebung(Func<TurnierverwaltungDbContext>? neuerContext = null)
    {
        var datenbank = Guid.NewGuid().ToString();
        _neuerContext = neuerContext ?? (() => new(new DbContextOptionsBuilder<TurnierverwaltungDbContext>()
            .UseInMemoryDatabase(datenbank).Options));
        if (neuerContext is null) TurnierAnlegen();
    }

    public StellbareZeit Zeit { get; } = new();
    public ZugangsGeheimnisse Geheimnisse { get; } = new(new GeheimnisSchutz(new EphemeralDataProtectionProvider()));

    public DateTime Morgen => Zeit.Jetzt.UtcDateTime.AddDays(1);

    public TurnierverwaltungDbContext NeuerContext() => _neuerContext();

    /// <summary>Verwaltung mit eigenem, langlebigem Kontext wie eine offene Seite.</summary>
    public TurnierZugangService Verwaltung(IAktuellerBenutzer? benutzer = null) =>
        new(new TurnierZugangRepository(NeuerContext()), Geheimnisse, new TurnierZugangValidator(), benutzer ?? new HostBenutzer(), Zeit);

    public ZugangsAnmeldung Anmeldung() => new(new TurnierZugangRepository(NeuerContext()), Geheimnisse, Zeit);

    public async Task<(int Id, ZugangCode Code)> ZugangAnlegenAsync(string bezeichnung = "Feld 1 – Anna", int turnier = TURNIER)
    {
        var verwaltung = Verwaltung();
        int id = await verwaltung.AnlegenAsync(turnier, new(bezeichnung, Morgen));
        return (id, (await verwaltung.CodeAbrufenAsync(id))!);
    }

    public static SitzungsBenutzer Als(Benutzer benutzer)
    {
        var sitzung = new SitzungsBenutzer();
        sitzung.Setzen(benutzer);
        return sitzung;
    }

    private void TurnierAnlegen()
    {
        using var context = NeuerContext();
        context.Add(new TurnierInstanz { Id = TURNIER, Name = "Sommerturnier", SaisonOderJahr = "2027" });
        context.SaveChanges();
    }
}
