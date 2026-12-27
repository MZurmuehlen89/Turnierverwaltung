using Fussballturnierverwaltung.Application;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Application.Ranglisten;
using Fussballturnierverwaltung.Application.Simulation;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Application.Spielplan.Eingaben;
using Fussballturnierverwaltung.Application.Turnierbaum;
using Fussballturnierverwaltung.Application.Turniere.Eingaben;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Application.Zufall;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Erweiterungen;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Baut den Ausgangszustand eines Szenarios ohne Klicks gegen die Testdatenbank des Laufs auf (#780): Turnier
/// aus Vorlage, Auslosung angelegt, befüllt und durchgeführt, Runden simuliert. Es ruft dieselben Dienste in derselben
/// Reihenfolge auf wie die ViewModels der App (Quellen je Methode genannt) und nutzt denselben festen Zufalls-Seed,
/// so dass Auslosungen und Ergebnisse denen des Klickwegs gleichen — <c>TurnierAblaufTests</c> vergleicht das (K4).
/// Die App sieht das Ergebnis erst, wenn der Test die Seite neu öffnet; ihr Singleton
/// <c>AusgewaehlteTurnierInstanzService</c> kennt ein hier angelegtes Turnier nicht, es wird in der Turnierliste gewählt
/// (<c>Hauptfenster.TurnierdurchfuehrungOeffnenFuer</c>). Jeder Aufruf läuft in einem eigenen Scope, wie eine Navigation.</summary>
public sealed class Szenarioaufbau : IDisposable
{
    private const string SAISON = "2027";

    private readonly ServiceProvider _dienste;

    public Szenarioaufbau(TestDatenbank datenbank)
    {
        var konfiguration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Standard"] = datenbank.Verbindung })
            .Build();
        var dienste = new ServiceCollection();
        dienste.AddLogging();
        dienste.AddInfrastruktur(konfiguration);
        dienste.AddFachdienste();
        dienste.AddSingleton<IAktuellerBenutzer, HostBenutzer>();
        dienste.AddSingleton(new Zufallsquelle(int.Parse(GuiTestUmgebung.ZUFALLS_SEED, System.Globalization.CultureInfo.InvariantCulture)));
        dienste.AddTransient<AuslosungsTeilnehmerpool>();
        dienste.AddTransient<TeilnehmerpoolVorbelegung>();
        dienste.AddTransient<LostopfBefuellung>();
        _dienste = dienste.BuildServiceProvider();
    }

    public void Dispose() => _dienste.Dispose();

    // ── Turnier ───────────────────────────────────────────────────────────────

    /// <summary>Legt aus der Vorlage ein Turnier unter eindeutigem Namen an und liefert den Namen. Wie
    /// <c>AusVorlageErstellenViewModel.ErstellenAsync</c>.</summary>
    public string TurnierAusVorlage(string vorlage, string variante)
    {
        string name = HandTurnier.EindeutigerName();
        Ausfuehren(async sp =>
        {
            var quelle = (await sp.GetRequiredService<TurnierInstanzService>().AlleAbrufenAsync())
                .Single(i => i.Status == TurnierStatus.Vorlage && i.Name == vorlage && i.Variante == variante);
            await sp.GetRequiredService<TurnierKlonService>().KlonenAsync(quelle.Id, name, SAISON, TurnierStatus.Geplant);
        });
        return name;
    }

    /// <summary>Legt ein Turnier ohne Vorlage an, mit Runden und Übergangsregeln. Wie der Turnierkopf
    /// (<c>TurnierInstanzService.ErstellenAsync</c>) und der Runden-Reiter (<c>RundenViewModel.Speichern</c>:
    /// <c>RundenUndUebergaengeErsetzenAsync</c>); die Runden-Eingaben tragen nur, was das Szenario braucht, den Rest
    /// die Vorgaben der Eingabe.</summary>
    public void TurnierVonHand(string name, int mannschaften, string standardRegelwerk,
        IReadOnlyList<TurnierRundeEingabe> runden, IReadOnlyList<UebergangsregelPositionsEingabe> regeln) =>
        Ausfuehren(async sp =>
        {
            var regelwerk = (await sp.GetRequiredService<RegelwerkService>().AlleAbrufenAsync()).Single(r => r.Name == standardRegelwerk);
            var service = sp.GetRequiredService<TurnierInstanzService>();
            var instanz = await service.ErstellenAsync(new TurnierInstanzErstellenEingabe(
                name, "", SAISON, TurnierKategorie.Benutzerdefiniert, mannschaften, null, null,
                StandardRegelwerkId: regelwerk.Id));
            await service.RundenUndUebergaengeErsetzenAsync(
                instanz.Id, [.. runden.Select(r => r.OhneUnwirksameAngaben())], regeln);
        });

    /// <summary>Legt ein Regelwerk ohne Entscheidungsverfahren an (3/1/0 Punkte), wie ein frisch angelegtes der
    /// Regelwerkpflege (#782). Wie <c>RegelwerkService.ErstellenAsync</c>.</summary>
    public void RegelwerkOhneVerfahren(string name) =>
        Ausfuehren(async sp => await sp.GetRequiredService<RegelwerkService>().ErstellenAsync(
            new RegelwerkErstellenEingabe(name, "", null, null, null, 3, 1, 0, [])));

    /// <summary>Schließt die Vorbelegung einer Runde mit fest vorgegebener Paarung ab: Heim und Auswärts je Paarung als
    /// Platzhalter. Wie <c>VorbelegungWorkspace.Abschliessen</c> inklusive Turnierbaum.</summary>
    public void VorbelegungAbschliessen(string turnier, string runde, IReadOnlyList<(string Heim, string Auswaerts)> paarungen) =>
        Ausfuehren(async sp =>
        {
            var (instanz, rundeEntitaet) = await RundeLadenAsync(sp, turnier, runde);
            var service = sp.GetRequiredService<AuslosungService>();
            var auslosung = await service.ErstellenAsync(new AuslosungErstellenEingabe(
                instanz.Id, rundeEntitaet.Id, rundeEntitaet.Name, Auslosungsart.Manuell, IstAutomatisch: false));
            await service.ManuelleErgebnisseAbschliessenAsync(auslosung.Id,
            [
                .. paarungen.Select((p, i) => ManuellePaarungEingabe.FuerPaarung(i + 1, (null, p.Heim), (null, p.Auswaerts)))
            ]);
            await sp.GetRequiredService<TurnierBaumService>().NachSpielplanAenderungAktualisierenAsync(instanz.Id);
        });

    // ── Auslosung ─────────────────────────────────────────────────────────────

    /// <summary>Legt die Auslosung der Runde an und befüllt die Töpfe: mit der Standard-Rangliste der Runde (#349) und
    /// danach, falls angegeben, mit <paramref name="rangliste"/>. Wie <c>AuslosungViewModel.Speichern</c> und
    /// <c>LostopfArbeitsbereichViewModel.LostoepfeAutomatischBefuellen</c>.</summary>
    public void AuslosungVorbereiten(string turnier, string runde, Auslosungsart? auslosungsart = null, string? rangliste = null) =>
        Ausfuehren(async sp =>
        {
            var (instanz, rundeEntitaet) = await RundeLadenAsync(sp, turnier, runde);
            var formular = new NeueAuslosungViewModel();
            formular.Oeffnen([rundeEntitaet], null);
            if (auslosungsart is { } art) formular.Auslosungsart = art;

            var service = sp.GetRequiredService<AuslosungService>();
            var neu = await service.ErstellenAsync(formular.Eingabe(instanz.Id, rundeEntitaet));
            await service.LostoepfeSynchronisierenAsync(neu.Id, formular.Lostoepfe);

            if (rundeEntitaet.StandardRanglisteId is int standard)
                await ToepfeBefuellenAsync(sp, neu.Id, standard);
            if (rangliste is not null)
            {
                var gewaehlt = (await sp.GetRequiredService<RanglisteService>().AlleAbrufenAsync())
                    .Single(r => r.Name == rangliste);
                await ToepfeBefuellenAsync(sp, neu.Id, gewaehlt.Id);
            }
        });

    /// <summary>Führt die Auslosung der Runde durch und zieht den Turnierbaum nach. Wie
    /// <c>AuslosungViewModel.AuslosenUndNeuLadenAsync</c>.</summary>
    public void Auslosen(string turnier, string runde) =>
        Ausfuehren(async sp =>
        {
            var (instanz, rundeEntitaet) = await RundeLadenAsync(sp, turnier, runde);
            var service = sp.GetRequiredService<AuslosungService>();
            var auslosung = (await service.AlleNachInstanzAbrufenAsync(instanz.Id)).Single(a => a.TurnierRundeId == rundeEntitaet.Id);
            var detail = await service.FindenNachIdAsync(auslosung.Id) ?? throw new InvalidOperationException("Auslosung fehlt.");
            var teilnehmer = await sp.GetRequiredService<AuslosungsTeilnehmerpool>()
                .ErmittelnAsync(detail, instanz, [.. instanz.Runden]);
            await service.AusfuehrenAsync(detail.Id, teilnehmer.Qualifikanten);
            await sp.GetRequiredService<TurnierBaumService>().NachSpielplanAenderungAktualisierenAsync(instanz.Id);
        });

    /// <summary>Legt die Auslosung der Runde an, befüllt die Töpfe und führt sie durch.</summary>
    public void AuslosungDurchfuehren(string turnier, string runde, Auslosungsart? auslosungsart = null, string? rangliste = null)
    {
        AuslosungVorbereiten(turnier, runde, auslosungsart, rangliste);
        Auslosen(turnier, runde);
    }

    // ── Simulation ────────────────────────────────────────────────────────────

    /// <summary>Simuliert alle Spiele der Runde, gleicht die Finale-Automatik ab und zieht den Turnierbaum nach. Wie
    /// <c>SpielmengenAktionen.RundeSimulierenAsync</c> mit <c>SpielplanViewModel.SpielmengeBearbeitenAsync</c>.</summary>
    public void RundeSimulieren(string turnier, string runde) =>
        Ausfuehren(async sp =>
        {
            var (instanz, rundeEntitaet) = await RundeLadenAsync(sp, turnier, runde);
            await sp.GetRequiredService<SimulationsService>().RundeSimulierenAsync(rundeEntitaet.Id);
            await sp.GetRequiredService<FinaleAutomatik>().AbgleichenAsync(instanz.Id);
            await sp.GetRequiredService<TurnierBaumService>().NachSpielplanAenderungAktualisierenAsync(instanz.Id);
        });

    // ── Bausteine ─────────────────────────────────────────────────────────────

    private static async Task<(TurnierInstanz Instanz, TurnierRunde Runde)> RundeLadenAsync(
        IServiceProvider sp, string turnier, string runde)
    {
        var instanzService = sp.GetRequiredService<TurnierInstanzService>();
        var gefunden = (await instanzService.AlleAbrufenAsync()).Single(i => i.Name == turnier);
        var instanz = await instanzService.FindenNachIdMitRundenAsync(gefunden.Id)
            ?? throw new InvalidOperationException($"Turnier '{turnier}' fehlt.");
        return (instanz, instanz.Runden.Single(r => r.Name == runde));
    }

    /// <summary>Wie <c>LostopfArbeitsbereichViewModel.LostoepfeNachRanglisteBefuellenAsync</c>: verfügbar ist, wer noch in
    /// keinem Topf liegt (bei Turnieren mit Quoten nur der Teilnehmerpool, #576).</summary>
    private static async Task ToepfeBefuellenAsync(IServiceProvider sp, int auslosungId, int ranglisteId)
    {
        var service = sp.GetRequiredService<AuslosungService>();
        var detail = await service.FindenNachIdAsync(auslosungId) ?? throw new InvalidOperationException("Auslosung fehlt.");
        var instanz = await sp.GetRequiredService<TurnierInstanzService>().FindenNachIdMitRundenAsync(detail.TurnierInstanzId)
            ?? throw new InvalidOperationException("Turnier fehlt.");
        var alle = (await sp.GetRequiredService<AuslosungsTeilnehmerpool>().ErmittelnAsync(detail, instanz, [.. instanz.Runden])).Teilnehmer;

        var eintraege = detail.Lostoepfe.SelectMany(l => l.Eintraege).ToList();
        var inToepfen = eintraege.Where(e => e.MannschaftId.HasValue).Select(e => e.MannschaftId!.Value).ToHashSet();
        var platzhalterInToepfen = eintraege.Where(e => e.PlatzhalterName != null).Select(e => e.PlatzhalterName!).ToHashSet();

        var pool = await sp.GetRequiredService<TeilnehmerpoolVorbelegung>().LadenAsync(detail, alle, ranglisteId);
        var poolIds = pool?.Vorschlagen(inToepfen);
        var verfuegbar = alle
            .Where(t => poolIds is null || t.MannschaftId is int id && poolIds.Contains(id))
            .Where(t => t.MannschaftId.HasValue ? !inToepfen.Contains(t.MannschaftId.Value) : !platzhalterInToepfen.Contains(t.Name))
            .OrderBy(t => t.SortierName)
            .ToList();

        if (await sp.GetRequiredService<LostopfBefuellung>().NachRanglisteBefuellenAsync(detail, ranglisteId, verfuegbar) is { } fehler)
            throw new InvalidOperationException($"Töpfe befüllen: {fehler}");
    }

    /// <summary>Ein Scope je Vorgang; die Tests sind synchron (FlaUI), die Dienste asynchron.</summary>
    private void Ausfuehren(Func<IServiceProvider, Task> vorgang, [System.Runtime.CompilerServices.CallerMemberName] string name = "")
    {
        var uhr = System.Diagnostics.Stopwatch.StartNew();
        using var scope = _dienste.CreateScope();
        vorgang(scope.ServiceProvider).GetAwaiter().GetResult();
        // Dauer ins Testergebnis: Der Aufbau soll deutlich schneller sein als der Klickweg, das belegen diese Zeilen
        TestContext.Current.TestOutputHelper?.WriteLine($"Aufbau {name}: {uhr.ElapsedMilliseconds} ms");
    }
}
