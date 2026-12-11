using FluentAssertions;
using Fussballturnierverwaltung.Domain.Enums;
using static Fussballturnierverwaltung.Tests.Praesentation.ViewModelTestdaten;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Vorschläge für eingehende Übergangsregeln (#167) ohne Oberfläche (#782): Text, Hinweis, Marken, Übernehmen
/// und die Sperre der Sammelübernahme – was die GUI-Szenarien <c>UebergangsVorschlag</c> bisher mit App und Klicks
/// geprüft haben. Die Szenarien behalten den Aufklappmechanismus (#726), das Ribbon und das Speichern mit Neuladen.</summary>
public class UebergangsVorschlagViewModelTests
{
    [Fact]
    public async Task UngleichmaessigeGruppen_ZeigenVorschlagMitHinweis_UebernehmenLegtDieRegelAn()
    {
        using var umgebung = new ViewModelUmgebung();
        var runden = await RundenOeffnenAsync(umgebung);
        var gruppenphase = RundeAnlegen(runden, "Gruppenphase", Rundenart.Gruppenphase, 24, 16, gruppen: 6);
        var achtelfinale = RundeAnlegen(runden, "Achtelfinale", Rundenart.KoRunde, 16, 8);
        runden.AusgewaehlteRunde = gruppenphase;
        runden.AusgewaehlteRunde = achtelfinale;
        var vorschlag = runden.Vorschlag;

        vorschlag.Optionen.Should().ContainSingle().Which.Beschreibung
            .Should().Be("Gruppenphase: Platz 1–2 je Gruppe, 4 beste 3. Plätze");
        vorschlag.Hinweis.Should().NotBeNull("24 Teams verteilen sich nicht gleichmäßig auf 6 Gruppen");
        achtelfinale.Marke.Should().Be("Vorschlag · Fehler");
        gruppenphase.Marke.Should().BeNull("die erste Runde hat keinen Vorschlag");

        vorschlag.UebernehmenCommand.Execute(vorschlag.Optionen[0]);

        vorschlag.HatVorschlag.Should().BeFalse("die Lücke ist geschlossen");
        achtelfinale.Marke.Should().Be("Regel");
        runden.IsDirty.Should().BeTrue("die Übernahme ist eine ungespeicherte Änderung");
        runden.RundenFehler.Should().BeEmpty();
        runden.SpeichernCommand.CanExecute(null).Should().BeTrue();
    }

    [Fact]
    public async Task UebernehmenAller_LegtDieRegelnAllerRundenAn_UndSperrtSichDanach()
    {
        using var umgebung = new ViewModelUmgebung();
        var runden = await RundenOeffnenAsync(umgebung);
        RundeAnlegen(runden, "Gruppenphase", Rundenart.Gruppenphase, 8, 4, gruppen: 2);
        var halbfinale = RundeAnlegen(runden, "Halbfinale", Rundenart.KoRunde, 4, 2);
        var finale = RundeAnlegen(runden, "Finale", Rundenart.Finale, 2, 1);
        var vorschlag = runden.Vorschlag;

        vorschlag.UebernehmenAllerCommand.CanExecute(null).Should().BeTrue("Halbfinale und Finale haben einen Vorschlag");
        halbfinale.Marke.Should().Be("Vorschlag");
        finale.Marke.Should().Be("Vorschlag");

        vorschlag.UebernehmenAllerCommand.Execute(null);

        vorschlag.UebernehmenAllerCommand.CanExecute(null).Should().BeFalse("kein Vorschlag mehr offen");
        halbfinale.Marke.Should().Be("Regel");
        finale.Marke.Should().Be("Regel");
        runden.RundenFehler.Should().BeEmpty();
    }

    [Fact]
    public async Task ZweiOptionen_KeineIstVorgewaehlt_DieSammelUebernahmeIstGesperrt()
    {
        using var umgebung = new ViewModelUmgebung();
        umgebung.Vorbereiten(ctx => Vorlage(ctx, "UEFA Champions League",
            (Rundenart.TopfLiga, 36, 24), (Rundenart.KoRunde, 16, 8), platzVon: 9, platzBis: 24));
        var runden = await RundenOeffnenAsync(umgebung);
        RundeAnlegen(runden, "Ligaphase", Rundenart.TopfLiga, 36, 24);
        var playoffs = RundeAnlegen(runden, "Playoffs", Rundenart.KoRunde, 16, 8);
        var vorschlag = runden.Vorschlag;

        vorschlag.Optionen.Select(o => o.Beschreibung).Should().Equal("Ligaphase: Platz 9–24", "Ligaphase: Platz 1–16");
        vorschlag.Optionen[0].Herkunft.Should().Contain("UEFA Champions League");
        vorschlag.Optionen[1].Herkunft.Should().Contain("Rechenregel");
        playoffs.Marke.Should().Be("Vorschlag · Fehler", "keine Option ist vorgewählt, die Lücke im Eingang ist ein Fehler");
        vorschlag.UebernehmenAllerCommand.CanExecute(null).Should().BeFalse("keine Option ist eindeutig");

        vorschlag.UebernehmenCommand.Execute(vorschlag.Optionen[1]);

        vorschlag.HatVorschlag.Should().BeFalse();
        playoffs.Marke.Should().Be("Regel");
    }

    [Fact]
    public async Task SelbstAnlegen_OeffnetLeeresFormularOhneQuelle_DerVorschlagBleibt()
    {
        using var umgebung = new ViewModelUmgebung();
        var runden = await RundenOeffnenAsync(umgebung);
        RundeAnlegen(runden, "Gruppenphase", Rundenart.Gruppenphase, 8, 4, gruppen: 2);
        var halbfinale = RundeAnlegen(runden, "Halbfinale", Rundenart.KoRunde, 4, 2);
        var vorschlag = runden.Vorschlag;
        vorschlag.HatVorschlag.Should().BeTrue("davor: Vorschlag da, Regelformular zu");
        runden.UebergangsregelEditor.ZeigeRegelformular.Should().BeFalse();

        vorschlag.SelbstAnlegenCommand.Execute(null);

        runden.UebergangsregelEditor.ZeigeRegelformular.Should().BeTrue();
        runden.UebergangsregelEditor.RegelQuelle.Should().BeNull("das Formular ist leer, ohne Quellrunde");
        vorschlag.HatVorschlag.Should().BeTrue("der Vorschlag bleibt stehen");
        halbfinale.Marke.Should().Be("Vorschlag", "eine Regel ohne Quelle zählt nicht");
    }
}
