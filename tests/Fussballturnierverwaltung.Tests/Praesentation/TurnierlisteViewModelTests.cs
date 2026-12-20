using FluentAssertions;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using static Fussballturnierverwaltung.Tests.Praesentation.ViewModelTestdaten;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>#816, K9: Was der Turnierkopf speichert, gilt ohne Neuwahl im Reiter „Runden“. Ohne ListView, die beim
/// Neuladen die Auswahl leert, liefert EF dieselbe Instanz – die Reiter müssen trotzdem neu laden.</summary>
public class TurnierlisteViewModelTests
{
    [Fact]
    public async Task StatuswechselImKopf_SperrtDieRunden_OhneNeuwahl()
    {
        using var umgebung = new ViewModelUmgebung();
        var turnierliste = await OeffnenAsync(umgebung, ctx => Turnier(ctx, RegelwerkMitVerfahren(ctx, "Standard")));
        var runden = turnierliste.RundenVm;
        runden.NeueRundeCommand.CanExecute(null).Should().BeTrue("davor: geplant");
        var kopf = turnierliste.TurnierkopfVm;

        kopf.Status.Auswahl = kopf.Status.Optionen.Single(o => o.Wert == TurnierStatus.Auslosung);
        await HintergrundAbwartenAsync(turnierliste);

        runden.RundenBearbeitbar.Should().BeFalse();
        runden.NeueRundeCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task GespeichertesStandardRegelwerk_GiltFuerDieKoPruefung_OhneNeuwahl()
    {
        using var umgebung = new ViewModelUmgebung();
        var turnierliste = await OeffnenAsync(umgebung, ctx =>
        {
            RegelwerkMitVerfahren(ctx, "Mit Verfahren");
            var turnier = Turnier(ctx);
            turnier.Runden.Add(new TurnierRunde
            {
                Name = "Halbfinale", Reihenfolge = 1, Rundenart = Rundenart.KoRunde,
                EingangsMannschaftsanzahl = 4, AusgangsMannschaftsanzahl = 2
            });
        });
        var runden = turnierliste.RundenVm;
        runden.RundenFehler.Should().ContainSingle(f => f.Text.Contains("benötigt ein Regelwerk", StringComparison.Ordinal),
            "davor: kein Standard");
        var kopf = turnierliste.TurnierkopfVm;

        kopf.StandardRegelwerk = kopf.StandardRegelwerkOptionen.Single(o => o.Anzeige == "Mit Verfahren");
        await kopf.SpeichernCommand.ExecuteAsync(null);
        kopf.Fehlermeldung.Should().BeNull();
        await HintergrundAbwartenAsync(turnierliste);

        runden.RundenFehler.Should().BeEmpty();
    }

    // ── Bausteine ─────────────────────────────────────────────────────────────

    private static async Task<TurnierlisteViewModel> OeffnenAsync(
        ViewModelUmgebung umgebung, Action<TurnierverwaltungDbContext> anlegen)
    {
        umgebung.Vorbereiten(anlegen);
        umgebung.Erzeugen<AusgewaehlteTurnierInstanzService>().TurnierInstanzId =
            umgebung.Kontext.TurnierInstanzen.Single(i => i.Name == TURNIERNAME).Id;
        var turnierliste = umgebung.Erzeugen<TurnierlisteViewModel>();
        await turnierliste.AktivierenAsync();
        return turnierliste;
    }

    // Wechsel, Neuladen der Liste und der Reiter reihen sich nacheinander hinter denselben Schutz ein.
    private static async Task HintergrundAbwartenAsync(TurnierlisteViewModel turnierliste)
    {
        for (var durchlauf = 0; durchlauf < 5; durchlauf++)
            await turnierliste.TabKoordinator.SequenziellMitDbContextSchutzAsync(() => Task.CompletedTask);
    }
}
