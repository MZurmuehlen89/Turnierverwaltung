using FluentAssertions;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain;
using Fussballturnierverwaltung.Domain.Entitaeten;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Ranglisten;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Fussballturnierverwaltung.Tests.Zugaenge;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>„Angelegt“ und „geändert“ (#660): Der DbContext setzt sie beim Speichern.</summary>
public class ProtokollstempelTests
{
    private const int ANNA = 7, BEN = 8;
    private const int TURNIER = 1, GRUPPENPHASE = 2, ENDRUNDE = 3, VORBELEGT = 4;

    private readonly StellbareZeit _zeit = new();
    private readonly Anmelder _anmelder = new() { Aktuell = Benutzer.Helfer(ANNA, "Anna") };
    private readonly string _datenbank = Guid.NewGuid().ToString();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private DateTime Jetzt => _zeit.Jetzt.UtcDateTime;

    private sealed class Anmelder : IAktuellerBenutzer
    {
        public required Benutzer Aktuell { get; set; }
    }

    private TurnierverwaltungDbContext NeuerContext() => new(
        new DbContextOptionsBuilder<TurnierverwaltungDbContext>().UseInMemoryDatabase(_datenbank).Options, _anmelder, _zeit);

    /// <summary>Speichert als Anna, rückt die Uhr vor und meldet Ben an.</summary>
    private async Task<T> VonAnnaAsync<T>(T entitaet) where T : BasisEntitaet
    {
        await using var context = NeuerContext();
        context.Add(entitaet);
        await context.SaveChangesAsync(Ct);
        return entitaet;
    }

    private void JetztIstBenDran()
    {
        _zeit.Weiter(TimeSpan.FromHours(1));
        _anmelder.Aktuell = Benutzer.Helfer(BEN, "Ben") with
        {
            Turniere = new(new Dictionary<int, Benutzergruppe> { [TURNIER] = Benutzergruppe.Turnierleitung }, [])
        };
    }

    private async Task TurnierAnlegenAsync()
    {
        await using var context = NeuerContext();
        context.Add(new TurnierInstanz { Id = TURNIER, Name = "Pokal", SaisonOderJahr = "2027" });
        context.Add(new TurnierRunde { Id = GRUPPENPHASE, TurnierInstanzId = TURNIER, Name = "Gruppenphase" });
        context.Add(new TurnierRunde { Id = ENDRUNDE, TurnierInstanzId = TURNIER, Name = "Endrunde" });
        context.Add(new TurnierRunde { Id = VORBELEGT, TurnierInstanzId = TURNIER, Name = "Finale", PaarungFestVorgegeben = true });
        await context.SaveChangesAsync(Ct);
    }

    private async Task<T> LadenAsync<T>(int id) where T : class
    {
        await using var context = NeuerContext();
        return (await context.Set<T>().IgnoreQueryFilters().SingleAsync(e => EF.Property<int>(e, "Id") == id, Ct));
    }

    private void SollteAngelegtSeinVonAnna(ProtokollierteEntitaet e, DateTime am)
    {
        e.AngelegtVonNummer.Should().Be(ANNA);
        e.AngelegtAm.Should().Be(am);
    }

    // ── K1, K2, K9 ─────────────────────────────────

    private static readonly Dictionary<string, Func<ProtokollierteEntitaet>> _arten = new()
    {
        ["Mannschaft"] = () => new Mannschaft { Name = "A" },
        ["Land"] = () => new Land { Name = "A" },
        ["Verband"] = () => new Verband { Name = "A" },
        ["Regelwerk"] = () => new Regelwerk { Name = "A" },
        ["Rangliste"] = () => new Rangliste { Name = "A" },
        ["Turnier"] = () => new TurnierInstanz { Name = "A", SaisonOderJahr = "2027" },
        ["Auslosung"] = () => new Auslosung(),
        ["Spiel"] = () => new Spiel(),
        ["Ergebnis"] = () => new SpielErgebnis(),
    };

    public static TheoryData<string> Arten() => [.. _arten.Keys];

    [Theory]
    [MemberData(nameof(Arten))]
    public async Task Anlegen_UndAendern_StempeltBenutzerUndZeit(string art)
    {
        var angelegt = Jetzt;
        var entitaet = await VonAnnaAsync(_arten[art]());

        SollteAngelegtSeinVonAnna(entitaet, angelegt);
        entitaet.GeaendertVonNummer.Should().Be(ANNA);
        entitaet.GeaendertAm.Should().Be(angelegt);
        entitaet.AngelegtAm!.Value.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Fact]
    public async Task Aendern_WechseltNurGeaendert()
    {
        var angelegt = Jetzt;
        var id = (await VonAnnaAsync(new Verband { Name = "A" })).Id;
        JetztIstBenDran();

        await using (var context = NeuerContext())
        {
            (await context.Verbaende.SingleAsync(Ct)).Name = "B";
            await context.SaveChangesAsync(Ct);
        }

        var verband = await LadenAsync<Verband>(id);
        SollteAngelegtSeinVonAnna(verband, angelegt);
        verband.GeaendertVonNummer.Should().Be(BEN);
        verband.GeaendertAm.Should().Be(Jetzt);
    }

    [Fact]
    public async Task SpeichernOhneAenderung_StempeltNicht()
    {
        var angelegt = Jetzt;
        var id = (await VonAnnaAsync(new Verband { Name = "A" })).Id;
        JetztIstBenDran();

        await using (var context = NeuerContext())
        {
            context.Update(await context.Verbaende.SingleAsync(Ct));
            await context.SaveChangesAsync(Ct);
        }

        var verband = await LadenAsync<Verband>(id);
        verband.GeaendertVonNummer.Should().Be(ANNA);
        verband.GeaendertAm.Should().Be(angelegt);
    }

    [Fact]
    public async Task UpdateEinesLosgeloestenObjekts_BehaeltDieAnlage()
    {
        var angelegt = Jetzt;
        var id = (await VonAnnaAsync(new Verband { Name = "A" })).Id;
        JetztIstBenDran();

        await using (var context = NeuerContext())
        {
            context.Update(new Verband { Id = id, Name = "B" });
            await context.SaveChangesAsync(Ct);
        }

        SollteAngelegtSeinVonAnna(await LadenAsync<Verband>(id), angelegt);
    }

    // ── K3: Teile der Turnierdefinition ────────────

    private static readonly Dictionary<string, Func<TurnierverwaltungDbContext, Task>> _definition = new()
    {
        ["Turnierkopf"] = async c => (await c.TurnierInstanzen.SingleAsync(Ct)).Name = "Neu",
        ["Runde ändern"] = async c => (await c.TurnierRunden.SingleAsync(r => r.Id == ENDRUNDE, Ct)).Name = "Neu",
        ["Runde löschen"] = async c => c.Remove(await c.TurnierRunden.SingleAsync(r => r.Id == ENDRUNDE, Ct)),
        ["Übergangsregel"] = c => Dazu(c, new Uebergangsregel { QuellRundeId = GRUPPENPHASE, ZielRundeId = ENDRUNDE }),
        ["Tabellenbereich"] = c => Dazu(c, new TabellenBereich { TurnierRundeId = GRUPPENPHASE, Bezeichnung = "A" }),
        ["Verbandsquote"] = c => Dazu(c, new VerbandsQuote { TurnierInstanzId = TURNIER, VerbandId = 1 }),
        ["Landesquote"] = c => Dazu(c, new LandesQuote { TurnierInstanzId = TURNIER, LandId = 1 }),
        ["Gastgeber"] = c => Dazu(c, new TurnierGastgeber { TurnierInstanzId = TURNIER, MannschaftId = 1 }),
        ["Titelverteidiger"] = c => Dazu(c, new TurnierTitelverteidiger { TurnierInstanzId = TURNIER, MannschaftId = 1 }),
        ["Turnierteam"] = c => Dazu(c, new Turnierzuordnung { TurnierInstanzId = TURNIER, BenutzerkontoId = 1 }),
        ["Vorbelegung"] = c => Dazu(c, new Auslosung { TurnierInstanzId = TURNIER, TurnierRundeId = VORBELEGT }),
        ["Paarung der Vorbelegung"] = async c =>
        {
            var auslosung = new Auslosung { TurnierInstanzId = TURNIER, TurnierRundeId = VORBELEGT };
            auslosung.Ergebnisse.Add(new AuslosungsErgebnis { PaarungsNummer = 1 });
            await Dazu(c, auslosung);
        },
    };

    public static TheoryData<string> Definition() => [.. _definition.Keys];

    private static Task Dazu(TurnierverwaltungDbContext context, object entitaet)
    {
        context.Add(entitaet);
        return Task.CompletedTask;
    }

    [Theory]
    [MemberData(nameof(Definition))]
    public async Task TeilDerDefinition_GiltAlsAenderungDesTurniers(string teil)
    {
        var angelegt = Jetzt;
        await TurnierAnlegenAsync();
        JetztIstBenDran();

        await using (var context = NeuerContext())
        {
            await _definition[teil](context);
            await context.SaveChangesAsync(Ct);
        }

        var turnier = await LadenAsync<TurnierInstanz>(TURNIER);
        SollteAngelegtSeinVonAnna(turnier, angelegt);
        turnier.GeaendertVonNummer.Should().Be(BEN);
        turnier.GeaendertAm.Should().Be(Jetzt);
    }

    private static readonly Dictionary<string, Func<TurnierverwaltungDbContext, Task>> _durchfuehrung = new()
    {
        ["Spiel"] = c => Dazu(c, new Spiel { TurnierInstanzId = TURNIER, TurnierRundeId = GRUPPENPHASE }),
        ["Auslosung"] = c => Dazu(c, new Auslosung { TurnierInstanzId = TURNIER, TurnierRundeId = GRUPPENPHASE }),
        ["Zufallswert der Teamstärken"] = async c => (await c.TurnierInstanzen.SingleAsync(Ct)).StaerkeSeed = 4711,
    };

    public static TheoryData<string> Durchfuehrung() => [.. _durchfuehrung.Keys];

    [Theory]
    [MemberData(nameof(Durchfuehrung))]
    public async Task Durchfuehrung_AendertDasTurnierNicht(string teil)
    {
        var angelegt = Jetzt;
        await TurnierAnlegenAsync();
        JetztIstBenDran();

        await using (var context = NeuerContext())
        {
            await _durchfuehrung[teil](context);
            await context.SaveChangesAsync(Ct);
        }

        (await LadenAsync<TurnierInstanz>(TURNIER)).GeaendertAm.Should().Be(angelegt);
    }

    [Fact]
    public async Task TeileVonRegelwerkUndRangliste_AendernDenHauptdatensatz()
    {
        var regelwerk = await VonAnnaAsync(new Regelwerk { Name = "A" });
        var rangliste = await VonAnnaAsync(new Rangliste { Name = "A" });
        JetztIstBenDran();

        await using (var context = NeuerContext())
        {
            context.Add(new PunkteRegel { RegelwerkId = regelwerk.Id });
            context.Add(new RanglistenEintrag { RanglisteId = rangliste.Id, MannschaftId = 1, Rang = 1 });
            await context.SaveChangesAsync(Ct);
        }

        (await LadenAsync<Regelwerk>(regelwerk.Id)).GeaendertVonNummer.Should().Be(BEN);
        (await LadenAsync<Rangliste>(rangliste.Id)).GeaendertVonNummer.Should().Be(BEN);
    }

    // ── K4: Spiel und Ergebnis getrennt ────────────

    [Fact]
    public async Task SpielUndErgebnis_WerdenGetrenntGestempelt()
    {
        var angelegt = Jetzt;
        var spiel = await VonAnnaAsync(new Spiel { TurnierInstanzId = TURNIER, Ergebnis = new SpielErgebnis() });
        JetztIstBenDran();

        await using (var context = NeuerContext())
        {
            (await context.Spiele.SingleAsync(Ct)).HeimPlatzhalterName = "Sieger";
            await context.SaveChangesAsync(Ct);
        }

        (await LadenAsync<Spiel>(spiel.Id)).GeaendertVonNummer.Should().Be(BEN);
        (await LadenAsync<SpielErgebnis>(spiel.Ergebnis!.Id)).GeaendertAm.Should().Be(angelegt);
    }

    [Fact]
    public async Task NeuesEreignis_AendertDasErgebnis_AuchWennEsNichtGeladenIst()
    {
        var spiel = await VonAnnaAsync(new Spiel { TurnierInstanzId = TURNIER, Ergebnis = new SpielErgebnis() });
        JetztIstBenDran();

        await using (var context = NeuerContext())
        {
            context.Add(new SpielEreignis { SpielId = spiel.Id });
            await context.SaveChangesAsync(Ct);
        }

        (await LadenAsync<SpielErgebnis>(spiel.Ergebnis!.Id)).GeaendertVonNummer.Should().Be(BEN);
    }

    // ── K6, K7, K8 ─────────────────────────────────

    [Fact]
    public async Task DieAppSelbst_DatiertNurWasSieAnlegt()
    {
        var alt = await VonAnnaAsync(new Verband { Name = "Alt" });
        var angelegt = Jetzt;
        _zeit.Weiter(TimeSpan.FromHours(1));
        _anmelder.Aktuell = Benutzer.Server;

        await using (var context = NeuerContext())
        {
            (await context.Verbaende.SingleAsync(Ct)).Name = "Nachgezogen";
            context.Add(new Verband { Name = "Neu" });
            await context.SaveChangesAsync(Ct);
        }

        await using var pruefen = NeuerContext();
        var neu = await pruefen.Verbaende.SingleAsync(v => v.Name == "Neu", Ct);
        neu.AngelegtAm.Should().Be(Jetzt);
        neu.AngelegtVonNummer.Should().BeNull();
        neu.GeaendertAm.Should().BeNull();
        (await LadenAsync<Verband>(alt.Id)).GeaendertAm.Should().Be(angelegt);
    }

    [Fact]
    public async Task MitgebrachteAngaben_WerdenBeimAnlegenErsetzt()
    {
        var kopie = await VonAnnaAsync(new Regelwerk
        {
            Name = "Kopie", AngelegtAm = DateTime.UnixEpoch, AngelegtVonNummer = 99,
            GeaendertAm = DateTime.UnixEpoch, GeaendertVonNummer = 99
        });

        SollteAngelegtSeinVonAnna(kopie, Jetzt);
        kopie.GeaendertVonNummer.Should().Be(ANNA);
    }

    [Fact]
    public async Task DerHost_HatDieNummerDesAdministrators()
    {
        _anmelder.Aktuell = Benutzer.Administrator;

        var verband = await VonAnnaAsync(new Verband { Name = "A" });

        verband.AngelegtVonNummer.Should().Be(ProtokollierteEntitaet.ADMINISTRATOR_NUMMER);
    }

    // ── K10 ────────────────────────────────────────

    [Fact]
    public async Task GescheitertesSpeichern_LaesstDieAngabenStehen()
    {
        var angelegt = Jetzt;
        await VonAnnaAsync(new Verband { Name = "A" });
        JetztIstBenDran();
        await using var context = NeuerContext();
        var verband = await context.Verbaende.SingleAsync(Ct);
        verband.Name = "B";
        // Erst die Datenbank lehnt den fehlenden Namen ab, da ist schon gestempelt.
        context.Add(new Verband { Name = null! });

        await new GenericRepository<Verband>(context).Invoking(r => r.AktualisierenAsync(verband, Ct))
            .Should().ThrowAsync<DbUpdateException>();

        verband.GeaendertVonNummer.Should().Be(ANNA);
        verband.GeaendertAm.Should().Be(angelegt);
    }
}
