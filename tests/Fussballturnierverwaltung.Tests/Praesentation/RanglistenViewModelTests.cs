using FluentAssertions;
using Fussballturnierverwaltung.Application.Ranglisten;
using Fussballturnierverwaltung.Application.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Ranglisten;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Ranglisten-Editor ohne Oberfläche (#785): Abschnitte der Ligapyramide, Art der Rangliste und
/// „Abbrechen“. Gespeichertes und die Bindungen prüft <c>RanglistenPflegeTests</c>.</summary>
public class RanglistenViewModelTests
{
    private const string MANNSCHAFTEN = "Testrangliste Nationen";
    private const string LAENDER = "Testrangliste Länder";
    private static readonly string[] _nationen = ["Spanien", "Frankreich", "England", "Portugal", "Belgien"];
    private static readonly string[] _laender = ["England", "Italien", "Spanien"];

    [Fact]
    public async Task Oeffnen_VersorgtListeEintraegeUndLigapyramideAusDenselbenDaten()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteAsync(umgebung);
        umgebung.Vorbereiten(ctx => ctx.Mannschaften.Add(new Mannschaft
            { Name = "Auswahl", Kurzname = "AUS", Mannschaftsart = Mannschaftsart.Nationalmannschaft, Land = ctx.Laender.Single(l => l.Name == "Italien") }));
        await seite.AktivierenAsync();

        seite.IstLadend.Should().BeFalse();
        seite.Ranglisten.Select(r => r.Name).Should().BeEquivalentTo(MANNSCHAFTEN, LAENDER);
        seite.Eintragsliste.VerbandFilterOptionen.Skip(1).Select(o => o.Anzeige).Should().Equal("UEFA");
        seite.NeuCommand.Execute(null);
        Vorschlaege(seite.Eintragsliste.Hinzufuegen).Should().BeEquivalentTo(_nationen.Append("Auswahl"));
        Vorschlaege(seite.Ligapyramide.Pokalsieger).Should().BeEquivalentTo(_nationen, "Pokalsieger ist ein Verein, keine Nationalmannschaft");
        seite.Art = RanglistenArt.Laender;
        Vorschlaege(seite.Eintragsliste.Hinzufuegen).Should().BeEquivalentTo(_nationen.Append("Italien"));
    }

    [Fact]
    public async Task Oeffnen_ScheitertDieLetzteAbfrage_IstDieSeiteNichtMehrAmLaden()
    {
        using var umgebung = new ViewModelUmgebung(dienste =>
            dienste.AddScoped(_ => AusfallendeAbfrage.Als<ILandRepository>()));
        var seite = umgebung.Erzeugen<RanglistenViewModel>();

        await seite.Invoking(s => s.AktivierenAsync())
            .Should().ThrowAsync<InvalidOperationException>().WithMessage(AusfallendeAbfrage.MELDUNG);

        seite.IstLadend.Should().BeFalse();
        seite.Ranglisten.Should().BeEmpty();
    }

    [Fact]
    public async Task Abschnitte_TeilenDieListe_UndUngueltigeSperrenDasSpeichern()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteAsync(umgebung);
        Waehlen(seite, MANNSCHAFTEN);
        var pyramide = seite.Ligapyramide;

        pyramide.AbschnittHinzufuegenCommand.Execute(null);

        pyramide.Fehler.Select(f => f.Text).Should().Equal("Abschnitt 1: Name fehlt.");
        seite.SpeichernCommand.CanExecute(null).Should().BeFalse("ein Abschnitt hat keinen Namen");

        pyramide.Abschnitte[0].Name = "Oben";
        pyramide.Abschnitte[0].BisPlatz = 2;
        pyramide.AbschnittHinzufuegenCommand.Execute(null);
        pyramide.Abschnitte[1].Name = "Unten";

        pyramide.Abschnitte.Select(a => (a.VonPlatz, a.BisPlatz, a.Spielklasse)).Should().Equal((1, 2.0, 1.0), (3, 5.0, 2.0));
        Baender(seite).Should().Equal("Oben · Spielklasse 1", null, "Unten · Spielklasse 2", null, null);
        seite.SpeichernCommand.CanExecute(null).Should().BeTrue();

        pyramide.Abschnitte[1].BisPlatz = 2;

        const string NICHT_AUFSTEIGEND = "Abschnitt „Unten“: „bis Platz“ muss größer sein als beim Abschnitt davor (2).";
        pyramide.Fehler.Select(f => f.Text).Should().Equal(NICHT_AUFSTEIGEND);
        pyramide.Abschnitte[0].Meldungen.Should().BeEmpty();
        pyramide.Abschnitte[1].Meldungen.Should().ContainSingle();
        seite.SpeichernCommand.CanExecute(null).Should().BeFalse("„bis Platz“ steigt nicht");

        pyramide.Abschnitte[1].BisPlatz = 7;
        pyramide.Abschnitte[1].Spielklasse = 3;

        pyramide.Fehler.Should().BeEmpty();
        pyramide.Hinweis.Should().Be("Der letzte Abschnitt reicht bis Platz 7, die Rangliste hat 5 Einträge.");
        Baender(seite).Should().Equal("Oben · Spielklasse 1", null, "Unten · Spielklasse 3", null, null);
        seite.SpeichernCommand.CanExecute(null).Should().BeTrue("der Überhang ist erlaubt");
    }

    [Fact]
    public async Task Art_WaehlbarSolangeDieListeLeerIst_UndFestNachDemSpeichern()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteAsync(umgebung);
        seite.NeuCommand.Execute(null);
        seite.Art.Should().Be(RanglistenArt.Mannschaften);
        seite.ArtWaehlbar.Should().BeTrue("die Liste ist leer");
        seite.MitLigapyramide.Should().BeTrue();

        seite.ArtAuswahl = RanglistenArtOption.Fuer(RanglistenArt.Laender);
        seite.Name = "Neue Länderwertung";

        seite.Eintragsliste.SpaltenKopf.Should().Be("Land");
        seite.MitLigapyramide.Should().BeFalse("Länder haben keine Ligapyramide");

        await HinzufuegenAsync(seite, "Italien");
        seite.ArtWaehlbar.Should().BeFalse("mit einem Eintrag ist die Art gesperrt");

        seite.Eintragsliste.MarkierungSetzen(seite.Eintragsliste.Eintraege);
        seite.Eintragsliste.EintraegeEntfernenCommand.Execute(null);
        seite.ArtWaehlbar.Should().BeTrue("nach dem Entfernen des letzten Eintrags ist die Art wieder frei");

        await HinzufuegenAsync(seite, "Italien");
        await seite.SpeichernCommand.ExecuteAsync(null);

        seite.Fehlermeldung.Should().BeNull();
        seite.Art.Should().Be(RanglistenArt.Laender);
        Namen(seite).Should().Equal("Italien");
        seite.ArtWaehlbar.Should().BeFalse("nach dem Speichern ist die Art fest");
    }

    [Fact]
    public async Task WechselZwischenArten_IstKeineAenderung_UndAbbrechenStelltWiederHer()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteAsync(umgebung);

        Waehlen(seite, LAENDER);
        seite.Art.Should().Be(RanglistenArt.Laender);
        seite.MitLigapyramide.Should().BeFalse();
        Namen(seite).Should().Equal(_laender);
        seite.SpeichernCommand.CanExecute(null).Should().BeFalse("das Laden ist keine Änderung");

        Waehlen(seite, MANNSCHAFTEN);
        seite.Art.Should().Be(RanglistenArt.Mannschaften);
        seite.MitLigapyramide.Should().BeTrue();
        seite.Eintragsliste.SpaltenKopf.Should().Be("Mannschaft");
        Namen(seite).Should().Equal(_nationen);
        seite.SpeichernCommand.CanExecute(null).Should().BeFalse("das Laden ist keine Änderung");

        Waehlen(seite, LAENDER);
        seite.Eintragsliste.MarkierungSetzen(seite.Eintragsliste.Eintraege.Where(e => e.Name == "Italien"));
        seite.Eintragsliste.EintraegeEntfernenCommand.Execute(null);
        Namen(seite).Should().Equal("England", "Spanien");
        seite.SpeichernCommand.CanExecute(null).Should().BeTrue();

        seite.AbbrechenCommand.Execute(null);

        Namen(seite).Should().Equal(_laender);
        seite.SpeichernCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task Speichern_OhneName_WirdAbgelehnt()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteAsync(umgebung);
        seite.NeuCommand.Execute(null);

        await seite.SpeichernCommand.ExecuteAsync(null);

        seite.Fehlermeldung.Should().Contain("Name darf nicht leer sein");
        seite.SpeichernCommand.CanExecute(null).Should().BeTrue("die Eingabe ist noch nicht gespeichert");
        umgebung.Kontext.Ranglisten.Should().HaveCount(2);
    }

    [Fact]
    public async Task Speichern_Neu_WaehltDenDatensatzUndFuelltDasFormularNeu()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteAsync(umgebung);
        seite.NeuCommand.Execute(null);
        seite.Name = "  Neue Wertung  ";
        seite.Quelle = " Quelle ";
        seite.Datum = new DateTimeOffset(2025, 6, 30, 0, 0, 0, TimeSpan.Zero);
        await HinzufuegenAsync(seite, "Spanien");
        seite.Ligapyramide.AbschnittHinzufuegenCommand.Execute(null);
        seite.Ligapyramide.Abschnitte[0].Name = "Oben";
        seite.Ligapyramide.Profigrenze = 1;
        var pokalsiegerId = umgebung.Kontext.Mannschaften.Single(m => m.Name == "Belgien").Id;
        seite.Ligapyramide.PokalsiegerId = pokalsiegerId;

        await seite.SpeichernCommand.ExecuteAsync(null);

        seite.Fehlermeldung.Should().BeNull();
        seite.Ausgewaehltes!.Name.Should().Be("Neue Wertung");
        seite.IstNeuModus.Should().BeFalse();
        (seite.Name, seite.Quelle).Should().Be(("Neue Wertung", "Quelle"));
        DateOnly.FromDateTime(seite.Datum.GetValueOrDefault().Date).Should().Be(new DateOnly(2025, 6, 30));
        Namen(seite).Should().Equal("Spanien");
        Baender(seite).Should().Equal("Oben · Spielklasse 1");
        seite.Ligapyramide.ProfigrenzeOderNull().Should().Be(1);
        seite.Ligapyramide.PokalsiegerId.Should().Be(pokalsiegerId);
        seite.SpeichernCommand.CanExecute(null).Should().BeFalse("nach dem Speichern ist nichts geändert");
    }

    [Theory]
    [InlineData(MANNSCHAFTEN)]
    [InlineData(LAENDER)]
    public async Task Speichern_Aendern_BehaeltDieAuswahlUndFuelltDasFormularNeu(string liste)
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await SeiteAsync(umgebung);
        Waehlen(seite, liste);
        var id = seite.Ausgewaehltes?.Id;
        var namen = Namen(seite).ToList();
        seite.Name = liste + "  ";
        seite.Quelle = " Neu ";
        seite.Eintragsliste.Eintraege[0].PunkteText = "1500";

        await seite.SpeichernCommand.ExecuteAsync(null);

        seite.Fehlermeldung.Should().BeNull();
        seite.Ausgewaehltes?.Id.Should().Be(id);
        (seite.Name, seite.Quelle).Should().Be((liste, "Neu"));
        Namen(seite).Should().Equal(namen);
        RanglistenPunkte.Lesen(seite.Eintragsliste.Eintraege[0].PunkteText, seite.Art).Should().Be(1500);
        seite.SpeichernCommand.CanExecute(null).Should().BeFalse("nach dem Speichern ist nichts geändert");
    }

    /// <summary>Fünf Nationalmannschaften und drei Länder, je eine Rangliste darüber.</summary>
    private static async Task<RanglistenViewModel> SeiteAsync(ViewModelUmgebung umgebung)
    {
        umgebung.Vorbereiten(ctx =>
        {
            var verband = new Verband { Name = "UEFA", Kurzname = "UEFA" };
            var laender = _nationen.Append("Italien")
                .ToDictionary(n => n, n => new Land { Name = n, Kurzname = n[..3], FifaCode = n[..3].ToUpperInvariant(), Verband = verband });
            ctx.Laender.AddRange(laender.Values);

            var mannschaften = ViewModelTestdaten.RanglisteAnlegen(ctx, MANNSCHAFTEN, RanglistenArt.Mannschaften);
            foreach (var (nation, i) in _nationen.Select((n, i) => (n, i)))
                mannschaften.Eintraege.Add(new RanglistenEintrag
                    { Rang = i + 1, Mannschaft = new Mannschaft { Name = nation, Kurzname = nation[..3], Land = laender[nation] } });

            var wertung = ViewModelTestdaten.RanglisteAnlegen(ctx, LAENDER, RanglistenArt.Laender);
            foreach (var (land, i) in _laender.Select((n, i) => (n, i)))
                wertung.LandEintraege.Add(new LandRanglistenEintrag { Rang = i + 1, Land = laender[land] });
        });
        var seite = umgebung.Erzeugen<RanglistenViewModel>();
        await seite.AktivierenAsync();
        return seite;
    }

    private static void Waehlen(RanglistenViewModel seite, string name) =>
        seite.Ausgewaehltes = seite.Ranglisten.Single(r => r.Name == name);

    private static Task HinzufuegenAsync(RanglistenViewModel seite, string name)
    {
        var suche = seite.Eintragsliste.Hinzufuegen;
        return suche.WaehlenAsync(suche.Vorschlaege.Single(v => v.Name == name));
    }

    private static IEnumerable<string> Vorschlaege(MannschaftsfilterViewModel suche) => suche.Vorschlaege.Select(v => v.Name);

    private static IEnumerable<string> Namen(RanglistenViewModel seite) => seite.Eintragsliste.Eintraege.Select(e => e.Name);

    private static IEnumerable<string?> Baender(RanglistenViewModel seite) =>
        seite.Eintragsliste.Eintraege.Select(e => e.AbschnittBeginn);
}
