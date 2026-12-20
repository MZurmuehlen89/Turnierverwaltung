using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Web.Components.Seiten.Turnierdurchfuehrung;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#801 K6: das Ergebnis einer abgeschlossenen Auslosung als Gruppen, Paarungen oder Gegnermatrix. Die
/// Ergebnisse werden direkt gespeichert, damit sie feststehen.</summary>
public class AuslosungErgebnisTests
{
    private const string PAARUNG = "[data-testid='Auslosung.Paarung']";
    private const string MATRIX = "[data-testid='Ziehung.Matrix']";
    private const string FOKUS = "[data-testid='Auslosung.FokusGegner']";
    private const string HERVORGEHOBEN = ".matrix-zelle.hervorgehoben";

    [Fact]
    public async Task Gruppen_ZeigtJeGruppeIhreTeams()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();

        var seite = await GeoeffnetAsync(kontext, Auslosungsart.NachToepfen,
            Abgeschlossen([(1, 1, null), (1, 2, null), (2, 3, null), (2, 4, null)]));

        Texte(seite, "[data-testid='Ziehung.ErgebnisGruppe']").Should().Equal("Gruppe A", "Gruppe B");
        Texte(seite, "[data-testid='Ziehung.ErgebnisTeam']")
            .Should().Equal("Schottisch 1", "Schottisch 2", "Schottisch 3", "Schottisch 4");
        seite.FindAll("[data-testid='Auslosung.Zuweisung']").Should().BeEmpty("die Vorbereitung ist vorbei");
    }

    [Fact]
    public async Task Paarungen_NennenDasFreilos()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();

        var seite = await GeoeffnetAsync(kontext, Auslosungsart.NachToepfen,
            Abgeschlossen([(1, 1, 2), (2, 3, null)], freilosOhneGast: true));

        var paarungen = Texte(seite, PAARUNG);
        paarungen.Should().HaveCount(2);
        paarungen[0].Should().Contain("Schottisch 1").And.Contain("vs.").And.Contain("Schottisch 2");
        paarungen[1].Should().Contain("Schottisch 3").And.Contain("Freilos").And.NotContain("vs.");
    }

    [Fact]
    public async Task GegnerMatrix_FokussiertEinTeamUndHebtDenFokusAuf()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        // Topf 1: Teams 1 und 2, Topf 2: Teams 3 und 4; jedes Team hat je Topf ein Heim- und ein Auswärtsspiel
        var ergebnisse = Abgeschlossen([(1, 1, 2), (2, 2, 1), (3, 1, 3), (4, 3, 2), (5, 2, 4), (6, 4, 1), (7, 3, 4), (8, 4, 3)]);

        var seite = await GeoeffnetAsync(kontext, Auslosungsart.TopfZuordnung, (daten, id) =>
        {
            var toepfe = daten.Set<Lostopf>().Where(t => t.AuslosungId == id).OrderBy(t => t.Reihenfolge).ToList();
            foreach (var (topf, team) in new[] { (0, 1), (0, 2), (1, 3), (1, 4) })
                daten.Add(new LostopfEintrag { LostopfId = toepfe[topf].Id, MannschaftId = Mannschaft(daten, team) });
            ergebnisse(daten, id);
        });

        seite.WaitForAssertion(() => seite.FindAll(MATRIX).Should().HaveCount(2), TimeSpan.FromSeconds(10));
        seite.FindAll(FOKUS).Should().BeEmpty();

        await seite.InvokeAsync(() => seite.FindAll("[data-testid='Ziehung.MatrixTeam']")[0].Click());

        seite.WaitForAssertion(() => seite.Find(FOKUS).TextContent.Should().Contain("Gegner von Schottisch 1"),
            TimeSpan.FromSeconds(10));
        seite.FindAll(HERVORGEHOBEN).Should().HaveCount(4, "1 ist viermal Gegner");

        await seite.InvokeAsync(() => seite.Find("[data-testid='Auslosung.FokusAufheben']").Click());

        seite.WaitForAssertion(() => seite.FindAll(FOKUS).Should().BeEmpty(), TimeSpan.FromSeconds(10));
        seite.FindAll(HERVORGEHOBEN).Should().BeEmpty();
    }

    private static async Task<IRenderedComponent<TurnierdurchfuehrungSeite>> GeoeffnetAsync(
        BunitContext kontext, Auslosungsart art, Action<TurnierverwaltungDbContext, int> anpassen)
    {
        var (seite, _) = await AuslosungWebAufbau.SeiteAsync(kontext, Auslosungsart.NachToepfen, anpassen: (daten, id) =>
        {
            daten.Auslosungen.Single(a => a.Id == id).Auslosungsart = art;
            anpassen(daten, id);
        });
        await AuslosungWebAufbau.OeffnenAsync(seite);
        return seite;
    }

    private static Action<TurnierverwaltungDbContext, int> Abgeschlossen(
        (int Nummer, int Heim, int? Gast)[] spiele, bool freilosOhneGast = false) => (daten, id) =>
    {
        daten.Auslosungen.Single(a => a.Id == id).Status = AuslosungsStatus.Abgeschlossen;
        foreach (var (nummer, heim, gast) in spiele)
            daten.Add(new AuslosungsErgebnis
            {
                AuslosungId = id, PaarungsNummer = nummer, HeimMannschaftId = Mannschaft(daten, heim),
                AuswaertsMannschaftId = gast is { } g ? Mannschaft(daten, g) : null,
                IstFreilos = freilosOhneGast && gast is null,
            });
    };

    private static int Mannschaft(TurnierverwaltungDbContext daten, int nummer) =>
        daten.Mannschaften.Single(m => m.Name == $"Schottisch {nummer}").Id;

    private static IReadOnlyList<string> Texte(IRenderedComponent<TurnierdurchfuehrungSeite> seite, string selektor) =>
        [.. seite.FindAll(selektor).Select(e => e.TextContent.Trim())];
}
