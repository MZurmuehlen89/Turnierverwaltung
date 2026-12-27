using FluentAssertions;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Application.Tabelle;
using Fussballturnierverwaltung.Application.Turnierbaum;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Fussballturnierverwaltung.Tests.Spielplan;
using Fussballturnierverwaltung.Web.Sitzung;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fussballturnierverwaltung.Tests.Turnierbaum;

public class TurnierBaumServiceTests
{
    // ── Hilfsmethoden ─────────────────────────────────────────────────────

    private static TurnierverwaltungDbContext NeuerContext() =>
        new(new DbContextOptionsBuilder<TurnierverwaltungDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private static (TurnierBaumService Baum, SpielplanService Spielplan) ServiceFuer(
        TurnierverwaltungDbContext ctx, IAktuellerBenutzer? benutzer = null)
    {
        var spielRepo = new SpielRepository(ctx);
        var baumRepo = new TurnierBaumRepository(ctx);
        var dienste = new SpielplanDienste(ctx);
        var instanzRepo = new TurnierInstanzRepository(ctx);
        var baumService = new TurnierBaumService(
            baumRepo, instanzRepo, spielRepo, dienste.Quellverknuepfung, benutzer ?? new HostBenutzer(),
            NullLogger<TurnierBaumService>.Instance);
        return (baumService, dienste.Spielplan);
    }

    /// <summary>Legt Regelwerk, TurnierInstanz, 16 Mannschaften sowie Achtelfinale (8 Spiele, alle mit
    /// echten Mannschaften) und Viertelfinale (Runde ohne Spiele, Aufgabe der einzelnen Tests) an.</summary>
    private static void AchtelfinaleUndViertelfinaleAnlegen(
        TurnierverwaltungDbContext ctx, out int afRundeId, out int vfRundeId)
    {
        ctx.Verbaende.Add(new Verband { Id = 1, Name = "Verband", Kurzname = "V" });
        ctx.Laender.Add(new Land { Id = 1, Name = "Land", Kurzname = "L", FifaCode = "LAN", VerbandId = 1 });
        ctx.Regelwerke.Add(new Regelwerk { Id = 1, Name = "Standard" });
        ctx.Entscheidungsverfahren.Add(new EntscheidungsVerfahren
            { Id = 1, RegelwerkId = 1, Reihenfolge = 1, VerfahrenArt = VerfahrenArt.Elfmeterschiessen });
        ctx.TurnierInstanzen.Add(new TurnierInstanz { Id = 1, Name = "Test-Turnier", SaisonOderJahr = "2026" });

        var af = new TurnierRunde
        {
            Id = 1, TurnierInstanzId = 1, Name = "Achtelfinale", Reihenfolge = 1,
            Rundenart = Rundenart.KoRunde, EingangsMannschaftsanzahl = 16, AusgangsMannschaftsanzahl = 8,
            RegelwerkId = 1
        };
        var vf = new TurnierRunde
        {
            Id = 2, TurnierInstanzId = 1, Name = "Viertelfinale", Reihenfolge = 2,
            Rundenart = Rundenart.KoRunde, EingangsMannschaftsanzahl = 8, AusgangsMannschaftsanzahl = 4,
            RegelwerkId = 1
        };
        ctx.TurnierRunden.AddRange(af, vf);

        for (int i = 1; i <= 16; i++)
            ctx.Mannschaften.Add(new Mannschaft { Id = i, Name = $"Team {i}", Kurzname = $"T{i}", LandId = 1 });

        for (int i = 1; i <= 8; i++)
        {
            ctx.Spiele.Add(new Spiel
            {
                Id = i, TurnierInstanzId = 1, TurnierRundeId = af.Id, Spielnummer = i,
                HeimMannschaftId = i * 2 - 1, AuswaertsMannschaftId = i * 2,
                Status = SpielStatus.Geplant
            });
        }

        ctx.SaveChanges();
        afRundeId = af.Id;
        vfRundeId = vf.Id;
    }

    // ── Regressionstest für den gemeldeten #241-Bug ────────────────────────

    [Fact]
    public async Task GenerierenAsync_VerknuepftAlleReferenziertenSlots_BeiGemischterEbeneMitDirekteinstieg()
    {
        await using var ctx = NeuerContext();
        AchtelfinaleUndViertelfinaleAnlegen(ctx, out _, out int vfRundeId);

        // 3 der 4 Viertelfinale-Spiele beziehen sich per Platzhalter auf konkrete Achtelfinale-Spiele
        // (6 von 8 AF-Spielen referenziert), das vierte ist ein Direkteinstieg (2 real bekannte Teams,
        // keine AF-Quelle) — reproduziert den gemeldeten Bug: eine gemischte Ebene aus K.o.-Siegern und
        // Direkteinstiegen, bei der vorher (TurnierBaumService.VerkuepfenPerPlatzhalter, "anyLinked" pro
        // gesamten Übergang statt pro Slot) nur ein Bruchteil der Kind-Ebene verknüpft wurde.
        ctx.Spiele.AddRange(
            new Spiel { Id = 101, TurnierInstanzId = 1, TurnierRundeId = vfRundeId, Spielnummer = 101,
                HeimPlatzhalterName = "Sieger AF 1", AuswaertsPlatzhalterName = "Sieger AF 2", Status = SpielStatus.Geplant },
            new Spiel { Id = 102, TurnierInstanzId = 1, TurnierRundeId = vfRundeId, Spielnummer = 102,
                HeimPlatzhalterName = "Sieger AF 3", AuswaertsPlatzhalterName = "Sieger AF 4", Status = SpielStatus.Geplant },
            new Spiel { Id = 103, TurnierInstanzId = 1, TurnierRundeId = vfRundeId, Spielnummer = 103,
                HeimPlatzhalterName = "Sieger AF 5", AuswaertsPlatzhalterName = "Sieger AF 6", Status = SpielStatus.Geplant },
            new Spiel { Id = 104, TurnierInstanzId = 1, TurnierRundeId = vfRundeId, Spielnummer = 104,
                HeimMannschaftId = 15, AuswaertsMannschaftId = 16, Status = SpielStatus.Geplant });
        ctx.SaveChanges();

        var (baumService, _) = ServiceFuer(ctx);

        await baumService.GenerierenAsync(1);
        var geladen = await baumService.AbrufenAsync(1);

        geladen.Should().NotBeNull();
        var afKnoten = geladen.Knoten.Where(k => k.Runde == 1).OrderBy(k => k.Spiel!.Spielnummer).ToList();
        var vfKnoten = geladen.Knoten.Where(k => k.Runde == 2).OrderBy(k => k.Spiel!.Spielnummer).ToList();

        afKnoten.Should().HaveCount(8);
        vfKnoten.Should().HaveCount(4);

        // Alle 6 referenzierten AF-Spiele (1-6) müssen verknüpft sein — nicht nur ein Teil davon.
        for (int i = 0; i < 6; i++)
            afKnoten[i].ElternKnotenId.Should().NotBeNull($"AF-Spiel {i + 1} wird per Platzhalter referenziert");

        // Die beiden nicht referenzierten AF-Spiele (7, 8) bleiben korrekt unverknüpft.
        afKnoten[6].ElternKnotenId.Should().BeNull();
        afKnoten[7].ElternKnotenId.Should().BeNull();

        // Sieger-Seite (Heim-Platzhalter) → linkes Kind, Auswärts-Platzhalter → rechtes Kind.
        vfKnoten[0].LinkerKindKnotenId.Should().Be(afKnoten[0].Id);
        vfKnoten[0].RechterKindKnotenId.Should().Be(afKnoten[1].Id);
        vfKnoten[1].LinkerKindKnotenId.Should().Be(afKnoten[2].Id);
        vfKnoten[1].RechterKindKnotenId.Should().Be(afKnoten[3].Id);
        vfKnoten[2].LinkerKindKnotenId.Should().Be(afKnoten[4].Id);
        vfKnoten[2].RechterKindKnotenId.Should().Be(afKnoten[5].Id);

        // Der Direkteinstieg (Spiel 104) hat korrekt keine Kind-Verknüpfung.
        vfKnoten[3].LinkerKindKnotenId.Should().BeNull();
        vfKnoten[3].RechterKindKnotenId.Should().BeNull();
    }

    [Fact]
    public async Task GenerierenAsync_NutztSequentiellenFallback_WennKeineQuellIdsVorhanden()
    {
        await using var ctx = NeuerContext();
        AchtelfinaleUndViertelfinaleAnlegen(ctx, out _, out int vfRundeId);

        // Alt-Daten-Szenario: Viertelfinale-Spiele ohne jegliche Platzhalter-Historie (z.B. Turnier vor
        // der #241-Migration), alle Slots bereits mit realen Teams befüllt.
        for (int i = 1; i <= 4; i++)
        {
            ctx.Spiele.Add(new Spiel
            {
                Id = 100 + i, TurnierInstanzId = 1, TurnierRundeId = vfRundeId, Spielnummer = 100 + i,
                HeimMannschaftId = i * 2 - 1, AuswaertsMannschaftId = i * 2, Status = SpielStatus.Geplant
            });
        }
        ctx.SaveChanges();

        var (baumService, _) = ServiceFuer(ctx);

        await baumService.GenerierenAsync(1);
        var geladen = await baumService.AbrufenAsync(1);

        var afKnoten = geladen!.Knoten.Where(k => k.Runde == 1).OrderBy(k => k.Spiel!.Spielnummer).ToList();
        var vfKnoten = geladen.Knoten.Where(k => k.Runde == 2).OrderBy(k => k.Spiel!.Spielnummer).ToList();

        // Sequentieller Fallback: VF-Spiel j verknüpft mit AF-Spielen 2j und 2j+1.
        vfKnoten[0].LinkerKindKnotenId.Should().Be(afKnoten[0].Id);
        vfKnoten[0].RechterKindKnotenId.Should().Be(afKnoten[1].Id);
        vfKnoten[3].LinkerKindKnotenId.Should().Be(afKnoten[6].Id);
        vfKnoten[3].RechterKindKnotenId.Should().Be(afKnoten[7].Id);
    }

    [Fact]
    public async Task NachDemGenerieren_LoestDieAufloesungDenSiegerUeberDieIdVerknuepfungAuf()
    {
        await using var ctx = NeuerContext();
        AchtelfinaleUndViertelfinaleAnlegen(ctx, out _, out int vfRundeId);

        ctx.Spiele.Add(new Spiel
        {
            Id = 101, TurnierInstanzId = 1, TurnierRundeId = vfRundeId, Spielnummer = 101,
            HeimPlatzhalterName = "Sieger AF 1", AuswaertsPlatzhalterName = "Sieger AF 2", Status = SpielStatus.Geplant
        });
        ctx.SaveChanges();

        var dienste = new SpielplanDienste(ctx);
        var baumService = new TurnierBaumService(new TurnierBaumRepository(ctx), new TurnierInstanzRepository(ctx),
            new SpielRepository(ctx), dienste.Quellverknuepfung, new HostBenutzer(),
            NullLogger<TurnierBaumService>.Instance);
        await baumService.GenerierenAsync(1);

        // AF-Spiel 1 (Team 1 vs Team 2) entscheiden: Team 1 gewinnt.
        var afSpiel1 = ctx.Spiele.First(s => s.Id == 1);
        afSpiel1.Status = SpielStatus.Abgeschlossen;
        ctx.SpielErgebnisse.Add(new SpielErgebnis
        {
            Id = 1, SpielId = 1, HeimToreRegulaer = 2, AuswaertsToreRegulaer = 0,
            EntscheidungArt = EntscheidungArt.RegulaereSpielzeit, SiegerMannschaftId = 1
        });
        ctx.SaveChanges();

        // Die Auflösung läuft in der App nach jedem Ergebnis (SpielErgebnisService); die ID-Verknüpfung, die sie
        // braucht, hat GenerierenAsync aus den Platzhaltertexten nachgezogen.
        int fortgeschrieben = await dienste.Aufloesung.AlleRundenAufloesenAsync(1);

        fortgeschrieben.Should().BeGreaterThan(0);
        ctx.Spiele.First(s => s.Id == 101).HeimMannschaftId.Should().Be(1, "Sieger AF 1 = Team 1");
    }

    // ── Nur-Lesen (#658) ──────────────────────────────────────────────────

    [Fact]
    public async Task NachSpielplanAenderung_WerNurLesenDarf_LaesstDenVeraltetenBaumStehen()
    {
        await using var ctx = NeuerContext();
        AchtelfinaleUndViertelfinaleAnlegen(ctx, out _, out _);
        var helfer = new SitzungsBenutzer();
        helfer.Setzen(Benutzer.Helfer(1, "Feld 1 – Anna"));

        await ServiceFuer(ctx, helfer).Baum.NachSpielplanAenderungAktualisierenAsync(1);
        ctx.TurnierBaeume.Should().BeEmpty("schon das Öffnen des Spielplans kommt hier vorbei");

        await ServiceFuer(ctx).Baum.NachSpielplanAenderungAktualisierenAsync(1);
        ctx.TurnierBaeume.Should().ContainSingle("der Administrator zieht ihn nach");
    }

    // ── Hin-/Rückspiel (Issue #340) ───────────────────────────────────────

    [Fact]
    public async Task GenerierenAsync_VerknuepftHinspielKnoten_WennQuellIdAufRueckspielZeigt()
    {
        await using var ctx = NeuerContext();
        AchtelfinaleUndViertelfinaleAnlegen(ctx, out int afRundeId, out int vfRundeId);
        ctx.TurnierRunden.Find(afRundeId)!.MitRueckspiel = true;

        // Rückspiele zu den 8 AF-Hinspielen (Spielnummern nach den Hinspielen, wie seit #346 generiert).
        for (int i = 1; i <= 8; i++)
        {
            ctx.Spiele.Add(new Spiel
            {
                Id = 10 + i, TurnierInstanzId = 1, TurnierRundeId = afRundeId, Spielnummer = 8 + i,
                HeimMannschaftId = i * 2, AuswaertsMannschaftId = i * 2 - 1,
                IstRueckspiel = true, HinspielId = i, Status = SpielStatus.Geplant
            });
        }
        // Seit #346 zeigen die Quell-IDs auf das Rückspiel, das den Gesamtsieger trägt.
        ctx.Spiele.Add(new Spiel
        {
            Id = 101, TurnierInstanzId = 1, TurnierRundeId = vfRundeId, Spielnummer = 101,
            HeimPlatzhalterName = "Sieger AF 1", AuswaertsPlatzhalterName = "Sieger AF 2",
            HeimQuellSpielId = 11, HeimQuellErgebnis = SpielQuellErgebnisTyp.Sieger,
            AuswaertsQuellSpielId = 12, AuswaertsQuellErgebnis = SpielQuellErgebnisTyp.Sieger,
            Status = SpielStatus.Geplant
        });
        ctx.SaveChanges();

        var (baumService, _) = ServiceFuer(ctx);
        await baumService.GenerierenAsync(1);
        var geladen = await baumService.AbrufenAsync(1);

        var afKnoten = geladen!.Knoten.Where(k => k.Runde == 1).OrderBy(k => k.Spiel!.Spielnummer).ToList();
        var vfKnoten = geladen.Knoten.Single(k => k.Runde == 2);

        afKnoten.Should().HaveCount(8, "ein Knoten je Paarung (Hinspiel)");
        vfKnoten.LinkerKindKnotenId.Should().Be(afKnoten[0].Id);
        vfKnoten.RechterKindKnotenId.Should().Be(afKnoten[1].Id);
        afKnoten[0].ElternKnotenId.Should().Be(vfKnoten.Id);
    }

    [Fact]
    public async Task BracketLadenAsync_LiefertRueckspielJeHinspielKnoten()
    {
        await using var ctx = NeuerContext();
        AchtelfinaleUndViertelfinaleAnlegen(ctx, out int afRundeId, out _);
        ctx.TurnierRunden.Find(afRundeId)!.MitRueckspiel = true;
        ctx.Spiele.Add(new Spiel
        {
            Id = 11, TurnierInstanzId = 1, TurnierRundeId = afRundeId, Spielnummer = 9,
            HeimMannschaftId = 2, AuswaertsMannschaftId = 1,
            IstRueckspiel = true, HinspielId = 1, Status = SpielStatus.Geplant
        });
        ctx.SaveChanges();

        var (baumService, _) = ServiceFuer(ctx);
        await baumService.GenerierenAsync(1);
        var runden = await new BracketLeser(
            new TurnierBaumRepository(ctx), new TurnierInstanzRepository(ctx), new SpielRepository(ctx))
            .BracketLadenAsync(1);

        var af = runden.First();
        af.RueckspielJeHinspielId.Should().ContainKey(1);
        af.RueckspielJeHinspielId[1].Id.Should().Be(11);
        af.RueckspielJeHinspielId.Should().NotContainKey(2, "Paarung 2 hat (hier) kein Rückspiel");
    }

    // ── Issue #385: Spiel um Platz 3 zwischen Halbfinale und Finale ─────────

    /// <summary>Halbfinale (Spiele 1/2, echte Mannschaften) → Spiel um Platz 3 (Spiel 3, Verlierer) → Finale
    /// (Spiel 4, Sieger) — Reihenfolge wie in allen Seed-Vorlagen mit Spiel um Platz 3.</summary>
    private static void HalbfinalePlatzDreiFinaleAnlegen(TurnierverwaltungDbContext ctx)
    {
        ctx.Verbaende.Add(new Verband { Id = 1, Name = "Verband", Kurzname = "V" });
        ctx.Laender.Add(new Land { Id = 1, Name = "Land", Kurzname = "L", FifaCode = "LAN", VerbandId = 1 });
        ctx.Regelwerke.Add(new Regelwerk { Id = 1, Name = "Standard" });
        ctx.TurnierInstanzen.Add(new TurnierInstanz { Id = 1, Name = "Test-Turnier", SaisonOderJahr = "2026" });
        ctx.TurnierRunden.AddRange(
            new TurnierRunde { Id = 1, TurnierInstanzId = 1, Name = "Halbfinale", Reihenfolge = 1,
                Rundenart = Rundenart.KoRunde, EingangsMannschaftsanzahl = 4, AusgangsMannschaftsanzahl = 2, RegelwerkId = 1 },
            new TurnierRunde { Id = 2, TurnierInstanzId = 1, Name = "Spiel um Platz 3", Reihenfolge = 2,
                Rundenart = Rundenart.SpielUmPlatzDrei, EingangsMannschaftsanzahl = 2, AusgangsMannschaftsanzahl = 1, RegelwerkId = 1 },
            new TurnierRunde { Id = 3, TurnierInstanzId = 1, Name = "Finale", Reihenfolge = 3,
                Rundenart = Rundenart.Finale, EingangsMannschaftsanzahl = 2, AusgangsMannschaftsanzahl = 1, RegelwerkId = 1 });
        for (int i = 1; i <= 4; i++)
            ctx.Mannschaften.Add(new Mannschaft { Id = i, Name = $"Team {i}", Kurzname = $"T{i}", LandId = 1 });
        ctx.Spiele.AddRange(
            new Spiel { Id = 1, TurnierInstanzId = 1, TurnierRundeId = 1, Spielnummer = 1,
                HeimMannschaftId = 1, AuswaertsMannschaftId = 2, Status = SpielStatus.Geplant },
            new Spiel { Id = 2, TurnierInstanzId = 1, TurnierRundeId = 1, Spielnummer = 2,
                HeimMannschaftId = 3, AuswaertsMannschaftId = 4, Status = SpielStatus.Geplant },
            new Spiel { Id = 3, TurnierInstanzId = 1, TurnierRundeId = 2, Spielnummer = 3,
                HeimPlatzhalterName = "Verlierer Halbfinale 1", AuswaertsPlatzhalterName = "Verlierer Halbfinale 2", Status = SpielStatus.Geplant },
            new Spiel { Id = 4, TurnierInstanzId = 1, TurnierRundeId = 3, Spielnummer = 4,
                HeimPlatzhalterName = "Sieger Halbfinale 1", AuswaertsPlatzhalterName = "Sieger Halbfinale 2", Status = SpielStatus.Geplant });
        ctx.SaveChanges();
    }

    [Fact]
    public async Task GenerierenAsync_VerknuepftFinaleMitHalbfinale_UeberSpielUmPlatzDreiHinweg()
    {
        await using var ctx = NeuerContext();
        HalbfinalePlatzDreiFinaleAnlegen(ctx);
        var (baumService, _) = ServiceFuer(ctx);

        await baumService.GenerierenAsync(1);
        var baum = await baumService.AbrufenAsync(1);

        var hf = baum!.Knoten.Where(k => k.Runde == 1).OrderBy(k => k.SpielId).ToList();
        var p3 = baum.Knoten.Single(k => k.Runde == 2);
        var finale = baum.Knoten.Single(k => k.Runde == 3);

        finale.LinkerKindKnotenId.Should().Be(hf[0].Id);
        finale.RechterKindKnotenId.Should().Be(hf[1].Id);
        hf.Should().OnlyContain(k => k.ElternKnotenId == finale.Id);
        p3.LinkerKindKnotenId.Should().BeNull("das Spiel um Platz 3 gehört nicht zur Baumkette");
        p3.RechterKindKnotenId.Should().BeNull();
        baum.WurzelKnotenId.Should().Be(finale.Id);
    }

    [Fact]
    public async Task RundenSpielplanLoeschen_LoestNurDieKnotenDerRundeVonIhrenSpielen()
    {
        await using var ctx = NeuerContext();
        HalbfinalePlatzDreiFinaleAnlegen(ctx);
        var (baumService, spielplan) = ServiceFuer(ctx);
        await baumService.GenerierenAsync(1);
        // Wie in der App sind die Knoten beim Löschen nicht geladen — geladene Knoten würde EF selbst nullen
        ctx.ChangeTracker.Clear();

        await spielplan.RundenSpielplanOhneKaskadeLoeschenAsync(1);

        var knoten = await ctx.TurnierBaumKnotenMenge.ToListAsync();
        knoten.Where(k => k.Runde == 1).Should().HaveCount(2).And.OnlyContain(k => k.SpielId == null);
        knoten.Single(k => k.Runde == 2).SpielId.Should().Be(3);
        knoten.Single(k => k.Runde == 3).SpielId.Should().Be(4);
        ctx.Spiele.Select(s => s.Id).Should().BeEquivalentTo([3, 4]);
    }

    /// <summary>AK1 (#567): Halbfinale → Spiel um Platz 3 → Finale, auch wenn das Spiel um Platz 3 per Reihenfolge
    /// erst nach dem Finale kommt.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BracketLadenAsync_StelltSpielUmPlatzDreiZwischenHalbfinaleUndFinale(bool platzDreiNachDemFinale)
    {
        await using var ctx = NeuerContext();
        HalbfinalePlatzDreiFinaleAnlegen(ctx);
        if (platzDreiNachDemFinale)
        {
            ctx.TurnierRunden.Single(r => r.Id == 2).Reihenfolge = 3;
            ctx.TurnierRunden.Single(r => r.Id == 3).Reihenfolge = 2;
            ctx.SaveChanges();
        }
        var (baumService, _) = ServiceFuer(ctx);

        await baumService.GenerierenAsync(1);
        var runden = await new BracketLeser(
            new TurnierBaumRepository(ctx), new TurnierInstanzRepository(ctx), new SpielRepository(ctx))
            .BracketLadenAsync(1);

        runden.Select(r => r.RundenName).Should().Equal("Halbfinale", "Spiel um Platz 3", "Finale");
        runden.Select(r => r.IstSpielUmPlatzDrei).Should().Equal(false, true, false);
    }

    /// <summary>AK1 (#567) vor der Auslosung von Platz 3 und Finale: Deren Ebenen bestehen nur aus Platzhalter-Knoten
    /// ohne Spiel — die Runde ergibt sich dann aus der Ebenennummer. Vorher hieß Platz 3 nach seiner Spielzahl
    /// „Finale“ und galt nicht als Spiel um Platz 3 (GUI-Test des Issues).</summary>
    [Fact]
    public async Task BracketLadenAsync_ErkenntPlatzhalterEbenenAnIhrerRunde()
    {
        await using var ctx = NeuerContext();
        HalbfinalePlatzDreiFinaleAnlegen(ctx);
        ctx.Spiele.RemoveRange(ctx.Spiele.Where(s => s.Id == 3 || s.Id == 4));
        ctx.SaveChanges();
        var (baumService, _) = ServiceFuer(ctx);

        await baumService.GenerierenAsync(1);
        var runden = await new BracketLeser(
            new TurnierBaumRepository(ctx), new TurnierInstanzRepository(ctx), new SpielRepository(ctx))
            .BracketLadenAsync(1);

        runden.Skip(1).SelectMany(r => r.Knoten).Should().OnlyContain(k => k.SpielId == null);
        runden.Select(r => r.RundenName).Should().Equal("Halbfinale", "Spiel um Platz 3", "Finale");
        runden.Select(r => r.IstSpielUmPlatzDrei).Should().Equal(false, true, false);
    }

    [Fact]
    public async Task BracketLadenAsync_PlatzhalterEbenenOhneRunde_WennDieRundenNichtMehrZumBaumPassen()
    {
        // Nach dem Erzeugen kommt eine K.-o.-Runde dazu, ohne dass der Baum neu entsteht — die Ebenennummern zeigen
        // dann auf die falschen Runden und werden nicht benutzt.
        await using var ctx = NeuerContext();
        HalbfinalePlatzDreiFinaleAnlegen(ctx);
        ctx.Spiele.RemoveRange(ctx.Spiele.Where(s => s.Id == 3 || s.Id == 4));
        ctx.SaveChanges();
        var (baumService, _) = ServiceFuer(ctx);
        await baumService.GenerierenAsync(1);
        ctx.TurnierRunden.Add(new TurnierRunde { Id = 4, TurnierInstanzId = 1, Name = "Viertelfinale", Reihenfolge = 0,
            Rundenart = Rundenart.KoRunde, EingangsMannschaftsanzahl = 8, AusgangsMannschaftsanzahl = 4, RegelwerkId = 1 });
        ctx.SaveChanges();

        var runden = await new BracketLeser(
            new TurnierBaumRepository(ctx), new TurnierInstanzRepository(ctx), new SpielRepository(ctx))
            .BracketLadenAsync(1);

        runden.Select(r => r.RundenName).Should().Equal("Halbfinale", null, null);
        runden.Should().OnlyContain(r => !r.IstSpielUmPlatzDrei);
    }

    // ── Issue #390: unveränderter Baum bleibt stehen ──────────────────────

    [Fact]
    public async Task GenerierenAsync_LaesstDenBaumStehen_WennNurEinErgebnisDazukommt()
    {
        await using var ctx = NeuerContext();
        HalbfinalePlatzDreiFinaleAnlegen(ctx);
        var (baumService, _) = ServiceFuer(ctx);
        await baumService.GenerierenAsync(1);
        var vorher = ctx.TurnierBaumKnotenMenge.Select(k => k.Id).OrderBy(id => id).ToList();
        int baumIdVorher = ctx.TurnierBaeume.Single().Id;

        ctx.Spiele.First(s => s.Id == 1).Status = SpielStatus.Abgeschlossen;
        ctx.SpielErgebnisse.Add(new SpielErgebnis
        {
            Id = 1, SpielId = 1, HeimToreRegulaer = 1, AuswaertsToreRegulaer = 0,
            EntscheidungArt = EntscheidungArt.RegulaereSpielzeit, SiegerMannschaftId = 1
        });
        ctx.SaveChanges();
        await baumService.GenerierenAsync(1);

        ctx.TurnierBaeume.Single().Id.Should().Be(baumIdVorher);
        ctx.TurnierBaumKnotenMenge.Select(k => k.Id).OrderBy(id => id).Should().Equal(vorher);
    }

    [Fact]
    public async Task GenerierenAsync_LaesstDenBaumStehen_AuchMitPlatzhalterKnoten()
    {
        await using var ctx = NeuerContext();
        AchtelfinaleUndViertelfinaleAnlegen(ctx, out _, out _);
        var (baumService, _) = ServiceFuer(ctx);
        await baumService.GenerierenAsync(1);
        var vorher = ctx.TurnierBaumKnotenMenge.Select(k => k.Id).OrderBy(id => id).ToList();

        await baumService.GenerierenAsync(1);

        vorher.Should().HaveCount(12, "8 Achtelfinal-Knoten und 4 Platzhalter für das Viertelfinale");
        ctx.TurnierBaumKnotenMenge.Select(k => k.Id).OrderBy(id => id).Should().Equal(vorher);
    }

    [Fact]
    public async Task GenerierenAsync_BautDenBaumNeu_WennEineRundeIhreSpieleBekommt()
    {
        await using var ctx = NeuerContext();
        AchtelfinaleUndViertelfinaleAnlegen(ctx, out _, out int vfRundeId);
        var (baumService, _) = ServiceFuer(ctx);
        await baumService.GenerierenAsync(1);

        for (int i = 1; i <= 4; i++)
        {
            ctx.Spiele.Add(new Spiel
            {
                Id = 100 + i, TurnierInstanzId = 1, TurnierRundeId = vfRundeId, Spielnummer = 100 + i,
                HeimPlatzhalterName = $"Sieger AF {i * 2 - 1}", AuswaertsPlatzhalterName = $"Sieger AF {i * 2}",
                Status = SpielStatus.Geplant
            });
        }
        ctx.SaveChanges();
        await baumService.GenerierenAsync(1);

        ctx.TurnierBaeume.Should().ContainSingle();
        var knoten = ctx.TurnierBaumKnotenMenge.ToList();
        knoten.Should().HaveCount(12);
        knoten.Where(k => k.Runde == 2).Select(k => k.SpielId).Should().BeEquivalentTo(new int?[] { 101, 102, 103, 104 });
        knoten.Where(k => k.Runde == 1).Should().OnlyContain(k => k.ElternKnotenId != null);
    }
}
