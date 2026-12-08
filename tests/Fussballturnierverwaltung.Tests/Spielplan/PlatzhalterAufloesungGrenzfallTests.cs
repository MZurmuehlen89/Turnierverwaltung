using FluentAssertions;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Microsoft.EntityFrameworkCore;
using static Fussballturnierverwaltung.Tests.Spielplan.SpielplanTestdaten;

namespace Fussballturnierverwaltung.Tests.Spielplan;

/// <summary>Grenzfälle der <see cref="Fussballturnierverwaltung.Application.Spielplan.PlatzhalterAufloesung"/>, die das
/// Mutation Testing (#541) als ungeprüft gezeigt hat (#616): Gruppennummern an den Rändern, Rang am Ende der
/// Rangfolge, Quellrunde nach Reihenfolge, Platzierung am Rand einer Übergangsregel.</summary>
public class PlatzhalterAufloesungGrenzfallTests
{
    // ── Quellverknüpfung beim Auflösen ──────────────────────────────────────

    [Fact]
    public async Task NachGenerierungAufloesen_VerknuepftKoQuellspieleUndLoestAuf()
    {
        await using var ctx = NeuerContext();
        GrundSetupAnlegen(ctx, out int hfRundeId, out int finaleRundeId);
        HalbfinalSpielAnlegen(ctx, 1, hfRundeId, heimId: 1, auswaertsId: 2, siegerMannschaftId: 1);
        HalbfinalSpielAnlegen(ctx, 2, hfRundeId, heimId: 3, auswaertsId: 4, siegerMannschaftId: 3);
        ctx.Spiele.Add(new Spiel
        {
            Id = 20, TurnierInstanzId = 1, TurnierRundeId = finaleRundeId, Spielnummer = 20,
            HeimPlatzhalterName = "Sieger Halbfinale 1", AuswaertsPlatzhalterName = "Verlierer Halbfinale 2",
            Status = SpielStatus.Geplant
        });
        ctx.SaveChanges();
        var finale = ctx.TurnierRunden.Single(r => r.Id == finaleRundeId);

        await new SpielplanDienste(ctx).Aufloesung.NachGenerierungAufloesenAsync(finale);

        var spiel = ctx.Spiele.AsNoTracking().Single(s => s.Id == 20);
        (spiel.HeimQuellSpielId, spiel.HeimQuellErgebnis).Should().Be((1, SpielQuellErgebnisTyp.Sieger));
        (spiel.AuswaertsQuellSpielId, spiel.AuswaertsQuellErgebnis).Should().Be((2, SpielQuellErgebnisTyp.Verlierer));
    }

    [Fact]
    public async Task AlleRundenAufloesen_VerknuepftKoQuellspiele()
    {
        await using var ctx = NeuerContext();
        GrundSetupAnlegen(ctx, out int hfRundeId, out int finaleRundeId);
        HalbfinalSpielAnlegen(ctx, 1, hfRundeId, heimId: 1, auswaertsId: 2, siegerMannschaftId: 1);
        HalbfinalSpielAnlegen(ctx, 2, hfRundeId, heimId: 3, auswaertsId: 4, siegerMannschaftId: 3);
        ctx.Spiele.Add(new Spiel
        {
            Id = 20, TurnierInstanzId = 1, TurnierRundeId = finaleRundeId, Spielnummer = 20,
            HeimPlatzhalterName = "Sieger Halbfinale 1", AuswaertsPlatzhalterName = "Verlierer Halbfinale 2",
            Status = SpielStatus.Geplant
        });
        ctx.SaveChanges();

        await new SpielplanDienste(ctx).Aufloesung.AlleRundenAufloesenAsync(1);

        var spiel = ctx.Spiele.AsNoTracking().Single(s => s.Id == 20);
        (spiel.HeimQuellSpielId, spiel.HeimQuellErgebnis).Should().Be((1, SpielQuellErgebnisTyp.Sieger));
        (spiel.AuswaertsQuellSpielId, spiel.AuswaertsQuellErgebnis).Should().Be((2, SpielQuellErgebnisTyp.Verlierer));
    }

    // ── Vorschau und bereits besetzte Seiten ────────────────────────────────

    [Fact]
    public async Task Vorschau_LiefertBeideSeitenNamen()
    {
        await using var ctx = NeuerContext();
        GruppenphaseUndKoSetupAnlegen(ctx, out _, out int koRundeId);
        ctx.Spiele.Add(new Spiel
        {
            Id = 10, TurnierInstanzId = 1, TurnierRundeId = koRundeId, Spielnummer = 10,
            HeimPlatzhalterName = "Sieger Gruppe A", AuswaertsPlatzhalterName = "Sieger Gruppe B",
            Status = SpielStatus.Geplant
        });
        ctx.SaveChanges();

        var vorschau = await new SpielplanDienste(ctx).Aufloesung.VorschauAsync(koRundeId);

        vorschau[10].Should().Be(("Team A", "Team C"));
    }

    // Eine Seite mit Mannschaft zählt nicht als aufgelöst, auch wenn noch ein alter Platzhaltertext daran hängt.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RundeAufloesen_BereitsBesetzteSeiteMitRestPlatzhalter_ZaehltNichtAlsAufgeloest(bool heimBesetzt)
    {
        await using var ctx = NeuerContext();
        GruppenphaseUndKoSetupAnlegen(ctx, out _, out int koRundeId);
        ctx.Spiele.Add(new Spiel
        {
            Id = 10, TurnierInstanzId = 1, TurnierRundeId = koRundeId, Spielnummer = 10,
            HeimMannschaftId = heimBesetzt ? 4 : null,
            HeimPlatzhalterName = heimBesetzt ? "Sieger Gruppe A" : "Unbekannt X",
            AuswaertsMannschaftId = heimBesetzt ? null : 4,
            AuswaertsPlatzhalterName = heimBesetzt ? "Unbekannt X" : "Sieger Gruppe A",
            Status = SpielStatus.Geplant
        });
        ctx.SaveChanges();

        var anzahl = await new SpielplanDienste(ctx).Aufloesung.RundeAufloesenAsync(koRundeId);

        anzahl.Should().Be(0, "die offene Seite ist nicht auflösbar, die besetzte wird nicht noch einmal aufgelöst");
        var spiel = ctx.Spiele.AsNoTracking().Single(s => s.Id == 10);
        spiel.HeimMannschaftId.Should().Be(heimBesetzt ? 4 : null);
        spiel.AuswaertsMannschaftId.Should().Be(heimBesetzt ? null : 4);
    }

    // ── Beste Platzierung: Rang am Ende der Rangfolge ───────────────────────

    [Fact]
    public async Task RundeAufloesen_BestePlatzierungMitLetztemRang_LoestAuf()
    {
        await using var ctx = NeuerContext();
        DreiGruppenUndZielrundeSetupAnlegen(ctx, out int gruppenphaseId, out int zielRundeId);
        AnzahlBesteSpieleHinzufuegen(ctx, gruppenphaseId);
        ctx.Spiele.Add(new Spiel
        {
            Id = 10, TurnierInstanzId = 1, TurnierRundeId = zielRundeId, Spielnummer = 10,
            HeimPlatzhalterName = "3. bester 3. Platz", AuswaertsPlatzhalterName = "4. bester 3. Platz",
            Status = SpielStatus.Geplant
        });
        ctx.SaveChanges();

        await new SpielplanDienste(ctx).Aufloesung.RundeAufloesenAsync(zielRundeId);

        var spiel = ctx.Spiele.AsNoTracking().Single(s => s.Id == 10);
        spiel.HeimMannschaftId.Should().Be(2, "drei Gruppen, der schlechteste Dritte (GD -3) ist der 3. beste");
        spiel.AuswaertsMannschaftId.Should().BeNull("einen vierten Gruppendritten gibt es nicht");
    }

    [Fact]
    public async Task NameAufloesen_BestePlatzierungMitIgnoriertemGruppenspiel_BleibtOffen()
    {
        await using var ctx = NeuerContext();
        DreiGruppenUndZielrundeSetupAnlegen(ctx, out int gruppenphaseId, out int zielRundeId);
        AnzahlBesteSpieleHinzufuegen(ctx, gruppenphaseId);
        ctx.SaveChanges();
        var alleRunden = ctx.TurnierRunden.ToList();
        var ziel = alleRunden.Single(r => r.Id == zielRundeId);
        var aufloesung = new SpielplanDienste(ctx).Aufloesung;

        var ohneIgnoriertes = await aufloesung.NameAufloesenAsync(
            "1. bester 3. Platz", ziel, alleRunden, new HashSet<int>(), CancellationToken.None);
        var mitIgnoriertem = await aufloesung.NameAufloesenAsync(
            "1. bester 3. Platz", ziel, alleRunden, new HashSet<int> { 1 }, CancellationToken.None);

        ohneIgnoriertes.Should().Be(8);
        mitIgnoriertem.Should().BeNull("ein Ergebnis der Gruppenphase gilt als entfernt, die Rangfolge steht nicht fest");
    }

    [Fact]
    public async Task UebergangsregelQualifikanten_AnzahlBesteGroesserAlsRangfolge_FuelltRestMitNull()
    {
        await using var ctx = NeuerContext();
        DreiGruppenUndZielrundeSetupAnlegen(ctx, out int gruppenphaseId, out int zielRundeId);
        AnzahlBesteSpieleHinzufuegen(ctx, gruppenphaseId);
        ctx.SaveChanges();
        var regel = new Uebergangsregel
        {
            QuellRundeId = gruppenphaseId, QuellRunde = ctx.TurnierRunden.Single(r => r.Id == gruppenphaseId),
            ZielRundeId = zielRundeId, PlatzierungVon = 3, PlatzierungBis = 3, AnzahlBeste = 4
        };

        var qualifikanten = await new SpielplanDienste(ctx).Aufloesung.UebergangsregelQualifikantenAsync(regel);

        qualifikanten.Should().Equal(new Dictionary<int, int?> { [1] = 8, [2] = 5, [3] = 2, [4] = null });
    }

    // ── Übergangsregel: Platzierung am Rand des Regelbereichs ───────────────

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(4, true)]
    public async Task UebergangsregelPlatzAufloesen_PlatzierungAmRandDesBereichs(int platzierung, bool ausserhalb)
    {
        await using var ctx = NeuerContext();
        GruppenphaseUndKoSetupAnlegen(ctx, out int gruppenphaseId, out int koRundeId);
        var regel = new Uebergangsregel
        {
            QuellRundeId = gruppenphaseId, QuellRunde = ctx.TurnierRunden.Single(r => r.Id == gruppenphaseId),
            ZielRundeId = koRundeId, GruppeIndex = 1, PlatzierungVon = 2, PlatzierungBis = 3
        };
        var aufloesung = new SpielplanDienste(ctx).Aufloesung;

        var act = () => aufloesung.UebergangsregelPlatzAufloesenAsync(regel, platzierung);

        if (ausserhalb)
            await act.Should().ThrowAsync<ArgumentOutOfRangeException>().WithParameterName("platzierung");
        else
            await act.Should().NotThrowAsync();
    }

    // ── Platz N (Rundenname): nächstgelegene vorhergehende Runde dieses Namens ─

    [Fact]
    public async Task RundeAufloesen_TabellenPlatzMitUnbekanntemRundennamen_BleibtOffen()
    {
        await using var ctx = NeuerContext();
        LigaMitFolgeKoRundeAnlegen(ctx, out _, out int koRundeId);

        // Der Platzhalter der Folgerunde verweist auf keine vorhandene Runde.
        foreach (var spiel in ctx.Spiele.Where(s => s.TurnierRundeId == koRundeId))
            spiel.HeimPlatzhalterName = "Platz 1 (Gibt es nicht)";
        ctx.SaveChanges();

        var anzahl = await new SpielplanDienste(ctx).Aufloesung.RundeAufloesenAsync(koRundeId);

        anzahl.Should().Be(0);
    }

    [Fact]
    public async Task RundeAufloesen_TabellenPlatzGleichnamigerRunden_NimmtDieNaechsteDavorUndNichtDieRundeSelbst()
    {
        await using var ctx = NeuerContext();
        ctx.Verbaende.Add(new Verband { Id = 1, Name = "Verband", Kurzname = "V" });
        ctx.Laender.Add(new Land { Id = 1, Name = "Land", Kurzname = "L", FifaCode = "LAN", VerbandId = 1 });
        ctx.Regelwerke.Add(new Regelwerk { Id = 1, Name = "Standard" });
        ctx.PunkteRegeln.Add(new PunkteRegel
            { Id = 1, RegelwerkId = 1, PunkteFuerSieg = 3, PunkteFuerUnentschieden = 1, PunkteFuerNiederlage = 0 });
        ctx.Entscheidungsverfahren.Add(new EntscheidungsVerfahren
            { Id = 1, RegelwerkId = 1, Reihenfolge = 1, VerfahrenArt = VerfahrenArt.Elfmeterschiessen });
        static TurnierRunde Liga(int id, string name, int reihenfolge) => new()
        {
            Id = id, TurnierInstanzId = 1, Name = name, Reihenfolge = reihenfolge, Rundenart = Rundenart.Liga,
            EingangsMannschaftsanzahl = 2, AusgangsMannschaftsanzahl = 2, RegelwerkId = 1
        };
        // Zwei Runden "Liga" (Sieger Team 1 bzw. Team 3), dazwischen eine andere Liga, danach die Zielrunde,
        // die selbst ebenfalls "Liga" heißt.
        ctx.TurnierRunden.AddRange(
            Liga(1, "Liga", 1), Liga(2, "Liga", 2), Liga(3, "Andere", 3),
            new TurnierRunde
            {
                Id = 4, TurnierInstanzId = 1, Name = "Liga", Reihenfolge = 4, Rundenart = Rundenart.KoRunde,
                EingangsMannschaftsanzahl = 2, AusgangsMannschaftsanzahl = 1, RegelwerkId = 1
            });
        for (int i = 1; i <= 6; i++)
            ctx.Mannschaften.Add(new Mannschaft { Id = i, Name = $"Team {i}", Kurzname = $"T{i}", LandId = 1 });
        void Spiel(int id, int rundeId, int heim, int auswaerts)
        {
            ctx.Spiele.Add(new Spiel
            {
                Id = id, TurnierInstanzId = 1, TurnierRundeId = rundeId, Spielnummer = id,
                HeimMannschaftId = heim, AuswaertsMannschaftId = auswaerts, Status = SpielStatus.Abgeschlossen
            });
            ctx.SpielErgebnisse.Add(new SpielErgebnis
            {
                Id = id, SpielId = id, HeimToreRegulaer = 1, AuswaertsToreRegulaer = 0,
                EntscheidungArt = EntscheidungArt.RegulaereSpielzeit, SiegerMannschaftId = heim
            });
        }
        Spiel(1, 1, 1, 2);
        Spiel(2, 2, 3, 4);
        Spiel(3, 3, 5, 6);
        ctx.Spiele.Add(new Spiel
        {
            Id = 10, TurnierInstanzId = 1, TurnierRundeId = 4, Spielnummer = 10,
            HeimPlatzhalterName = "Platz 1 (Liga)", AuswaertsPlatzhalterName = "Platz 2 (Liga)",
            Status = SpielStatus.Geplant
        });
        ctx.SaveChanges();

        await new SpielplanDienste(ctx).Aufloesung.RundeAufloesenAsync(4);

        var spiel = ctx.Spiele.AsNoTracking().Single(s => s.Id == 10);
        spiel.HeimMannschaftId.Should().Be(3, "die nächste Runde 'Liga' vor der Zielrunde ist die mit Reihenfolge 2");
        spiel.AuswaertsMannschaftId.Should().Be(4);
    }

    // ── Kombinationsplatz: Gruppennummern an den Rändern ────────────────────

    [Theory]
    [InlineData(1)]
    [InlineData(26)]
    public async Task RundeAufloesen_Kombinationsplatz_BesterZweiterInErsterOderLetzterGruppe(int besteGruppe)
    {
        await using var ctx = NeuerContext();
        const int gruppenAnzahl = 26;
        KombinationsGrundlageAnlegen(ctx, gruppenAnzahl);
        // Zweiergruppen mit je einem Spiel; nur in der besten Gruppe endet es unentschieden (der Zweite hat
        // einen Punkt), in allen anderen verliert der Zweite.
        for (int g = 1; g <= gruppenAnzahl; g++)
            ctx.Mannschaften.AddRange(
                new Mannschaft { Id = 2 * g - 1, Name = $"Team {2 * g - 1}", Kurzname = $"T{2 * g - 1}", LandId = 1 },
                new Mannschaft { Id = 2 * g, Name = $"Team {2 * g}", Kurzname = $"T{2 * g}", LandId = 1 });
        for (int g = 1; g <= gruppenAnzahl; g++)
            GruppenSpielAnlegen(ctx, g, 2 * g - 1, 2 * g, heimTore: 1, auswaertsTore: g == besteGruppe ? 1 : 0);
        string buchstabe = ((char)('A' + besteGruppe - 1)).ToString();
        string platzhalter = buchstabe == "A" ? "2. Gruppe A/B" : "2. Gruppe Y/Z";
        KombinationstabelleAnlegen(ctx, platzhalter, schluessel: buchstabe, zielGruppe: buchstabe);
        ctx.SaveChanges();

        await new SpielplanDienste(ctx).Aufloesung.RundeAufloesenAsync(2);

        var spiel = ctx.Spiele.AsNoTracking().Single(s => s.Id == 1000);
        spiel.HeimMannschaftId.Should().BeOneOf([2 * besteGruppe - 1, 2 * besteGruppe],
            "der Zweite der besten Gruppe qualifiziert sich, auch wenn es die erste oder die letzte Gruppe ist");
    }

    [Fact]
    public async Task RundeAufloesen_KombinationsplatzGruppeOhneGesuchtenPlatz_UebergehtDieGruppe()
    {
        await using var ctx = NeuerContext();
        KombinationsGrundlageAnlegen(ctx, gruppenAnzahl: 2);
        for (int i = 1; i <= 5; i++)
            ctx.Mannschaften.Add(new Mannschaft { Id = i, Name = $"Team {i}", Kurzname = $"T{i}", LandId = 1 });
        // Gruppe A hat drei Teams (Dritter: Team 3), Gruppe B nur zwei — dort gibt es keinen Dritten.
        GruppenSpielAnlegen(ctx, 1, 1, 2, heimTore: 1, auswaertsTore: 0);
        GruppenSpielAnlegen(ctx, 1, 1, 3, heimTore: 1, auswaertsTore: 0);
        GruppenSpielAnlegen(ctx, 1, 2, 3, heimTore: 1, auswaertsTore: 0);
        GruppenSpielAnlegen(ctx, 2, 4, 5, heimTore: 1, auswaertsTore: 0);
        KombinationstabelleAnlegen(ctx, "3. Gruppe A/B", schluessel: "A", zielGruppe: "A");
        ctx.SaveChanges();

        await new SpielplanDienste(ctx).Aufloesung.RundeAufloesenAsync(2);

        ctx.Spiele.AsNoTracking().Single(s => s.Id == 1000).HeimMannschaftId.Should().Be(3);
    }

    /// <summary>Gruppenphase (Runde 1) mit <paramref name="gruppenAnzahl"/> Gruppen und eine K.-o.-Zielrunde 2.</summary>
    private static void KombinationsGrundlageAnlegen(TurnierverwaltungDbContext ctx, int gruppenAnzahl)
    {
        ctx.Verbaende.Add(new Verband { Id = 1, Name = "Verband", Kurzname = "V" });
        ctx.Laender.Add(new Land { Id = 1, Name = "Land", Kurzname = "L", FifaCode = "LAN", VerbandId = 1 });
        ctx.Regelwerke.Add(new Regelwerk { Id = 1, Name = "Standard" });
        ctx.PunkteRegeln.Add(new PunkteRegel
            { Id = 1, RegelwerkId = 1, PunkteFuerSieg = 3, PunkteFuerUnentschieden = 1, PunkteFuerNiederlage = 0 });
        ctx.Entscheidungsverfahren.Add(new EntscheidungsVerfahren
            { Id = 1, RegelwerkId = 1, Reihenfolge = 1, VerfahrenArt = VerfahrenArt.Elfmeterschiessen });
        ctx.TurnierRunden.AddRange(
            new TurnierRunde
            {
                Id = 1, TurnierInstanzId = 1, Name = "Gruppenphase", Reihenfolge = 1, Rundenart = Rundenart.Gruppenphase,
                EingangsMannschaftsanzahl = 2 * gruppenAnzahl, AusgangsMannschaftsanzahl = 2 * gruppenAnzahl,
                RegelwerkId = 1, GruppenAnzahl = gruppenAnzahl
            },
            new TurnierRunde
            {
                Id = 2, TurnierInstanzId = 1, Name = "Achtelfinale", Reihenfolge = 2, Rundenart = Rundenart.KoRunde,
                EingangsMannschaftsanzahl = 2, AusgangsMannschaftsanzahl = 1, RegelwerkId = 1
            });
    }

    #pragma warning disable S107 // Testdaten-Anleger mit gleichförmigen Pflichtwerten und vielen Aufrufern, ein Datenobjekt verschöbe nur die Werte (#517)
    private static void GruppenSpielAnlegen(
        TurnierverwaltungDbContext ctx, int gruppe, int heim, int auswaerts, int heimTore, int auswaertsTore)
    #pragma warning restore S107
    {
        int id = ctx.Spiele.Local.Count + 1;
        ctx.Spiele.Add(new Spiel
        {
            Id = id, TurnierInstanzId = 1, TurnierRundeId = 1, Spielnummer = id, GruppenNummer = gruppe,
            HeimMannschaftId = heim, AuswaertsMannschaftId = auswaerts, Status = SpielStatus.Abgeschlossen
        });
        ctx.SpielErgebnisse.Add(new SpielErgebnis
        {
            Id = id, SpielId = id, HeimToreRegulaer = heimTore, AuswaertsToreRegulaer = auswaertsTore,
            EntscheidungArt = EntscheidungArt.RegulaereSpielzeit,
            SiegerMannschaftId = heimTore > auswaertsTore ? heim : auswaertsTore > heimTore ? auswaerts : null
        });
    }

    /// <summary>Zielspiel 1000 mit einem Kombinationsplatz auf der Heim-Seite; die Tabelle kennt genau einen besten
    /// Platz, dessen Gruppe <paramref name="zielGruppe"/> ist.</summary>
    private static void KombinationstabelleAnlegen(
        TurnierverwaltungDbContext ctx, string platzhalter, string schluessel, string zielGruppe)
    {
        var tabelle = new Kombinationstabelle(
            [platzhalter],
            new Dictionary<string, IReadOnlyList<string>> { [schluessel] = [zielGruppe] });
        ctx.TurnierRunden.Local.Single(r => r.Id == 2).KombinationstabelleJson = tabelle.ZuJson();
        ctx.Spiele.Add(new Spiel
        {
            Id = 1000, TurnierInstanzId = 1, TurnierRundeId = 2, Spielnummer = 1000,
            HeimPlatzhalterName = platzhalter, AuswaertsPlatzhalterName = "Unbekannt X", Status = SpielStatus.Geplant
        });
    }
}
