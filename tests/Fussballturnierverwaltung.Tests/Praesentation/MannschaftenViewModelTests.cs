using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Zustandslogik der Mannschaftspflege ohne Oberfläche (#782): Pflichtfelder, Vorgaben und Rating-Vorschlag
/// der Spielweise (#667, #677, #669), „geändert“ und Löschen nach Bestätigung. Speichern mit Neuladen, Feldmarkierung
/// und Bindungen bleiben den GUI-Szenarien.</summary>
public class MannschaftenViewModelTests
{
    private const string NAME_LEER = "Mannschaftsname darf nicht leer sein.";
    private const string KUERZEL_LEER = "Kürzel darf nicht leer sein.";
    private const string VORSCHLAG = "Vorschlag aus den Ratings: ";
    private const string PASST = "Entspricht dem Vorschlag aus den Ratings.";

    [Fact]
    public async Task Pflichtfelder_SperrenSpeichern_SolangeSieFehlen()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteOeffnenAsync(umgebung);

        seite.NeuCommand.Execute(null);

        seite.FormularFehler.Select(f => (f.Text, f.Feld)).Should().BeEquivalentTo(
            [(NAME_LEER, "Name"), (KUERZEL_LEER, "Kurzname")], "ein leeres Formular meldet beide Pflichtfelder am Feld");
        seite.SpeichernCommand.CanExecute(null).Should().BeFalse();

        seite.Name = "Atlantis";
        seite.Kurzname = "ATL";

        seite.FormularFehler.Should().BeEmpty();
        seite.SpeichernCommand.CanExecute(null).Should().BeTrue();

        seite.Name = "";

        seite.FormularFehler.Select(f => f.Text).Should().Equal(NAME_LEER);
        seite.SpeichernCommand.CanExecute(null).Should().BeFalse();
    }

    /// <summary>Defensiv bleibt auf 70, Normalabstand +2: offensiv 70 → defensiv, 72 → passt, 74 → offensiv.</summary>
    [Fact]
    public async Task NeueMannschaft_StartetNormal_VorschlagFolgtDemOffensivRating_UndLaesstSichUebernehmen()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteOeffnenAsync(umgebung);
        var spielweise = seite.Spielweise;

        seite.NeuCommand.Execute(null);

        (spielweise.Grundausrichtung, spielweise.Flexibilitaet, spielweise.Kondition, spielweise.Nervenstaerke).Should().Be(
            (Grundausrichtung.Ausgeglichen, Flexibilitaet.Normal, Kondition.Normal, Nervenstaerke.Normal));
        spielweise.VorschlagText.Should().Be(VORSCHLAG + "defensiv");
        spielweise.WeichtVomVorschlagAb.Should().BeTrue("dann steht „Übernehmen“ da");

        seite.OffensivRating = 72;
        spielweise.VorschlagText.Should().Be(PASST);
        spielweise.WeichtVomVorschlagAb.Should().BeFalse("ohne Abweichung gibt es nichts zu übernehmen");

        seite.OffensivRating = 74;
        spielweise.VorschlagText.Should().Be(VORSCHLAG + "offensiv");
        spielweise.VorschlagUebernehmenCommand.Execute(null);

        spielweise.Grundausrichtung.Should().Be(Grundausrichtung.Offensiv);
        spielweise.VorschlagText.Should().Be(PASST);
    }

    [Fact]
    public async Task GeladeneMannschaft_IstNichtGeaendert_JedeEigenschaftDerSpielweiseAendertDasFormular()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteOeffnenAsync(umgebung);
        seite.Ausgewaehlte = seite.Mannschaften.Single();

        seite.IsDirty.Should().BeFalse("frisch geladen ist nichts geändert");
        (seite.Spielweise.Kondition, seite.Spielweise.Nervenstaerke).Should().Be((Kondition.Normal, Nervenstaerke.Normal));

        foreach (var knoepfe in new[]
                 {
                     seite.Spielweise.Grundausrichtungen, seite.Spielweise.Flexibilitaeten,
                     seite.Spielweise.Konditionen, seite.Spielweise.Nervenstaerken
                 })
        {
            seite.AbbrechenCommand.Execute(null);
            seite.IsDirty.Should().BeFalse();

            knoepfe[0].IstGewaehlt = true;

            seite.IsDirty.Should().BeTrue("die Wahl von {0} ist eine Änderung", knoepfe[0].AutomationId);
        }
    }

    [Fact]
    public async Task Loeschen_EntferntErstNachBestaetigung()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteOeffnenAsync(umgebung);
        seite.Ausgewaehlte = seite.Mannschaften.Single();

        await seite.LoeschenCommand.ExecuteAsync(null);

        seite.Mannschaften.Should().ContainSingle("ein „Nein“ lässt die Mannschaft stehen");

        umgebung.Dialog.BestaetigenAntwort = true;
        await seite.LoeschenCommand.ExecuteAsync(null);

        seite.Mannschaften.Should().BeEmpty();
        umgebung.Dialog.Bestaetigungen.Should().HaveCount(2);
    }

    /// <summary>Die Seite mit einem Verband, einem Land und einer Mannschaft.</summary>
    // Der Dienst schreibt das Kürzel groß; EF liefert beim Neuladen dieselbe Instanz (#818)
    [Fact]
    public async Task AenderungGespeichert_FormularZeigtDasGespeicherte()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteOeffnenAsync(umgebung);
        seite.Ausgewaehlte = seite.Mannschaften.Single();
        seite.Kurzname = "vfl";
        seite.OffensivRating = seite.MittelfeldRating = seite.DefensivRating = 70; // die Testdaten haben keine
        seite.Heimstaerke = seite.Auswaertsstaerke = 70;

        await seite.SpeichernCommand.ExecuteAsync(null);

        seite.Fehlermeldung.Should().BeNull();
        seite.HatUngespeicherteAenderungen.Should().BeFalse("die Änderung ist gespeichert");
        seite.Kurzname.Should().Be("VFL", "das Formular zeigt, was gespeichert wurde");
    }

    // #838: Eine neu zugewiesene Liste nähme der ComboBox die Anzeige.
    [Fact]
    public async Task Neuladen_ErhaeltFilterwahlUndOptionslisten()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteOeffnenAsync(umgebung);
        var laender = seite.LandFilterOptionen;
        var verbaende = seite.VerbandFilterOptionen;
        using var takt = new SammelKontext();
        seite.FilterLandOption = laender.Single(o => o.Anzeige == "Deutschland");
        takt.AllesAusfuehren();
        seite.FilterVerbandOption = verbaende.Single(o => o.Anzeige == "UEFA");

        await seite.AktivierenAsync(); // derselbe Ladeweg wie nach dem Speichern

        seite.LandFilterOptionen.Should().BeSameAs(laender);
        seite.VerbandFilterOptionen.Should().BeSameAs(verbaende);
        laender.Should().Contain(o => ReferenceEquals(o, seite.FilterLandOption));
        verbaende.Should().Contain(o => ReferenceEquals(o, seite.FilterVerbandOption));
        (seite.FilterLandOption.Anzeige, seite.FilterVerbandOption.Anzeige).Should().Be(("Deutschland", "UEFA"));
    }

    [Fact]
    public async Task Landfilter_BietetNurDessenVerband_UndSetztDenVerbandfilterZurueck()
    {
        using var umgebung = new ViewModelUmgebung();
        umgebung.Vorbereiten(ctx => ctx.Verbaende.Add(new Verband { Name = "CAF", Kurzname = "CAF" }));
        umgebung.Vorbereiten(ctx => ctx.Laender.Add(new Land
        {
            Name = "Ghana", Kurzname = "GH", FifaCode = "GHA", Verband = ctx.Verbaende.Single()
        }));
        var seite = await SeiteOeffnenAsync(umgebung);
        using var takt = new SammelKontext();
        seite.FilterVerbandOption = seite.VerbandFilterOptionen.Single(o => o.Anzeige == "CAF");

        seite.FilterLandOption = seite.LandFilterOptionen.Single(o => o.Anzeige == "Deutschland");
        takt.AllesAusfuehren();

        seite.VerbandFilterOptionen.Select(o => o.Anzeige).Should().Equal("— Alle —", "UEFA");
        seite.FilterVerbandOption!.Anzeige.Should().Be("— Alle —");

        seite.FilterZuruecksetzenCommand.Execute(null);
        takt.AllesAusfuehren();

        seite.VerbandFilterOptionen.Select(o => o.Anzeige).Should().Equal("— Alle —", "CAF", "UEFA");
    }

    private static async Task<MannschaftenViewModel> SeiteOeffnenAsync(ViewModelUmgebung umgebung)
    {
        umgebung.Vorbereiten(ctx =>
        {
            var verband = new Verband { Name = "UEFA", Kurzname = "UEFA" };
            var land = new Land { Name = "Deutschland", Kurzname = "D", FifaCode = "GER", Verband = verband };
            ctx.Mannschaften.Add(new Mannschaft { Name = "VfB Stuttgart", Kurzname = "VFB", Land = land });
        });
        var seite = umgebung.Erzeugen<MannschaftenViewModel>();
        await seite.AktivierenAsync();
        return seite;
    }
}
