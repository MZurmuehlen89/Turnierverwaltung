using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Fussballturnierverwaltung.Tests.Auslosungen;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>#713: Scheitert das Speichern über <see cref="GenericRepository{T}"/>, nimmt das Repository alle offenen
/// Änderungen im Kontext zurück — sonst schreibt das nächste erfolgreiche Speichern sie mit.</summary>
public class GenericRepositoryRuecknahmeTests
{
    private const int AUSLOSUNG_ID = 1;
    private const int LOSTOPF_ID = 1;

    /// <summary>Wirft in <c>SavingChangesAsync</c> eine <see cref="DbUpdateException"/>, solange <see cref="Aktiv"/> gesetzt ist.</summary>
    private sealed class SpeicherFehler : SaveChangesInterceptor
    {
        public bool Aktiv { get; set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
            => Aktiv ? throw new DbUpdateException("Speichern scheitert (Test)") : base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private sealed class Aufbau
    {
        public required string Datenbank { get; init; }
        public required SpeicherFehler Fehler { get; init; }
        public required TurnierverwaltungDbContext Context { get; init; }
        public required AuslosungRepository Repository { get; init; }
    }

    private static TurnierverwaltungDbContext NeuerContext(string datenbank, SpeicherFehler? fehler = null)
    {
        var optionen = new DbContextOptionsBuilder<TurnierverwaltungDbContext>().UseInMemoryDatabase(datenbank);
        if (fehler is not null) optionen.AddInterceptors(fehler);
        return new TurnierverwaltungDbContext(optionen.Options);
    }

    private static async Task<Aufbau> AufbauenAsync()
    {
        var datenbank = Guid.NewGuid().ToString();
        var fehler = new SpeicherFehler();
        var context = NeuerContext(datenbank, fehler);

        var verband = new Verband { Name = "UEFA", Kurzname = "UEFA" };
        var land = new Land { Name = "Deutschland", Kurzname = "GER", FifaCode = "GER", Verband = verband };
        var mannschaft = new Mannschaft { Name = "FC Test", Kurzname = "FCT", Land = land };
        var turnier = new TurnierInstanz { Name = "Test", SaisonOderJahr = "2026" };
        var runde = new TurnierRunde { TurnierInstanz = turnier, Name = "Runde 1", Rundenart = Rundenart.KoRunde, Reihenfolge = 1 };
        context.Add(mannschaft);
        context.Add(new Auslosung
        {
            Id = AUSLOSUNG_ID, Name = "Auslosung", TurnierInstanz = turnier, TurnierRunde = runde,
            Auslosungsart = Auslosungsart.Zufall,
            Lostoepfe = [new Lostopf { Id = LOSTOPF_ID, Name = "Topf 1", Reihenfolge = 1, Eintraege = [new LostopfEintrag { PlatzhalterName = "Sieger A" }] }],
            Regeln = [new AuslosungsRegel { Regelart = AuslosungsRegelArt.KeinGleichesLand, Beschreibung = "kein gleiches Land", IstAktiv = true }],
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        return new Aufbau { Datenbank = datenbank, Fehler = fehler, Context = context, Repository = new AuslosungRepository(context) };
    }

    private static async Task<Auslosung> LadenAsync(Aufbau a)
        => (await a.Repository.FindenNachIdMitDetailsAsync(AUSLOSUNG_ID))!;

    /// <summary>Speichert im selben Kontext einen anderen Schalter derselben Auslosung (hier den Namen).</summary>
    private static async Task NameSpeichernAsync(Aufbau a)
    {
        var auslosung = await LadenAsync(a);
        auslosung.Name = "Umbenannt";
        await a.Repository.AktualisierenAsync(auslosung);
    }

    private static async Task<Auslosung> NeuLadenAusDatenbankAsync(Aufbau a)
    {
        await using var neu = NeuerContext(a.Datenbank);
        return (await new AuslosungRepository(neu).FindenNachIdMitDetailsAsync(AUSLOSUNG_ID))!;
    }

    [Fact]
    public async Task K1_RegelDeaktivieren_scheitert_Regel_bleibt_in_Speicher_und_Datenbank_aktiv()
    {
        var a = await AufbauenAsync();
        var service = AuslosungDienste.Service(a.Repository);

        a.Fehler.Aktiv = true;
        await Assert.ThrowsAsync<DbUpdateException>(
            () => service.RegelDeaktivierenAsync(AUSLOSUNG_ID, AuslosungsRegelArt.KeinGleichesLand));
        a.Fehler.Aktiv = false;

        Assert.True((await LadenAsync(a)).Regeln.Single().IstAktiv);
        await NameSpeichernAsync(a);
        var db = await NeuLadenAusDatenbankAsync(a);
        Assert.Equal("Umbenannt", db.Name);
        Assert.True(db.Regeln.Single().IstAktiv);
    }

    [Fact]
    public async Task K2_RegelHinzufuegen_scheitert_Regel_fehlt_in_Speicher_und_Datenbank()
    {
        var a = await AufbauenAsync();
        var service = AuslosungDienste.Service(a.Repository);

        a.Fehler.Aktiv = true;
        await Assert.ThrowsAsync<DbUpdateException>(
            () => service.RegelHinzufuegenOderAktivierenAsync(AUSLOSUNG_ID, AuslosungsRegelArt.KeineGleicheGruppe, "keine gleiche Gruppe"));
        a.Fehler.Aktiv = false;

        Assert.Single((await LadenAsync(a)).Regeln);
        await NameSpeichernAsync(a);
        var db = await NeuLadenAusDatenbankAsync(a);
        Assert.Equal("Umbenannt", db.Name);
        Assert.Single(db.Regeln);
    }

    [Fact]
    public async Task K3_LostopfLeeren_scheitert_Eintrag_bleibt_in_Speicher_und_Datenbank()
    {
        var a = await AufbauenAsync();
        var service = AuslosungDienste.Service(a.Repository);

        a.Fehler.Aktiv = true;
        await Assert.ThrowsAsync<DbUpdateException>(() => service.LostopfLeerenAsync(AUSLOSUNG_ID, LOSTOPF_ID));
        a.Fehler.Aktiv = false;

        Assert.Single((await LadenAsync(a)).Lostoepfe.Single().Eintraege);
        await NameSpeichernAsync(a);
        var db = await NeuLadenAusDatenbankAsync(a);
        Assert.Equal("Umbenannt", db.Name);
        Assert.Single(db.Lostoepfe.Single().Eintraege);
    }

    [Fact]
    public async Task K4_Hinzufuegen_scheitert_Objekt_fehlt_nach_dem_naechsten_Speichern()
    {
        var a = await AufbauenAsync();
        var verbaende = new GenericRepository<Verband>(a.Context);

        a.Fehler.Aktiv = true;
        await Assert.ThrowsAsync<DbUpdateException>(
            () => verbaende.HinzufuegenAsync(new Verband { Name = "Gescheitert", Kurzname = "GES" }));
        a.Fehler.Aktiv = false;
        await verbaende.HinzufuegenAsync(new Verband { Name = "Zweiter", Kurzname = "ZWE" });

        await using var neu = NeuerContext(a.Datenbank);
        var namen = await neu.Set<Verband>().Select(v => v.Name).ToListAsync();
        Assert.DoesNotContain("Gescheitert", namen);
        Assert.Contains("Zweiter", namen);
    }
}
