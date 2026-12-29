using FluentAssertions;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using static Fussballturnierverwaltung.Tests.Praesentation.ViewModelTestdaten;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Zustandslogik des Runden-Reiters ohne Oberfläche (#782): was die GUI-Szenarien <c>RundenVonHand</c>,
/// <c>KoRegelwerkAuswahl</c>, <c>LaenderRanglisteAuswahl</c>, <c>Topfregel</c> und <c>PunkteuebernahmeFormular</c>
/// bisher mit App, Klicks und PostgreSQL geprüft haben. Die Szenarien behalten Bindung, Meldungsleiste, Fokus und
/// Speichern mit Neuladen.</summary>
public class RundenViewModelTests
{
    private const string AUSGANG_ZU_GROSS = "müssen kleiner als Eingangsteams";
    private const string REGEL_ZU_GROSS = "Platzierung 5 übersteigt die Gruppengröße (4) der Quellrunde 'Gruppenphase'.";

    // ── Live-Prüfung ──────────────────────────────────────────────────────────

    [Fact]
    public async Task AusgangGleichEingang_GibtFehler_UndSperrtSpeichern()
    {
        using var umgebung = new ViewModelUmgebung();
        var runden = await RundenOeffnenAsync(umgebung);

        RundeAnlegen(runden, "Gruppenphase", Rundenart.Gruppenphase, 8, 8, gruppen: 2);

        runden.RundenFehler.Should().ContainSingle(f => f.Text.Contains(AUSGANG_ZU_GROSS, StringComparison.Ordinal));
        runden.SpeichernCommand.CanExecute(null).Should().BeFalse("der Fehler sperrt das Speichern");

        runden.Formular.AusgangsMannschaftsanzahl = 4;

        runden.RundenFehler.Should().BeEmpty();
        runden.SpeichernCommand.CanExecute(null).Should().BeTrue("die Änderung ist ungespeichert und fehlerfrei");
    }

    [Fact]
    public async Task UngeraderEingang_ZaehltFehlerJeRunde_NurAmEingangsfeld()
    {
        using var umgebung = new ViewModelUmgebung();
        var runden = await RundenOeffnenAsync(umgebung);
        RundeAnlegen(runden, "Gruppenphase", Rundenart.Gruppenphase, 8, 4, gruppen: 2);
        var halbfinale = RundeAnlegen(runden, "Halbfinale", Rundenart.KoRunde, 4, 2);
        var finale = RundeAnlegen(runden, "Finale", Rundenart.Finale, 2, 1);

        runden.AusgewaehlteRunde = halbfinale;
        runden.Formular.EingangsMannschaftsanzahl = 5;

        halbfinale.FehlerAnzahl.Should().Be(2, "ungerader Eingang und die Rundenkette");
        finale.FehlerAnzahl.Should().Be(0);
        halbfinale.Meldungen.Should().ContainSingle(m => m.Feld == nameof(RundeZeile.EingangsMannschaftsanzahl))
            .Which.Text.Should().Contain("gerade Eingangsmannschaftsanzahl (war: 5)");
        halbfinale.Meldungen.Should().NotContain(m => m.Feld == nameof(RundeZeile.AusgangsMannschaftsanzahl));
    }

    [Fact]
    public async Task RegelZeileMitZuGrossemPlatz_MarkiertNurDieseZeile_UndDieQuellrundeZaehltZwei()
    {
        using var umgebung = new ViewModelUmgebung();
        var runden = await RundenOeffnenAsync(umgebung);
        var gruppenphase = RundeAnlegen(runden, "Gruppenphase", Rundenart.Gruppenphase, 8, 4, gruppen: 2);
        var halbfinale = RundeAnlegen(runden, "Halbfinale", Rundenart.KoRunde, 4, 2);
        var regel = RegelAnlegen(runden, gruppenphase, halbfinale, gruppen: 2, platzVon: 1, platzBis: 2);
        gruppenphase.FehlerAnzahl.Should().Be(0, "davor: je Gruppe die Plätze 1–2 passen");

        regel.Zeilen[0].PlatzierungBis = 5;

        regel.Zeilen[0].Meldungen.Should().ContainSingle().Which.Text.Should().Be(REGEL_ZU_GROSS);
        regel.Zeilen[1].Meldungen.Should().BeEmpty();
        gruppenphase.FehlerAnzahl.Should().Be(2, "die Zeile und die ausgehende Summe");
    }

    /// <summary>#513 K3 (#624): ohne wirksames Regelwerk mit Verfahren meldet die K.-o.-Runde es am Feld „Regelwerk“,
    /// hinter den Meldungen des Turniervalidators.</summary>
    [Theory]
    [InlineData(false, "K.-o.-Runde 'Halbfinale' benötigt ein Regelwerk")]
    [InlineData(true, "Regelwerk 'Leer' hat kein Entscheidungsverfahren")]
    public async Task KoRundeOhneVerfahren_MeldetDasRegelwerkHinterDenUebrigenFehlern(bool mitLeeremStandard, string erwartet)
    {
        using var umgebung = new ViewModelUmgebung();
        umgebung.Vorbereiten(ctx => Turnier(ctx, mitLeeremStandard ? RegelwerkOhneVerfahren(ctx, "Leer") : null));
        var runden = umgebung.Erzeugen<RundenViewModel>();
        await runden.InstanzSetzenAsync(umgebung.Kontext.TurnierInstanzen.Single(i => i.Name == TURNIERNAME));

        var halbfinale = RundeAnlegen(runden, "Halbfinale", Rundenart.KoRunde, 5, 2);

        halbfinale.Meldungen.Should().HaveCountGreaterThan(1, "auch der Eingang ist ungerade");
        var meldung = halbfinale.Meldungen[^1];
        meldung.Feld.Should().Be(nameof(RundeZeile.Regelwerk));
        meldung.Text.Should().Contain(erwartet);
        halbfinale.Meldungen.Count(m => m.Feld == nameof(RundeZeile.Regelwerk)).Should().Be(1);
    }

    // ── Spielbedeutung ────────────────────────────────────────────────────────

    [Fact]
    public async Task Spielbedeutung_FolgtDerRundenart_UndEineHandwahlBleibt()
    {
        using var umgebung = new ViewModelUmgebung();
        var runden = await RundenOeffnenAsync(umgebung);
        RundeAnlegen(runden, "Gruppenphase", Rundenart.Gruppenphase, 8, 4, gruppen: 2);
        runden.Formular.Spielbedeutung.Should().Be(Spielbedeutung.Normal, "davor: Gruppenphase ohne Vorbelegung");
        var halbfinale = RundeAnlegen(runden, "Halbfinale", Rundenart.KoRunde, 4, 2);
        runden.Formular.Spielbedeutung.Should().Be(Spielbedeutung.Normal);
        var finale = RundeAnlegen(runden, "Finale", Rundenart.Finale, 2, 1);
        runden.Formular.Spielbedeutung.Should().Be(Spielbedeutung.Hoch);

        runden.Formular.Rundenart = Rundenart.SpielUmPlatzDrei;
        runden.Formular.Spielbedeutung.Should().Be(Spielbedeutung.Gering);
        runden.Formular.Rundenart = Rundenart.KoRunde;
        runden.Formular.Spielbedeutung.Should().Be(Spielbedeutung.Normal);
        runden.Formular.Rundenart = Rundenart.Finale;
        runden.Formular.Spielbedeutung.Should().Be(Spielbedeutung.Hoch);

        runden.AusgewaehlteRunde = halbfinale;
        runden.Formular.Spielbedeutung = Spielbedeutung.Gering;
        runden.AusgewaehlteRunde = finale;
        runden.AusgewaehlteRunde = halbfinale;

        runden.Formular.Spielbedeutung.Should().Be(Spielbedeutung.Gering, "von Hand gewählt, kein Wechsel der Rundenart");
        halbfinale.Spielbedeutung.Should().Be(Spielbedeutung.Gering);
        finale.Spielbedeutung.Should().Be(Spielbedeutung.Hoch);
    }

    // ── Regelwerk bei K.-o. (#624) ────────────────────────────────────────────

    [Fact]
    public async Task KoRunde_BietetNurRegelwerkeMitVerfahrenAn_RundenartwechselSetztZurueck()
    {
        const string OHNE_VERFAHREN = "Ohne Verfahren";
        using var umgebung = new ViewModelUmgebung();
        var runden = await RundenOeffnenAsync(umgebung, ctx =>
        {
            RegelwerkOhneVerfahren(ctx, OHNE_VERFAHREN);
            return RegelwerkMitVerfahren(ctx, "Standard");
        });
        RundeAnlegen(runden, "Ligarunde", Rundenart.Liga, 4, 2);
        var formular = runden.Formular;
        formular.RegelwerkOptionen.Select(o => o.Anzeige).Should().Contain(OHNE_VERFAHREN, "davor: eine Liga nimmt jedes Regelwerk");
        formular.Regelwerk = formular.RegelwerkOptionen.Single(o => o.Anzeige == OHNE_VERFAHREN);
        formular.Regelwerk.Anzeige.Should().Be(OHNE_VERFAHREN);

        formular.Rundenart = Rundenart.KoRunde;

        formular.Regelwerk.Should().BeSameAs(RundeZeile.KeinRegelwerk, "der Turnierstandard hat ein Verfahren");
        formular.RegelwerkOptionen.Select(o => o.Anzeige)
            .Should().NotContain(OHNE_VERFAHREN).And.Contain([RundeZeile.KeinRegelwerk.Anzeige, "Standard"]);
    }

    // ── Standard-Rangliste und Topfregel (#729, #577) ─────────────────────────

    [Fact]
    public async Task StandardRangliste_BietetNurMannschaftsRanglistenAn()
    {
        using var umgebung = new ViewModelUmgebung();
        umgebung.Vorbereiten(ctx =>
        {
            RanglisteAnlegen(ctx, "Nationen", RanglistenArt.Mannschaften);
            RanglisteAnlegen(ctx, "Länder", RanglistenArt.Laender);
        });
        var runden = await RundenOeffnenAsync(umgebung);

        runden.Formular.StandardRanglistenOptionen.Select(o => o.Anzeige)
            .Should().Contain("Nationen (01.01.2026)").And.NotContain("Länder (01.01.2026)");
        runden.Formular.LaenderRanglistenOptionen.Select(o => o.Anzeige).Should().Contain("Länder (01.01.2026)");
    }

    [Fact]
    public async Task Topfregel_GesperrtOhneRangliste_DritteRegelBrauchtLaenderRangliste()
    {
        using var umgebung = new ViewModelUmgebung();
        umgebung.Vorbereiten(ctx =>
        {
            RanglisteAnlegen(ctx, "Nationen", RanglistenArt.Mannschaften);
            RanglisteAnlegen(ctx, "Länder", RanglistenArt.Laender);
        });
        var runden = await RundenOeffnenAsync(umgebung);
        RundeAnlegen(runden, "Ligarunde", Rundenart.Liga, 4, 2);
        var formular = runden.Formular;

        formular.TopfregelAktivierbar.Should().BeFalse("ohne Standard-Rangliste gesperrt");
        formular.Topfregel.Should().Be(Topfregel.NachRangliste);
        formular.MitMeisterRegel.Should().BeFalse();

        formular.StandardRangliste = formular.StandardRanglistenOptionen.Single(o => o.Anzeige == "Nationen (01.01.2026)");
        formular.TopfregelAktivierbar.Should().BeTrue();
        formular.MitMeisterRegel.Should().BeFalse("Länder-Rangliste und Anzahl gehören nur zur dritten Regel");

        formular.Topfregel = Topfregel.TitelverteidigerUndMeisterTopLaender;
        formular.MitMeisterRegel.Should().BeTrue();
        runden.RundenFehler.Should().ContainSingle(f => f.Text.Contains("braucht eine Länder-Rangliste", StringComparison.Ordinal));
        runden.SpeichernCommand.CanExecute(null).Should().BeFalse("ohne Länder-Rangliste nicht speicherbar");

        formular.LaenderRangliste = formular.LaenderRanglistenOptionen.Single(o => o.Anzeige == "Länder (01.01.2026)");
        formular.MeisterTopLaenderAnzahl = 2;
        runden.RundenFehler.Should().BeEmpty();
        runden.SpeichernCommand.CanExecute(null).Should().BeTrue();

        formular.StandardRangliste = RundeZeile.KeineStandardRangliste;
        formular.Topfregel.Should().Be(Topfregel.NachRangliste, "ohne Standard-Rangliste fällt die Topfregel zurück");
    }

    // ── Punkteübernahme (#355, #719) ──────────────────────────────────────────

    [Fact]
    public async Task Punkteuebernahme_NurBeiGenauEinerQuellrundeMitTabelle()
    {
        using var umgebung = new ViewModelUmgebung();
        var runden = await RundenOeffnenAsync(umgebung);
        var hauptrunde = RundeAnlegen(runden, "Hauptrunde", Rundenart.Liga, 8, 4);
        var zusatz = RundeAnlegen(runden, "Zusatzrunde", Rundenart.Liga, 8, 4);
        var playoffs = RundeAnlegen(runden, "Playoffs", Rundenart.Liga, 4, 2);
        runden.Formular.PunkteuebernahmeMoeglich.Should().BeFalse("davor: noch keine Übergangsregel");

        RegelAnlegen(runden, hauptrunde, playoffs, gruppen: 0, platzVon: 1, platzBis: 2);
        runden.Formular.PunkteuebernahmeMoeglich.Should().BeTrue("genau eine Quellrunde mit Tabelle");

        var zweiteRegel = RegelAnlegen(runden, zusatz, playoffs, gruppen: 0, platzVon: 1, platzBis: 2);
        runden.Formular.PunkteuebernahmeMoeglich.Should().BeFalse("eine zweite Quellrunde");

        runden.UebergangEntfernen(zweiteRegel);
        runden.Formular.PunkteuebernahmeMoeglich.Should().BeTrue();

        runden.Formular.Rundenart = Rundenart.KoRunde;
        runden.Formular.PunkteuebernahmeMoeglich.Should().BeFalse("eine K.-o.-Runde hat keine Tabelle");
    }

    [Fact]
    public async Task Punkteuebernahme_AbbrechenStelltAuswahlUndModusWiederHer()
    {
        using var umgebung = new ViewModelUmgebung();
        var runden = await RundenOeffnenAsync(umgebung);
        var hauptrunde = RundeAnlegen(runden, "Hauptrunde", Rundenart.Liga, 8, 4);
        var playoffs = RundeAnlegen(runden, "Playoffs", Rundenart.Liga, 4, 2);
        RegelAnlegen(runden, hauptrunde, playoffs, gruppen: 0, platzVon: 1, platzBis: 4);
        runden.Formular.Punktevortrag = Punktevortrag.HalbiertAufgerundet;
        await runden.SpeichernCommand.ExecuteAsync(null);
        runden.Fehlermeldung.Should().BeNull();
        runden.IsDirty.Should().BeFalse("gespeichert");
        runden.AusgewaehlteRunde.Should().NotBeNull();
        runden.Formular.PunkteuebernahmeMoeglich.Should().BeTrue("davor: gespeichert, genau eine Quellrunde");
        runden.Formular.Punktevortrag.Should().Be(Punktevortrag.HalbiertAufgerundet);

        runden.Formular.Rundenart = Rundenart.KoRunde;
        runden.Formular.PunkteuebernahmeMoeglich.Should().BeFalse();
        runden.AusgewaehlteRunde.Punktevortrag.Should().Be(Punktevortrag.Keine, "der Modus springt auf „keine“");

        await runden.AbbrechenCommand.ExecuteAsync(null);

        runden.Formular.PunkteuebernahmeMoeglich.Should().BeTrue("Abbrechen verwirft die Rundenart");
        runden.Formular.Punktevortrag.Should().Be(Punktevortrag.HalbiertAufgerundet, "der gespeicherte Wert ist wieder da");
    }

    // ── Gesperrtes Turnier (#816, K3) ─────────────────────────────────────────

    [Fact]
    public async Task EingangUeberDerGrenze_MeldetAmFeld_UndSperrtSpeichern() // #862
    {
        using var umgebung = new ViewModelUmgebung();
        var runden = await RundenOeffnenAsync(umgebung);

        var liga = RundeAnlegen(runden, "Liga", Rundenart.Liga, 257, 8);

        liga.Meldungen.Should().ContainSingle(m => m.Feld == nameof(RundeZeile.EingangsMannschaftsanzahl))
            .Which.Text.Should().Contain("höchstens 256");
        runden.SpeichernCommand.CanExecute(null).Should().BeFalse();
    }

    /// <summary>Die Sperre stand nur im XAML: Befehlsleiste und Web-Seite erreichen die Befehle trotzdem, die Auswahl
    /// bleibt beim Neuladen erhalten.</summary>
    [Fact]
    public async Task GesperrtesTurnier_SperrtAlleAendernden_Befehle_AuchMitUebernommenerAuswahl()
    {
        using var umgebung = new ViewModelUmgebung();
        var runden = await RundenOeffnenAsync(umgebung);
        var gruppenphase = RundeAnlegen(runden, "Gruppenphase", Rundenart.Gruppenphase, 8, 4, gruppen: 2);
        var halbfinale = RundeAnlegen(runden, "Halbfinale", Rundenart.KoRunde, 4, 2);
        RegelAnlegen(runden, gruppenphase, halbfinale, gruppen: 2, platzVon: 1, platzBis: 2);
        RundeAnlegen(runden, "Finale", Rundenart.Finale, 2, 1);
        await runden.SpeichernCommand.ExecuteAsync(null);
        runden.Fehlermeldung.Should().BeNull();
        var editor = runden.UebergangsregelEditor;
        var vorschlag = runden.Vorschlag;

        // davor: geplant, alles erreichbar (Finale gewählt, ohne eingehende Regel mit eindeutigem Vorschlag)
        runden.NeueRundeCommand.CanExecute(null).Should().BeTrue();
        runden.RundeEntfernenCommand.CanExecute(null).Should().BeTrue();
        vorschlag.UebernehmenAllerCommand.CanExecute(null).Should().BeTrue();
        vorschlag.UebernehmenCommand.CanExecute(vorschlag.Optionen[0]).Should().BeTrue();
        vorschlag.SelbstAnlegenCommand.CanExecute(null).Should().BeTrue();
        editor.NeueEingehendeRegelCommand.CanExecute(null).Should().BeTrue();
        editor.NeueAusgehendeRegelCommand.CanExecute(null).Should().BeTrue();

        var instanz = umgebung.Kontext.TurnierInstanzen.Single(i => i.Name == TURNIERNAME);
        instanz.Status = TurnierStatus.Laufend;
        await umgebung.Kontext.SaveChangesAsync();
        var gemeldet = new List<string?>();
        runden.PropertyChanged += (_, e) => gemeldet.Add(e.PropertyName);

        await runden.InstanzSetzenAsync(instanz);

        gemeldet.Should().Contain(nameof(RundenViewModel.RundenBearbeitbar), "dieselbe Instanz, neuer Status");
        runden.AusgewaehlteRunde.Should().NotBeNull("die Auswahl bleibt, sie ist nur lesbar");
        runden.NeueRundeCommand.CanExecute(null).Should().BeFalse();
        runden.RundeEntfernenCommand.CanExecute(null).Should().BeFalse();
        vorschlag.UebernehmenAllerCommand.CanExecute(null).Should().BeFalse();
        vorschlag.UebernehmenCommand.CanExecute(vorschlag.Optionen[0]).Should().BeFalse();
        vorschlag.SelbstAnlegenCommand.CanExecute(null).Should().BeFalse();
        editor.NeueEingehendeRegelCommand.CanExecute(null).Should().BeFalse();
        editor.NeueAusgehendeRegelCommand.CanExecute(null).Should().BeFalse();

        runden.AusgewaehlteRunde = runden.Runden[1];
        editor.RegelAuswaehlenCommand.Execute(editor.EingehendeRegeln.Single());
        editor.RegelLoeschenCommand.CanExecute(null).Should().BeFalse();

        runden.Formular.Name = "Umbenannt";
        runden.IsDirty.Should().BeTrue("davor: es gäbe etwas zu speichern");
        runden.SpeichernCommand.CanExecute(null).Should().BeFalse();
    }
}
