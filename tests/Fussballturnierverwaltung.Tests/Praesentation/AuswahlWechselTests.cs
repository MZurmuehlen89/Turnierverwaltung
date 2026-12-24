using CommunityToolkit.Mvvm.Input;
using FluentAssertions;
using Fussballturnierverwaltung.Domain;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Der Auswahlwechsel mit Rückfrage der Stammdaten-Editoren (#812), ohne Editor.</summary>
public class AuswahlWechselTests
{
    [Fact]
    public void OhneAenderungen_WirdSofortGefuellt_AuchMitNull()
    {
        var editor = new Editor();

        editor.Waehlen(1);
        editor.Waehlen(null);

        editor.Gefuellt.Should().Equal(1, null);
        editor.Dialog.Rueckfragen.Should().Be(0);
    }

    [Fact]
    public void Abbrechen_SetztDieAuswahlZurueck_UndFuelltNicht()
    {
        var editor = Editor.MitAenderungen();

        editor.Waehlen(2);

        editor.Dialog.Rueckfragen.Should().Be(1);
        editor.Auswahl!.Id.Should().Be(1);
        editor.Gefuellt.Should().Equal(1);
        editor.Ungespeichert.Should().BeTrue();
    }

    [Fact]
    public void Verwerfen_ZeigtDenNeuenEintrag()
    {
        var editor = Editor.MitAenderungen();
        editor.Dialog.UngespeichertAntwort = UngespeichertAntwort.Verwerfen;

        editor.Waehlen(2);

        editor.Auswahl!.Id.Should().Be(2);
        editor.Gefuellt.Should().Equal(1, 2);
    }

    [Fact]
    public void Speichern_SpeichertZuerst_UndSuchtDasZielInDerNeuenListe()
    {
        var editor = Editor.MitAenderungen();
        editor.Dialog.UngespeichertAntwort = UngespeichertAntwort.Speichern;

        editor.Waehlen(2);

        editor.Gespeichert.Should().Be(1);
        editor.Auswahl.Should().BeSameAs(editor.Liste.Single(e => e.Id == 2), "die Liste wurde neu geladen");
        editor.Gefuellt.Should().Equal(1, 1, 2);
    }

    [Fact]
    public void SpeichernScheitert_AuswahlBleibt()
    {
        var editor = Editor.MitAenderungen();
        editor.Dialog.UngespeichertAntwort = UngespeichertAntwort.Speichern;
        editor.SpeichernScheitert = true;

        editor.Waehlen(2);

        editor.Auswahl!.Id.Should().Be(1);
        editor.Ungespeichert.Should().BeTrue();
    }

    [Fact]
    public void SpeichernGesperrt_AuswahlBleibt()
    {
        var editor = Editor.MitAenderungen();
        editor.Dialog.UngespeichertAntwort = UngespeichertAntwort.Speichern;
        editor.SpeichernGesperrt = true;

        editor.Waehlen(2);

        editor.Gespeichert.Should().Be(0);
        editor.Auswahl!.Id.Should().Be(1);
    }

    [Fact]
    public void GeleerteAuswahlUndErneuteWahl_LassenDasFormularStehen()
    {
        var editor = Editor.MitAenderungen();

        editor.Waehlen(null);
        editor.Waehlen(1);

        editor.Dialog.Rueckfragen.Should().Be(0);
        editor.Gefuellt.Should().Equal(1);
    }

    [Theory]
    [InlineData(UngespeichertAntwort.Abbrechen, 1)]
    [InlineData(UngespeichertAntwort.Verwerfen, 2)]
    public async Task ZweiterWechselWaehrendDerRueckfrage_GiltNicht(UngespeichertAntwort antwort, int erwartet)
    {
        var editor = Editor.MitAenderungen();
        var rueckfrage = new TaskCompletionSource<UngespeichertAntwort>();
        editor.Dialog.OffeneRueckfrage = rueckfrage;

        editor.Waehlen(2);
        editor.Waehlen(3);
        (await editor.Wechsel.KlaerenAsync()).Should().BeFalse("es wird schon gefragt");
        rueckfrage.SetResult(antwort);

        editor.Dialog.Rueckfragen.Should().Be(1);
        editor.Auswahl!.Id.Should().Be(erwartet);
        editor.Wechsel.Gezeigt!.Id.Should().Be(erwartet);
    }

    [Fact]
    public async Task WechselWaehrendDesSpeicherns_GiltNicht()
    {
        var editor = Editor.MitAenderungen();
        editor.OffenesSpeichern = new TaskCompletionSource();
        var speichern = editor.SpeichernBefehl.ExecuteAsync(null);

        editor.Waehlen(2);

        editor.Dialog.Rueckfragen.Should().Be(0);
        editor.Auswahl!.Id.Should().Be(1);

        editor.OffenesSpeichern.SetResult();
        await speichern;
    }

    [Fact]
    public void Stumm_FuelltNichtUndFragtNicht()
    {
        var editor = Editor.MitAenderungen();

        using (editor.Wechsel.Stumm()) editor.Waehlen(2);

        editor.Dialog.Rueckfragen.Should().Be(0);
        editor.Gefuellt.Should().Equal(1);
    }

    private sealed class Eintrag : BasisEntitaet;

    /// <summary>Ein Editor mit drei Einträgen; Speichern lädt die Liste neu.</summary>
    private sealed class Editor
    {
        private Eintrag? _auswahl;

        public Editor()
        {
            Liste = NeueListe();
            SpeichernBefehl = new AsyncRelayCommand(Speichern, () => !SpeichernGesperrt);
            Wechsel = new(Dialog, () => Ungespeichert, SpeichernBefehl, e => Setzen(e), id => Liste.FirstOrDefault(e => e.Id == id), Fuellen);
        }

        public DialogAttrappe Dialog { get; } = new();
        public AuswahlWechsel<Eintrag> Wechsel { get; }
        public AsyncRelayCommand SpeichernBefehl { get; }
        public TaskCompletionSource? OffenesSpeichern { get; set; }
        public List<Eintrag> Liste { get; private set; }
        public List<int?> Gefuellt { get; } = [];
        public Eintrag? Auswahl => _auswahl;
        public bool Ungespeichert { get; set; }
        public bool SpeichernScheitert { get; set; }
        public bool SpeichernGesperrt { get; set; }
        public int Gespeichert { get; private set; }

        public static Editor MitAenderungen()
        {
            var editor = new Editor();
            editor.Waehlen(1);
            editor.Ungespeichert = true;
            return editor;
        }

        public void Waehlen(int? id) => Setzen(Liste.FirstOrDefault(e => e.Id == id));

        private void Setzen(Eintrag? eintrag)
        {
            _auswahl = eintrag;
            Wechsel.Gewaehlt(eintrag);
        }

        private void Fuellen(Eintrag? eintrag)
        {
            Wechsel.Merken(eintrag);
            Ungespeichert = false;
            Gefuellt.Add(eintrag?.Id);
        }

        private async Task Speichern()
        {
            if (OffenesSpeichern is not null) await OffenesSpeichern.Task;
            if (SpeichernScheitert) return;
            Gespeichert++;
            Liste = NeueListe();
            Fuellen(Liste.Single(e => e.Id == Wechsel.Gezeigt!.Id));
        }

        private static List<Eintrag> NeueListe() => [new() { Id = 1 }, new() { Id = 2 }, new() { Id = 3 }];
    }
}
