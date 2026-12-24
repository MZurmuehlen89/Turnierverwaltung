using CommunityToolkit.Mvvm.Input;
using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Listenwechsel, Suche und „Neu“ bei ungespeicherten Änderungen in den Stammdaten-Editoren (#812). Die Regelwerke
/// prüft <c>RegelwerkeViewModelTests</c> samt den Fehlerfällen.</summary>
public class ListenwechselEditorTests
{
    private const string ERSTES = "Erstes";
    private const string ZWEITES = "Zweites";
    private const string GEAENDERT = "Geändert";

    public static TheoryData<string> Editoren => ["Mannschaften", "Ranglisten", "Länder", "Verbände"];

    [Theory]
    [MemberData(nameof(Editoren))]
    public async Task Abbrechen_LaesstAuswahlUndEingabeStehen(string art)
    {
        using var umgebung = new ViewModelUmgebung();
        var editor = await MitAenderungAmErstenAsync(umgebung, art);

        editor.Waehlen(ZWEITES);

        editor.Gewaehlt().Should().Be(ERSTES);
        editor.Name().Should().Be(GEAENDERT);
        editor.Ungespeichert().Should().BeTrue();
        umgebung.Dialog.Rueckfragen.Should().Be(1);
    }

    [Theory]
    [MemberData(nameof(Editoren))]
    public async Task Verwerfen_ZeigtDenNeuenEintrag(string art)
    {
        using var umgebung = new ViewModelUmgebung();
        var editor = await MitAenderungAmErstenAsync(umgebung, art);
        umgebung.Dialog.UngespeichertAntwort = UngespeichertAntwort.Verwerfen;

        editor.Waehlen(ZWEITES);

        editor.Gewaehlt().Should().Be(ZWEITES);
        editor.Name().Should().Be(ZWEITES);
        editor.Ungespeichert().Should().BeFalse();
        editor.Namen().Should().BeEquivalentTo(ERSTES, ZWEITES);
    }

    [Theory]
    [MemberData(nameof(Editoren))]
    public async Task Speichern_SpeichertUndZeigtDenNeuenEintrag(string art)
    {
        using var umgebung = new ViewModelUmgebung();
        var editor = await MitAenderungAmErstenAsync(umgebung, art);
        umgebung.Dialog.UngespeichertAntwort = UngespeichertAntwort.Speichern;

        editor.Waehlen(ZWEITES);

        editor.Fehlermeldung().Should().BeNull();
        editor.Namen().Should().BeEquivalentTo(GEAENDERT, ZWEITES);
        editor.Gewaehlt().Should().Be(ZWEITES);
        editor.Name().Should().Be(ZWEITES);
        editor.Ungespeichert().Should().BeFalse();
    }

    [Theory]
    [MemberData(nameof(Editoren))]
    public async Task OhneAenderungen_FragtNicht(string art)
    {
        using var umgebung = new ViewModelUmgebung();
        var editor = await OeffnenAsync(umgebung, art);

        editor.Waehlen(ERSTES);
        editor.Waehlen(ZWEITES);
        editor.Waehlen(ERSTES);

        umgebung.Dialog.Rueckfragen.Should().Be(0);
        editor.Name().Should().Be(ERSTES);
        editor.Ungespeichert().Should().BeFalse("das Laden ist keine Änderung");
    }

    // Die ListView leert die Auswahl, wenn die Suche den Eintrag ausblendet
    [Theory]
    [MemberData(nameof(Editoren))]
    public async Task GeleerteAuswahl_FormularBleibtUndSpeichernTrifftDenEintrag(string art)
    {
        using var umgebung = new ViewModelUmgebung();
        var editor = await MitAenderungAmErstenAsync(umgebung, art);

        editor.AuswahlLeeren();

        editor.Name().Should().Be(GEAENDERT);
        umgebung.Dialog.Rueckfragen.Should().Be(0);

        await editor.Speichern.ExecuteAsync(null);

        editor.Fehlermeldung().Should().BeNull();
        editor.Namen().Should().BeEquivalentTo(GEAENDERT, ZWEITES);
        editor.Ungespeichert().Should().BeFalse();
    }

    [Theory]
    [MemberData(nameof(Editoren))]
    public async Task Neu_FragtBeiAenderungen_AbbrechenLaesstAllesStehen(string art)
    {
        using var umgebung = new ViewModelUmgebung();
        var editor = await MitAenderungAmErstenAsync(umgebung, art);

        editor.Neu.Execute(null);

        umgebung.Dialog.Rueckfragen.Should().Be(1);
        editor.Gewaehlt().Should().Be(ERSTES);
        editor.Name().Should().Be(GEAENDERT);

        umgebung.Dialog.UngespeichertAntwort = UngespeichertAntwort.Verwerfen;
        editor.Neu.Execute(null);

        editor.Gewaehlt().Should().BeNull();
        editor.Name().Should().BeEmpty();
    }

    /// <summary>Speichern in einem Reiter lädt beide Listen neu; die ListView des anderen leert dabei ihre Auswahl.</summary>
    [Fact]
    public async Task LaenderUndVerbaende_SpeichernImEinenReiter_LaesstDenAnderenStehen()
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await LaenderSeiteAsync(umgebung);
        var laender = seite.LandEditor;
        var verbaende = seite.VerbandEditor;
        laender.AusgewaehltesLand = laender.Laender.Single(l => l.Name == ERSTES);
        verbaende.AusgewaehlterVerband = verbaende.Verbaende.Single(v => v.Name == ERSTES);
        laender.Name = "Land neu";
        verbaende.Name = "Verband neu";
        verbaende.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(verbaende.Verbaende)) verbaende.AusgewaehlterVerband = null;
        };

        await laender.SpeichernCommand.ExecuteAsync(null);

        laender.Fehlermeldung.Should().BeNull();
        verbaende.Name.Should().Be("Verband neu");
        verbaende.HatUngespeicherteAenderungen.Should().BeTrue();

        await verbaende.SpeichernCommand.ExecuteAsync(null);

        verbaende.Verbaende.Select(v => v.Name).Should().Contain("Verband neu");
        verbaende.HatUngespeicherteAenderungen.Should().BeFalse();
        umgebung.Dialog.Rueckfragen.Should().Be(0);
    }

    /// <summary>Beim Neuladen schreibt jede ComboBox <c>null</c> zurück, sobald ihre Einträge ersetzt werden – vor der
    /// ListView. Das offene Formular des anderen Reiters behält seine Auswahl, das unveränderte wird nicht „geändert“.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LaenderUndVerbaende_GeleerteComboBoxen_AndererReiterBehaeltSeinenStand(bool geaendert)
    {
        using var umgebung = new ViewModelUmgebung();
        var seite = await LaenderSeiteAsync(umgebung);
        var laender = seite.LandEditor;
        var verbaende = seite.VerbandEditor;
        laender.AusgewaehltesLand = laender.Laender.Single(l => l.Name == ERSTES);
        verbaende.AusgewaehlterVerband = verbaende.Verbaende.Single(v => v.Name == ERSTES);
        if (geaendert) laender.Name = "Land neu";
        var verbandId = laender.Verband!.Id;
        verbaende.Name = "Verband neu";
        laender.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(laender.RanglistenOptionen)) laender.Rangliste = null!;
            if (e.PropertyName == nameof(laender.Verbaende)) laender.Verband = null;
            if (e.PropertyName == nameof(laender.Laender)) laender.AusgewaehltesLand = null;
        };

        await verbaende.SpeichernCommand.ExecuteAsync(null);

        laender.HatUngespeicherteAenderungen.Should().Be(geaendert);
        laender.FormularAktiv.Should().Be(geaendert, "ohne Änderungen leert die Liste das Formular wie bisher");
        if (!geaendert) return;
        laender.Name.Should().Be("Land neu");
        laender.Verband!.Id.Should().Be(verbandId);
        laender.Rangliste.Should().Be(RanglistenOption.Keine);
        laender.SpeichernCommand.CanExecute(null).Should().BeTrue();
    }

    // ── Die Editoren unter einer gemeinsamen Sicht ────────────────────────────

    private sealed record Editor(
        Action<string> Waehlen, Action AuswahlLeeren, Func<string?> Gewaehlt, Func<string> Name, Action<string> Benennen,
        Func<bool> Ungespeichert, IAsyncRelayCommand Speichern, System.Windows.Input.ICommand Neu, Func<IEnumerable<string>> Namen,
        Func<string?> Fehlermeldung);

    private static async Task<Editor> MitAenderungAmErstenAsync(ViewModelUmgebung umgebung, string art)
    {
        var editor = await OeffnenAsync(umgebung, art);
        editor.Waehlen(ERSTES);
        editor.Benennen(GEAENDERT);
        return editor;
    }

    private static Task<Editor> OeffnenAsync(ViewModelUmgebung umgebung, string art) => art switch
    {
        "Mannschaften" => MannschaftenAsync(umgebung),
        "Ranglisten" => RanglistenAsync(umgebung),
        "Länder" => LaenderAsync(umgebung),
        _ => VerbaendeAsync(umgebung),
    };

    private static async Task<Editor> MannschaftenAsync(ViewModelUmgebung umgebung)
    {
        umgebung.Vorbereiten(ctx =>
        {
            var verband = new Verband { Name = "UEFA", Kurzname = "UEFA" };
            var land = new Land { Name = "Deutschland", Kurzname = "D", FifaCode = "GER", Verband = verband };
            foreach (var (name, kurz) in new[] { (ERSTES, "ERS"), (ZWEITES, "ZWE") })
                ctx.Mannschaften.Add(new Mannschaft
                {
                    Name = name, Kurzname = kurz, Land = land, OffensivRating = 70, MittelfeldRating = 70,
                    DefensivRating = 70, Heimstaerke = 70, Auswaertsstaerke = 70
                });
        });
        var seite = umgebung.Erzeugen<MannschaftenViewModel>();
        await seite.AktivierenAsync();
        return new(
            n => seite.Ausgewaehlte = seite.Mannschaften.Single(m => m.Name == n), () => seite.Ausgewaehlte = null,
            () => seite.Ausgewaehlte?.Name, () => seite.Name, n => seite.Name = n,
            () => seite.HatUngespeicherteAenderungen, seite.SpeichernCommand, seite.NeuCommand,
            () => seite.Mannschaften.Select(m => m.Name), () => seite.Fehlermeldung);
    }

    private static async Task<Editor> RanglistenAsync(ViewModelUmgebung umgebung)
    {
        umgebung.Vorbereiten(ctx =>
        {
            ViewModelTestdaten.RanglisteAnlegen(ctx, ERSTES, RanglistenArt.Mannschaften);
            ViewModelTestdaten.RanglisteAnlegen(ctx, ZWEITES, RanglistenArt.Mannschaften);
        });
        var seite = umgebung.Erzeugen<RanglistenViewModel>();
        await seite.AktivierenAsync();
        return new(
            n => seite.Ausgewaehltes = seite.Ranglisten.Single(r => r.Name == n), () => seite.Ausgewaehltes = null,
            () => seite.Ausgewaehltes?.Name, () => seite.Name, n => seite.Name = n,
            () => seite.HatUngespeicherteAenderungen, seite.SpeichernCommand, seite.NeuCommand,
            () => seite.Ranglisten.Select(r => r.Name), () => seite.Fehlermeldung);
    }

    private static async Task<LaenderUndVerbaendeViewModel> LaenderSeiteAsync(ViewModelUmgebung umgebung)
    {
        umgebung.Vorbereiten(ctx =>
        {
            var erster = new Verband { Name = ERSTES, Kurzname = "ERS" };
            var zweiter = new Verband { Name = ZWEITES, Kurzname = "ZWE" };
            ctx.Verbaende.AddRange(erster, zweiter);
            ctx.Laender.AddRange(
                new Land { Name = ERSTES, Kurzname = "E", FifaCode = "ERS", Verband = erster },
                new Land { Name = ZWEITES, Kurzname = "Z", FifaCode = "ZWE", Verband = erster });
        });
        var seite = umgebung.Erzeugen<LaenderUndVerbaendeViewModel>();
        await seite.AktivierenAsync();
        return seite;
    }

    private static async Task<Editor> LaenderAsync(ViewModelUmgebung umgebung)
    {
        var seite = (await LaenderSeiteAsync(umgebung)).LandEditor;
        return new(
            n => seite.AusgewaehltesLand = seite.Laender.Single(l => l.Name == n), () => seite.AusgewaehltesLand = null,
            () => seite.AusgewaehltesLand?.Name, () => seite.Name, n => seite.Name = n,
            () => seite.HatUngespeicherteAenderungen, seite.SpeichernCommand, seite.NeuCommand,
            () => seite.Laender.Select(l => l.Name), () => seite.Fehlermeldung);
    }

    private static async Task<Editor> VerbaendeAsync(ViewModelUmgebung umgebung)
    {
        var seite = (await LaenderSeiteAsync(umgebung)).VerbandEditor;
        return new(
            n => seite.AusgewaehlterVerband = seite.Verbaende.Single(v => v.Name == n),
            () => seite.AusgewaehlterVerband = null,
            () => seite.AusgewaehlterVerband?.Name, () => seite.Name, n => seite.Name = n,
            () => seite.HatUngespeicherteAenderungen, seite.SpeichernCommand, seite.NeuCommand,
            () => seite.Verbaende.Select(v => v.Name), () => seite.Fehlermeldung);
    }
}
