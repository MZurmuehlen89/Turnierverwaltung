using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Zustandslogik der Seite Länder &amp; Verbände ohne Oberfläche (#782): Pflichtfelder sperren Speichern und
/// melden den Fehler am Feld, Löschen erst nach Bestätigung, ein Verband mit Land nennt den Grund statt zu fragen.
/// Speichern mit Neuladen und die Eindeutigkeit der Kürzel bleiben dem GUI-Szenario mit PostgreSQL.</summary>
public class LaenderUndVerbaendeViewModelTests
{
    private const string VERBAND = "UEFA";

    [Fact]
    public async Task Land_OhneFifaCode_SperrtSpeichernBisErEingetragenIst()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteOeffnenAsync(umgebung);
        var laender = seite.LandEditor;

        laender.NeuCommand.Execute(null);
        laender.Name = "Atlantis";
        laender.Kurzname = "AT";

        laender.Fehler.Select(f => (f.Text, f.Feld)).Should().Equal(("FIFA-Code darf nicht leer sein.", "FifaCode"));
        laender.SpeichernCommand.CanExecute(null).Should().BeFalse("der FIFA-Code fehlt");

        laender.FifaCode = "9AT";

        laender.Fehler.Should().BeEmpty();
        laender.SpeichernCommand.CanExecute(null).Should().BeTrue("die Eingabe ist jetzt gültig");
    }

    [Fact]
    public async Task Verband_OhneNamen_SperrtSpeichernUndMarkiertDenNamen()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteOeffnenAsync(umgebung);
        var verbaende = seite.VerbandEditor;

        verbaende.NeuCommand.Execute(null);
        verbaende.Kurzname = "XY";

        verbaende.Fehler.Select(f => (f.Text, f.Feld)).Should().Equal(("Verbandsname darf nicht leer sein.", "Name"));
        verbaende.SpeichernCommand.CanExecute(null).Should().BeFalse("der Name fehlt");
    }

    [Fact]
    public async Task Verband_MitLand_LoeschenNenntDenGrundOhneRueckfrage()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteOeffnenAsync(umgebung, mitLand: true);
        var verbaende = seite.VerbandEditor;
        verbaende.AusgewaehlterVerband = verbaende.Verbaende.Single();
        umgebung.Dialog.BestaetigenAntwort = true;

        await verbaende.LoeschenCommand.ExecuteAsync(null);

        verbaende.Fehlermeldung.Should().Be($"Der Verband „{VERBAND}“ kann nicht gelöscht werden. Noch zugeordnet: 1 Land.");
        umgebung.Dialog.Bestaetigungen.Should().BeEmpty("der Grund steht da, ohne erst nachzufragen");
        (await umgebung.Kontext.Verbaende.CountAsync()).Should().Be(1);
    }

    // #838: Umbenennen und Löschen im Reiter Verbände laden die Länder neu, während deren Filter gewählt ist.
    [Fact]
    public async Task Verbandfilter_BleibtBeimUmbenennenGewaehlt_UndFaelltBeimLoeschenAufAlle()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteOeffnenAsync(umgebung);
        var laender = seite.LandEditor;
        var verbaende = seite.VerbandEditor;
        var optionen = laender.VerbandFilterOptionen;
        laender.FilterVerbandOption = optionen.Single(o => o.Anzeige == VERBAND);
        verbaende.AusgewaehlterVerband = verbaende.Verbaende.Single();
        verbaende.Name = "Europa-Verband";

        await verbaende.SpeichernCommand.ExecuteAsync(null);

        laender.VerbandFilterOptionen.Should().BeSameAs(optionen);
        optionen.Select(o => o.Anzeige).Should().Equal("— Alle —", "Europa-Verband");
        laender.FilterVerbandOption.Should().BeSameAs(optionen[1]);

        umgebung.Dialog.BestaetigenAntwort = true;
        await verbaende.LoeschenCommand.ExecuteAsync(null);

        optionen.Select(o => o.Anzeige).Should().Equal("— Alle —");
        laender.FilterVerbandOption.Should().BeSameAs(optionen[0]);
    }

    [Fact]
    public async Task Loeschen_EntferntErstNachBestaetigung()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteOeffnenAsync(umgebung);
        var verbaende = seite.VerbandEditor;
        verbaende.AusgewaehlterVerband = verbaende.Verbaende.Single();

        await verbaende.LoeschenCommand.ExecuteAsync(null);

        verbaende.Verbaende.Should().ContainSingle("ein „Nein“ lässt den Verband stehen");

        umgebung.Dialog.BestaetigenAntwort = true;
        await verbaende.LoeschenCommand.ExecuteAsync(null);

        verbaende.Verbaende.Should().BeEmpty();
        umgebung.Dialog.Bestaetigungen.Should().HaveCount(2);
    }

    // Ohne ListView (Web) wird die Auswahl beim Neuladen nicht geleert, und EF liefert dieselbe Instanz wieder (#818)
    [Fact]
    public async Task Land_AenderungGespeichert_IstNichtsMehrUngespeichert()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteOeffnenAsync(umgebung, mitLand: true);
        var laender = seite.LandEditor;
        laender.AusgewaehltesLand = laender.Laender.Single();
        laender.FifaCode = "deu";

        await laender.SpeichernCommand.ExecuteAsync(null);

        laender.Fehlermeldung.Should().BeNull();
        seite.HatUngespeicherteAenderungen.Should().BeFalse("die Änderung ist gespeichert");
        laender.FifaCode.Should().Be("DEU", "das Formular zeigt, was gespeichert wurde");
    }

    [Fact]
    public async Task Verband_AenderungGespeichert_IstNichtsMehrUngespeichert()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteOeffnenAsync(umgebung);
        var verbaende = seite.VerbandEditor;
        verbaende.AusgewaehlterVerband = verbaende.Verbaende.Single();
        verbaende.Kurzname = "uf";

        await verbaende.SpeichernCommand.ExecuteAsync(null);

        verbaende.Fehlermeldung.Should().BeNull();
        seite.HatUngespeicherteAenderungen.Should().BeFalse("die Änderung ist gespeichert");
    }

    private static async Task<LaenderUndVerbaendeViewModel> SeiteOeffnenAsync(ViewModelUmgebung umgebung, bool mitLand = false)
    {
        umgebung.Vorbereiten(ctx =>
        {
            var verband = new Verband { Name = VERBAND, Kurzname = VERBAND };
            ctx.Verbaende.Add(verband);
            if (mitLand)
                ctx.Laender.Add(new Land { Name = "Deutschland", Kurzname = "D", FifaCode = "GER", Verband = verband });
        });
        var seite = umgebung.Erzeugen<LaenderUndVerbaendeViewModel>();
        await seite.AktivierenAsync();
        return seite;
    }
}
