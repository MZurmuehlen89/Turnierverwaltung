using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Ranglisten;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Ein Turnier mit einer Gruppenphase (8 Teams, 2 Gruppen) und einer angelegten Auslosung mit zwei Töpfen,
/// für die Tests des <see cref="AuslosungViewModel"/> (#801). Mit <paramref name="quote"/> hat das Turnier eine
/// Landesquote und damit einen Teilnehmerpool: dann gibt es 10 Teams, 4 davon aus einem zweiten Land.</summary>
internal static class AuslosungTestaufbau
{
    public static async Task<(TurnierInstanz Turnier, Auslosung Auslosung)> AnlegenAsync(
        ViewModelUmgebung umgebung, Auslosungsart art = Auslosungsart.NachToepfen, bool quote = false)
    {
        umgebung.Vorbereiten(ctx => Befuellen(ctx, quote));
        return await AuslosungAnlegenAsync(umgebung.Kontext, umgebung.Erzeugen<AuslosungService>(), art);
    }

    /// <summary>Mannschaften und Turnier, noch ohne Auslosung und ohne zu speichern (auch für die Web-Tests).</summary>
    public static void Befuellen(Fussballturnierverwaltung.Infrastructure.Persistenz.TurnierverwaltungDbContext ctx, bool quote)
    {
        var deutschland = new Land { Name = "Deutschland" };
        var schottland = new Land { Name = "Schottland" };
        List<Mannschaft> vereine =
        [
            .. Enumerable.Range(1, 8).Select(i => new Mannschaft { Name = $"Schottisch {i}", Land = schottland }),
            .. Enumerable.Range(1, quote ? 4 : 0).Select(i => new Mannschaft { Name = $"Deutsch {i}", Land = deutschland }),
        ];
        ctx.Mannschaften.AddRange(vereine);

        var turnier = ViewModelTestdaten.Turnier(ctx);
        turnier.MannschaftsartFilter = MannschaftsartFilter.Verein;
        turnier.Runden.Add(new TurnierRunde
        {
            Name = "Gruppenphase", Reihenfolge = 1, Rundenart = Rundenart.Gruppenphase,
            EingangsMannschaftsanzahl = 8, AusgangsMannschaftsanzahl = 4, GruppenAnzahl = 2,
        });
        if (quote) QuoteAnlegen(ctx, turnier, deutschland, vereine);
    }

    public static async Task<(TurnierInstanz Turnier, Auslosung Auslosung)> AuslosungAnlegenAsync(
        Fussballturnierverwaltung.Infrastructure.Persistenz.TurnierverwaltungDbContext ctx, AuslosungService service,
        Auslosungsart art)
    {
        var turnierInstanz = ctx.TurnierInstanzen.Single(i => i.Name == ViewModelTestdaten.TURNIERNAME);
        var runde = ctx.TurnierRunden.Single(r => r.Name == "Gruppenphase");
        var auslosung = await service.ErstellenAsync(new AuslosungErstellenEingabe(
            turnierInstanz.Id, runde.Id, "Auslosung Gruppenphase", art, IstAutomatisch: false));
        await service.LostoepfeSynchronisierenAsync(auslosung.Id, 2);
        return (turnierInstanz, auslosung);
    }

    private static void QuoteAnlegen(
        Fussballturnierverwaltung.Infrastructure.Persistenz.TurnierverwaltungDbContext ctx, TurnierInstanz turnier,
        Land deutschland, List<Mannschaft> vereine)
    {
        var rangliste = ViewModelTestdaten.RanglisteAnlegen(ctx, "Vereinsrangliste", RanglistenArt.Mannschaften);
        for (int i = 0; i < vereine.Count; i++)
            rangliste.Eintraege.Add(new RanglistenEintrag { Mannschaft = vereine[i], Rang = i + 1 });
        deutschland.Rangliste = rangliste;
        ctx.LandesQuoten.Add(new LandesQuote { TurnierInstanz = turnier, Land = deutschland, Anzahl = 2 });
    }

    /// <summary>Öffnet die Auslosung wie ein Klick in der Liste und wartet, bis sie geladen ist.</summary>
    public static async Task OeffnenAsync(AuslosungViewModel viewModel, TurnierInstanz turnier)
    {
        await viewModel.InstanzSetzenAsync(turnier);
        viewModel.AusgewaehlteAuslosung = viewModel.Auslosungen.Single();
        await AbwartenAsync(viewModel);
    }

    /// <summary>Verteilt alle verfügbaren Teams gleichmäßig auf die Lostöpfe der geöffneten Auslosung.</summary>
    public static async Task ToepfeFuellenAsync(AuslosungViewModel viewModel)
    {
        var bereich = viewModel.Arbeitsbereich;
        var toepfe = bereich.Lostoepfe.OrderBy(t => t.Reihenfolge).Select(t => t.Id).ToList();
        var teams = bereich.VerfuegbareTeilnehmer.ToList();
        int jeTopf = teams.Count / toepfe.Count;
        for (int i = 0; i < toepfe.Count; i++)
            await bereich.VerschiebenAsync([.. teams.Skip(i * jeTopf).Take(jeTopf)], vonTopfId: null, toepfe[i]);
    }

    /// <summary>Wartet, bis die laufenden Ladevorgänge des ViewModels durch sind (sie halten den DbContext-Schutz).</summary>
    public static async Task AbwartenAsync(AuslosungViewModel viewModel)
    {
        using var schutz = await viewModel.DbContextSchutz.BetretenAsync();
    }
}
