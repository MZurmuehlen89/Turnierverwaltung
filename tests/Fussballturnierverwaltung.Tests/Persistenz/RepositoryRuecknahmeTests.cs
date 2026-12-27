using FluentAssertions;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Application.Spielplan.Eingaben;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Ranglisten;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turnierbaum;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using static Fussballturnierverwaltung.Tests.Persistenz.RuecknahmeTestdaten;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>#739: Scheitert das Speichern in einer Repository-Methode mit eigenem Speichervorgang, bleibt im (je Seite
/// gemeinsamen) Kontext keine Änderung offen, und der Speicherstand entspricht der Datenbank.</summary>
public class RepositoryRuecknahmeTests
{
    private sealed record Fall(string Name, Func<TurnierverwaltungDbContext, Task> Ausfuehren);

    // ── Fälle: je Methode einer (mehrschrittiges Löschen: LoeschenAtomarPostgresTests) ────────────────────────

    private static readonly IReadOnlyList<Fall> _faelle =
    [
        new("Auslosung abschließen", c => new AuslosungRepository(c).ErgebnisseSetzenUndAbschliessenAsync(AUSLOSUNG,
            [new AuslosungsErgebnis { PaarungsNummer = 1, HeimMannschaftId = 2, AuswaertsMannschaftId = 1 }])),
        new("Auslosung zurücksetzen", c => new AuslosungRepository(c).ErgebnisseLoeschenUndZuruecksetzenAsync(AUSLOSUNG)),

        new("Landesquoten ersetzen", c => new LandesQuoteRepository(c).QuotenErsetzenAsync(INSTANZ,
            [new LandesQuote { TurnierInstanzId = INSTANZ, LandId = 1, Anzahl = 9 }, new LandesQuote { TurnierInstanzId = INSTANZ, LandId = 3, Anzahl = 1 }])),
        new("Verbandsquoten ersetzen", c => new VerbandsQuoteRepository(c).QuotenErsetzenAsync(INSTANZ,
            [new VerbandsQuote { TurnierInstanzId = INSTANZ, VerbandId = 1, Anzahl = 9 }, new VerbandsQuote { TurnierInstanzId = INSTANZ, VerbandId = 3, Anzahl = 1 }])),

        new("Regelwerk ändern", RegelwerkAendernAsync),
        new("Rangliste ändern", RanglisteAendernAsync),
        new("Rangliste löschen", RanglisteLoeschenAsync),
        new("Übergangsregeln ersetzen", UebergangsregelnErsetzenAsync),

        new("Spiele anlegen", c => new SpielRepository(c).HinzufuegenMehrfachAsync(
            [new Spiel { TurnierInstanzId = INSTANZ, TurnierRundeId = 1, Spielnummer = 10 }])),
        new("Spielplan löschen", c => new SpielRepository(c).AlleNachRundeLoeschenAsync(1)),
        new("Ergebnis setzen", c => new SpielRepository(c).ErgebnisSetzenAsync(2,
            new SpielErgebnis { HeimToreRegulaer = 5 }, [new SpielEreignis { Minute = 80 }], [1])),
        new("Ergebnis löschen", c => new SpielRepository(c).ErgebnisLoeschenAsync(1)),
        new("Platzhalter korrigieren", c => new SpielRepository(c).PlatzhalterKorrigierenAsync(
            [new PlatzhalterKorrektur(2, null, "Sieger A", 2, null)])),
        new("Spiele ändern", SpieleAendernAsync),

        new("Baumknoten anlegen", c => new TurnierBaumRepository(c).KnotenSpeichernAsync([new TurnierBaumKnoten { TurnierBaumId = BAUM, Runde = 3 }])),
        new("Baumknoten verknüpfen", KnotenVerknuepfenAsync),
        new("Turnierbaum löschen", c => new TurnierBaumRepository(c).LoeschenMitKnotenAsync(BAUM)),

        new("Benutzer ändern", c => new BenutzerkontoRepository(c).AendernAsync(1, k => k.Deaktiviert = true)),
        new("Benutzer löschen", c => new BenutzerkontoRepository(c).LoeschenAsync(1, _ => { })),
        new("Benutzer ohne Turniere", c => new BenutzerkontoRepository(c).AendernOhneTurniereAsync(1, k => k.Name = "")),
        // Zuordnen wiederholt einen gescheiterten Versuch: BenutzerkontoPostgresTests
        new("Turnierzuordnung entfernen", c => new TurnierzuordnungRepository(c).EntfernenAsync(1, INSTANZ)),

        new("Stärke-Seed sichern", c => new TurnierInstanzRepository(c).StaerkeSeedSichernAsync(INSTANZ, 99)),
        new("Gastgeber ersetzen", c => new TurnierInstanzRepository(c).GastgeberErsetzenAsync(INSTANZ, [2])),
        new("Titelverteidiger ersetzen", c => new TurnierInstanzRepository(c).TitelverteidigerErsetzenAsync(INSTANZ, [2])),
        new("Runden ersetzen, weniger Runden", c => new TurnierInstanzRepository(c).RundenErsetzenAsync(INSTANZ, [NeueRunde(1)])),
        new("Runden ersetzen, mehr Runden", c => new TurnierInstanzRepository(c).RundenErsetzenAsync(INSTANZ, [.. Enumerable.Range(1, 4).Select(NeueRunde)])),
    ];

    /// <summary>Jeder Fall einmal auf einem leeren Kontext und einmal, wenn die Seite schon alles geladen hat.</summary>
    public static TheoryData<string, bool> Faelle()
    {
        var daten = new TheoryData<string, bool>();
        foreach (var fall in _faelle)
        {
            daten.Add(fall.Name, false);
            daten.Add(fall.Name, true);
        }
        return daten;
    }

    [Theory]
    [MemberData(nameof(Faelle))]
    public async Task Gescheitertes_Speichern_laesst_nichts_offen_und_Speicher_entspricht_Datenbank(string name, bool allesGeladen)
    {
        var fall = _faelle.Single(f => f.Name == name);
        var datenbank = Guid.NewGuid().ToString();
        await using (var anlegen = NeuerContext(datenbank)) await RuecknahmeTestdaten.AnlegenAsync(anlegen);

        var fehler = new SpeicherFehler();
        await using var context = NeuerContext(datenbank, fehler);
        if (allesGeladen) await Objektnetz.LadenAsync(context);

        fehler.Ausloesen();
        (await Assert.ThrowsAsync<DbUpdateException>(() => fall.Ausfuehren(context))).Message.Should().Be(SpeicherFehler.MELDUNG);

        (await context.SaveChangesAsync(TestContext.Current.CancellationToken)).Should().Be(0, "das nächste Speichern darf nichts mitschreiben");
        if (!allesGeladen) await Objektnetz.LadenAsync(context);
        await using var neu = NeuerContext(datenbank);
        await Objektnetz.LadenAsync(neu);
        Objektnetz.Abbild(context).Should().Equal(Objektnetz.Abbild(neu));
    }

    // ── Änderungen, die der Aufrufer am geladenen Objekt macht ────────────────────────────────────

    private static async Task RegelwerkAendernAsync(TurnierverwaltungDbContext context)
    {
        var repository = new RegelwerkRepository(context);
        var regelwerk = (await repository.FindenNachIdMitAllenRegelnAsync(REGELWERK))!;
        regelwerk.Name = "Geändert";
        regelwerk.PunkteRegeln.Clear();
        regelwerk.PunkteRegeln.Add(new PunkteRegel { PunkteFuerSieg = 2 });
        regelwerk.Entscheidungsverfahren.Clear();
        regelwerk.Entscheidungsverfahren.Add(new EntscheidungsVerfahren { Reihenfolge = 1, VerfahrenArt = VerfahrenArt.Losentscheid });
        await repository.SpeichernAenderungenAsync();
    }

    private static async Task RanglisteAendernAsync(TurnierverwaltungDbContext context)
    {
        var repository = new RanglisteRepository(context);
        var rangliste = (await repository.FindenNachIdMitEintraegenAsync(RANGLISTE))!;
        rangliste.Name = "Geändert";
        rangliste.Eintraege.Remove(rangliste.Eintraege.First());
        rangliste.Eintraege.Add(new RanglistenEintrag { MannschaftId = 3, Rang = 3 });
        await repository.SpeichernAenderungenAsync();
    }

    private static async Task RanglisteLoeschenAsync(TurnierverwaltungDbContext context)
    {
        var repository = new RanglisteRepository(context);
        await repository.LoeschenAsync((await repository.FindenNachIdAsync(RANGLISTE))!);
    }

    private static async Task UebergangsregelnErsetzenAsync(TurnierverwaltungDbContext context)
    {
        var runden = await context.TurnierRunden.ToListAsync();
        await new UebergangsregelRepository(context).AlleErsetzenAsync(runden,
            [new UebergangsregelPositionsEingabe(2, 3, null, 1, 1)]);
    }

    private static async Task SpieleAendernAsync(TurnierverwaltungDbContext context)
    {
        var repository = new SpielRepository(context);
        var spiel = (await repository.FindenNachIdMitErgebnisAsync(2))!;
        spiel.HeimQuellSpielId = null;
        spiel.AuswaertsQuellSpielId = 1;
        await repository.AktualisierenMehrfachAsync([spiel]);
    }

    private static async Task KnotenVerknuepfenAsync(TurnierverwaltungDbContext context)
    {
        var repository = new TurnierBaumRepository(context);
        var baum = (await repository.FindenNachInstanzMitAufbauAsync(INSTANZ))!;
        var knoten = baum.Knoten.OrderBy(k => k.Id).ToList();
        baum.WurzelKnotenId = knoten[1].Id;
        knoten[0].ElternKnotenId = knoten[1].Id;
        knoten[0].LinkerKindKnotenId = null;
        await repository.VerknuepfungenAktualisierenAsync(baum, knoten);
    }

    // ── Testdaten ─────────────────────────────────────────────────────────────────────────────────

    private static TurnierverwaltungDbContext NeuerContext(string datenbank, SpeicherFehler? fehler = null)
    {
        var optionen = new DbContextOptionsBuilder<TurnierverwaltungDbContext>().UseInMemoryDatabase(datenbank);
        if (fehler is not null) optionen.AddInterceptors(fehler);
        return new TurnierverwaltungDbContext(optionen.Options);
    }

    private static TurnierRunde NeueRunde(int reihenfolge) => new()
    {
        TurnierInstanzId = INSTANZ, Name = $"Neu {reihenfolge}", Reihenfolge = reihenfolge, Rundenart = Rundenart.KoRunde,
        TabellenBereiche = [new TabellenBereich { PlatzVon = 5, PlatzBis = 6, Bezeichnung = "Neu" }],
    };
}
