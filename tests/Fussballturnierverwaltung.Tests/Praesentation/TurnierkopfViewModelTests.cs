using FluentAssertions;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Tests.Zugaenge;
using Microsoft.Extensions.DependencyInjection;
using static Fussballturnierverwaltung.Tests.Praesentation.ViewModelTestdaten;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Zustandslogik des Turnierkopfs ohne Oberfläche (#782): was die GUI-Szenarien <c>TurnierkopfVonHand</c>,
/// <c>TurnierkopfStandardRegelwerk</c> und <c>DynamischeTeamstaerke</c> bisher mit App, Klicks und PostgreSQL geprüft
/// haben. Die Szenarien behalten die Bindung der Feldfehler, den Sprung der Meldungsleiste und Speichern mit Neuladen.</summary>
public class TurnierkopfViewModelTests
{
    private const string NAME_LEER = "Turniername darf nicht leer sein.";
    private const string SAISON_LEER = "Saison/Jahr darf nicht leer sein.";
    private const string ANZAHL_KEINE_ZAHL = "Mannschaftsanzahl muss eine Zahl ≥ 2 sein.";
    private const string ENDE_VOR_START = "Endjahr darf nicht vor dem Startjahr liegen.";
    private const string KEIN_STANDARD = "— Kein Standard —";

    [Fact]
    public async Task NeuesFormular_MeldetBeidePflichtfelder_UndAchtAlsAnzahlGibtDenZahlFehler()
    {
        using var umgebung = new ViewModelUmgebung();
        var kopf = await KopfOeffnenAsync(umgebung);

        kopf.NeuCommand.Execute(null);

        kopf.FormularFehler.Select(f => (f.Text, f.Feld)).Should().BeEquivalentTo(
            [(NAME_LEER, "Name"), (SAISON_LEER, "SaisonOderJahr")], "ein leeres Formular meldet beide Pflichtfelder am Feld");
        kopf.SpeichernCommand.CanExecute(null).Should().BeFalse("Speichern ist gesperrt, solange Meldungen dastehen");

        kopf.Name = "Testturnier";
        kopf.SaisonOderJahr = "2027";
        kopf.ZielMannschaftsanzahl = "acht";

        kopf.FormularFehler.Should().ContainSingle().Which.Should().Be(
            new Fussballturnierverwaltung.Application.Abstraktionen.Feldfehler(ANZAHL_KEINE_ZAHL, "ZielMannschaftsanzahl"));
        kopf.SpeichernCommand.CanExecute(null).Should().BeFalse();

        kopf.ZielMannschaftsanzahl = "8";

        kopf.FormularFehler.Should().BeEmpty();
        kopf.SpeichernCommand.CanExecute(null).Should().BeTrue("das Formular ist ungespeichert und fehlerfrei");
    }

    [Fact]
    public async Task EndjahrVorStartjahr_MarkiertNurDasEndjahr()
    {
        using var umgebung = new ViewModelUmgebung();
        var kopf = await KopfOeffnenAsync(umgebung);
        kopf.NeuCommand.Execute(null);
        kopf.Name = "Testturnier";
        kopf.SaisonOderJahr = "2027";

        kopf.Startdatum = "2027";
        kopf.Enddatum = "2026";

        var fehler = kopf.FormularFehler.Should().ContainSingle().Subject;
        fehler.Text.Should().Be(ENDE_VOR_START);
        fehler.Feld.Should().Be("Enddatum", "markiert wird nur das Endjahr, das man korrigiert");
    }

    [Fact]
    public async Task DynamischeTeamstaerke_StartetAus_UmschaltenMachtDasFormularUngespeichert()
    {
        using var umgebung = new ViewModelUmgebung();
        umgebung.Vorbereiten(ctx => Turnier(ctx, RegelwerkMitVerfahren(ctx, "Standard")));
        var kopf = await KopfOeffnenAsync(umgebung);
        await kopf.InstanzSetzenAsync(umgebung.Kontext.TurnierInstanzen.Single(i => i.Name == TURNIERNAME));

        kopf.DynamischeTeamstaerke.Should().BeFalse("ein neues Turnier startet ohne dynamische Teamstärke");
        kopf.IsDirty.Should().BeFalse("nichts ist geändert");
        kopf.SpeichernCommand.CanExecute(null).Should().BeFalse();

        kopf.DynamischeTeamstaerke = true;

        kopf.IsDirty.Should().BeTrue("die Änderung macht das Formular ungespeichert");
        kopf.SpeichernCommand.CanExecute(null).Should().BeTrue();
    }

    [Fact]
    public async Task StandardRegelwerk_FolgtEinerGespeichertenKoRunde_OhneNeuladen()
    {
        using var umgebung = new ViewModelUmgebung();
        umgebung.Vorbereiten(ctx =>
        {
            RegelwerkOhneVerfahren(ctx, "Ohne Verfahren");
            Turnier(ctx, RegelwerkMitVerfahren(ctx, "Mit Verfahren"));
        });
        var turnierliste = umgebung.Erzeugen<TurnierlisteViewModel>();
        var turnierId = umgebung.Kontext.TurnierInstanzen.Single(i => i.Name == TURNIERNAME).Id;
        umgebung.Erzeugen<AusgewaehlteTurnierInstanzService>().TurnierInstanzId = turnierId;
        await turnierliste.AktivierenAsync();
        var kopf = turnierliste.TurnierkopfVm;

        // davor: ohne K.-o.-Runde bietet der Kopf jedes Regelwerk und „Kein Standard“ an
        Angebot(kopf).Should().Contain(["Ohne Verfahren", "Mit Verfahren", KEIN_STANDARD]);

        RundeAnlegen(turnierliste.RundenVm, "K.o.-Runde", Rundenart.KoRunde, 4, 2);
        await turnierliste.RundenVm.SpeichernCommand.ExecuteAsync(null);
        // Der Kopf wird nach dem Speichern der Runden im Hintergrund nachgezogen; der Schutz reiht dahinter ein
        await turnierliste.TabKoordinator.SequenziellMitDbContextSchutzAsync(() => Task.CompletedTask);

        Angebot(kopf).Should().Equal(["Mit Verfahren"], "nur Regelwerke mit Verfahren, „Kein Standard“ entfällt");
        kopf.StandardRegelwerk.Anzeige.Should().Be("Mit Verfahren", "die Auswahl bleibt dieselbe");
    }

    [Fact]
    public async Task FuerAlleSichtbar_WirdGeladenUndBleibtBeimSpeichernErhalten()
    {
        using var umgebung = new ViewModelUmgebung();
        umgebung.Vorbereiten(ctx => Turnier(ctx).FuerAlleSichtbar = true);
        var kopf = await KopfOeffnenAsync(umgebung);
        await kopf.InstanzSetzenAsync(umgebung.Kontext.TurnierInstanzen.Single());
        kopf.FuerAlleSichtbar.Should().BeTrue();

        kopf.Name = "Umbenannt";
        await kopf.SpeichernCommand.ExecuteAsync(null);

        kopf.Fehlermeldung.Should().BeNull();
        umgebung.Kontext.TurnierInstanzen.Single().FuerAlleSichtbar.Should().BeTrue("Speichern setzt den Schalter nicht zurück");
    }

    /// <summary>#659 K7: Befehle und Statusangebot folgen der Gruppe im Turnier.</summary>
    [Theory]
    [InlineData(Benutzergruppe.Zuschauer, false)]
    [InlineData(Benutzergruppe.Turnierhelfer, false)]
    [InlineData(Benutzergruppe.Turnierleitung, true)]
    public async Task Gruppe_BestimmtBefehleUndStatusangebot(Benutzergruppe gruppe, bool darfBearbeiten)
    {
        const int TURNIER = 1;
        using var umgebung = new ViewModelUmgebung(d =>
            d.AddSingleton<IAktuellerBenutzer>(ZugangsUmgebung.Als(ZugangsUmgebung.Mitglied(gruppe, TURNIER))));
        umgebung.Vorbereiten(ctx => Turnier(ctx).Id = TURNIER);
        var kopf = await KopfOeffnenAsync(umgebung);

        await kopf.InstanzSetzenAsync(umgebung.Kontext.TurnierInstanzen.Single());

        kopf.DarfBearbeiten.Should().Be(darfBearbeiten);
        (kopf.SpeichernBefehl is not null).Should().Be(darfBearbeiten);
        (kopf.AbbrechenBefehl is not null).Should().Be(darfBearbeiten);
        kopf.NeuBefehl.Should().BeNull("anlegen darf nur der App-Administrator");
        kopf.LoeschenBefehl.Should().BeNull();
        kopf.NeuUnterpunkte.Should().BeEmpty();
        kopf.Status.Optionen.Select(o => o.Wert).Should().NotContain(TurnierStatus.Vorlage);
    }

    // ── Bausteine ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task ZielanzahlUeberDerGrenze_MeldetAmFeld_UndSperrtSpeichern() // #862
    {
        using var umgebung = new ViewModelUmgebung();
        umgebung.Vorbereiten(ctx => Turnier(ctx));
        var kopf = await KopfOeffnenAsync(umgebung);
        await kopf.InstanzSetzenAsync(umgebung.Kontext.TurnierInstanzen.Single());

        kopf.ZielMannschaftsanzahl = "257";

        kopf.FormularFehler.Should().ContainSingle(f => f.Feld == nameof(TurnierInstanz.ZielMannschaftsanzahl));
        kopf.SpeichernCommand.CanExecute(null).Should().BeFalse();
    }

    // ── Gastteilnehmer (#373) ─────────────────────────────────────────────────

    [Fact]
    public async Task Gastquote_WirdTrotzVerbandsfilterGezeigt_UndLaesstGastgeberAusDemGastverbandZu()
    {
        using var umgebung = new ViewModelUmgebung();
        var conmebol = new Verband { Name = "Südamerika", Kurzname = "CONMEBOL" };
        var concacaf = new Verband { Name = "Nordamerika", Kurzname = "CONCACAF" };
        var usa = new Mannschaft { Name = "USA", Land = new Land { Name = "USA", Verband = concacaf } };
        umgebung.Vorbereiten(ctx =>
        {
            ctx.Verbaende.Add(conmebol);
            ctx.Mannschaften.Add(usa);
            var turnier = Turnier(ctx, RegelwerkMitVerfahren(ctx, "Standard"));
            turnier.Verband = conmebol;
            turnier.Gastgeber.Add(new TurnierGastgeber { Mannschaft = usa });
            turnier.VerbandsQuoten.Add(new VerbandsQuote { Verband = concacaf, Anzahl = 6 });
        });
        var kopf = await KopfOeffnenAsync(umgebung);

        await kopf.InstanzSetzenAsync(umgebung.Kontext.TurnierInstanzen.Single(i => i.Name == TURNIERNAME));

        kopf.Quoten.VerbandsQuotenSichtbar.Should().BeTrue();
        kopf.Quoten.VerbandsQuotenZeilen.Should().ContainSingle().Which.IstGast.Should().BeTrue();
        kopf.TitelGastgeber.GastgeberIds().Should().Equal(usa.Id);
        kopf.IsDirty.Should().BeFalse("das Kennzeichen ist keine Änderung");

        kopf.Filter.Setzen(null, null, MannschaftsartFilter.Alle);
        kopf.Quoten.VerbandsQuotenZeilen[0].IstGast.Should().BeFalse("ohne Verbandsfilter ist es eine Mindestzahl");
        kopf.Filter.Setzen(conmebol.Id, null, MannschaftsartFilter.Alle);
        kopf.Quoten.VerbandsQuotenZeilen[0].IstGast.Should().BeTrue();

        using var takt = new SammelKontext();
        kopf.Quoten.VerbandsQuoteEntfernenCommand.Execute(kopf.Quoten.VerbandsQuotenZeilen[0]);
        takt.AllesAusfuehren();

        kopf.TitelGastgeber.GastgeberIds().Should().BeEmpty("ohne Gastquote passt die Mannschaft nicht mehr zum Filter");
    }

    private static async Task<TurnierkopfViewModel> KopfOeffnenAsync(ViewModelUmgebung umgebung)
    {
        var kopf = umgebung.Erzeugen<TurnierkopfViewModel>();
        await kopf.StammdatenLadenAsync();
        return kopf;
    }

    private static IReadOnlyList<string> Angebot(TurnierkopfViewModel kopf) =>
        [.. kopf.StandardRegelwerkOptionen.Select(o => o.Anzeige)];
}
