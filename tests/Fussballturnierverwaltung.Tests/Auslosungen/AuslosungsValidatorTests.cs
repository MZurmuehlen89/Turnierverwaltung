using FluentAssertions;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Tests.Auslosungen;

/// <summary>
/// Prüft alle Auslosungsart × Rundenart-Kombinationen auf Validator-Ebene:
/// welche sind gültig, welche werden korrekt abgelehnt und mit welcher Fehlermeldung.
/// </summary>
public class AuslosungsValidatorTests
{
    private readonly AuslosungsValidator _validator = new();

    // ── Hilfsmethoden ─────────────────────────────────────────────────────────

    private static TurnierRunde Runde(Rundenart art, int? gruppenAnzahl = null, int eingangsAnzahl = 0) =>
        new()
        {
            Id = 1, Name = art.ToString(), Rundenart = art, GruppenAnzahl = gruppenAnzahl,
            EingangsMannschaftsanzahl = eingangsAnzahl
        };

    private static Mannschaft Team(int id) => new() { Id = id, Name = $"Team {id}" };

    private static LostopfEintrag Eintrag(int id) =>
        new() { Id = id, MannschaftId = id, Mannschaft = Team(id) };

    private static Lostopf Topf(int id, int reihenfolge, params LostopfEintrag[] eintraege) =>
        new() { Id = id, Reihenfolge = reihenfolge, Name = $"Topf {reihenfolge}", Eintraege = [.. eintraege] };

    private static AuslosungsRegel Regel(AuslosungsRegelArt art) =>
        new() { Regelart = art, Beschreibung = art.ToString(), IstAktiv = true };

    #pragma warning disable S107 // Testdaten-Helfer: Aufrufer setzen nur einzelne der benannten optionalen Parameter (#517)
    private static Auslosung Auslosung(
        Rundenart rundenart,
        Auslosungsart auslosungsart,
        int? gruppenAnzahl = null,
        IEnumerable<Lostopf>? lostoepfe = null,
        IEnumerable<AuslosungsRegel>? regeln = null,
        int eingangsAnzahl = 0)
    #pragma warning restore S107
    {
        var a = new Auslosung
        {
            Id            = 1,
            TurnierRunde  = Runde(rundenart, gruppenAnzahl, eingangsAnzahl),
            Auslosungsart = auslosungsart,
            Status        = AuslosungsStatus.Vorbereitung
        };
        foreach (var t in lostoepfe ?? []) a.Lostoepfe.Add(t);
        foreach (var r in regeln ?? [])    a.Regeln.Add(r);
        return a;
    }

    private static List<LostopfEintrag> AlleEintraege(Auslosung a) =>
        [.. a.Lostoepfe.SelectMany(l => l.Eintraege)];

    // ══════════════════════════════════════════════════════════════════════════
    // GÜLTIGE KOMBINATIONEN
    // ══════════════════════════════════════════════════════════════════════════

    [Fact]
    public void Gruppenphase_Zufall_TeilbareDivision_IstGueltig()
    {
        // 8 Teams, 2 Gruppen → 8 / 2 = 4 Teams pro Gruppe → gültig
        var topf = Topf(1, 1, Enumerable.Range(1, 8).Select(Eintrag).ToArray());
        var a    = Auslosung(Rundenart.Gruppenphase, Auslosungsart.Zufall, gruppenAnzahl: 2, lostoepfe: [topf]);

        _validator.Validieren(a, AlleEintraege(a)).IstGueltig.Should().BeTrue();
    }

    [Fact]
    public void Gruppenphase_NachToepfen_ToepfeKorrekteGroesse_IstGueltig()
    {
        // 4 Gruppen, 2 Töpfe à 4 Teams → jeder Topf hat genau 4 Einträge (= gruppenAnzahl)
        var topf1 = Topf(1, 1, Enumerable.Range(1, 4).Select(Eintrag).ToArray());
        var topf2 = Topf(2, 2, Enumerable.Range(5, 4).Select(Eintrag).ToArray());
        var a     = Auslosung(Rundenart.Gruppenphase, Auslosungsart.NachToepfen,
                              gruppenAnzahl: 4, lostoepfe: [topf1, topf2]);

        _validator.Validieren(a, AlleEintraege(a)).IstGueltig.Should().BeTrue();
    }

    // #543: Die Meldung nennt die erwartete Struktur (Töpfe × Teams je Topf), statt nur „jeder Topf genau n Teams“,
    // das sich leicht als „mindestens n Töpfe“ liest.
    [Fact]
    public void Gruppenphase_NachToepfen_EinTopfFuerAlleTeams_NenntErwarteteStruktur()
    {
        // 24 Teams, 6 Gruppen → erwartet 4 Töpfe zu je 6 Teams
        var topf = Topf(1, 1, Enumerable.Range(1, 24).Select(Eintrag).ToArray());
        var a    = Auslosung(Rundenart.Gruppenphase, Auslosungsart.NachToepfen, gruppenAnzahl: 6, lostoepfe: [topf]);

        var ergebnis = _validator.Validieren(a, AlleEintraege(a));

        ergebnis.IstUngueltig.Should().BeTrue();
        ergebnis.Fehler.Should().ContainSingle()
            .Which.Should().Contain("4 Töpfe zu je 6 Teams (ein Team je Gruppe)").And.Contain("'Topf 1' (24)");
    }

    [Fact]
    public void Gruppenphase_NachToepfen_NichtTeilbar_BehaeltDieBisherigeMeldungOhneTopfanzahl()
    {
        // 7 Teams, 2 Gruppen → keine gleichmäßige Verteilung, also keine erwartete Topfanzahl nennbar
        var topf = Topf(1, 1, Enumerable.Range(1, 7).Select(Eintrag).ToArray());
        var a    = Auslosung(Rundenart.Gruppenphase, Auslosungsart.NachToepfen, gruppenAnzahl: 2, lostoepfe: [topf]);

        var ergebnis = _validator.Validieren(a, AlleEintraege(a));

        ergebnis.Fehler.Should().Contain(f => f.Contains("nicht gleichmäßig"));
        ergebnis.Fehler.Should().Contain(f => f.Contains("genau 2 Team(s)") && !f.Contains("Töpfe zu je"));
    }

    [Fact]
    public void Gruppenphase_NachSetzliste_IstGueltig()
    {
        var topf = Topf(1, 1, Enumerable.Range(1, 8).Select(Eintrag).ToArray());
        var a    = Auslosung(Rundenart.Gruppenphase, Auslosungsart.NachSetzliste,
                             gruppenAnzahl: 4, lostoepfe: [topf]);

        _validator.Validieren(a, AlleEintraege(a)).IstGueltig.Should().BeTrue();
    }

    [Fact]
    public void KoRunde_Zufall_IstGueltig()
    {
        var topf = Topf(1, 1, Enumerable.Range(1, 8).Select(Eintrag).ToArray());
        var a    = Auslosung(Rundenart.KoRunde, Auslosungsart.Zufall, lostoepfe: [topf]);

        _validator.Validieren(a, AlleEintraege(a)).IstGueltig.Should().BeTrue();
    }

    [Fact]
    public void KoRunde_NachToepfen_ZweiToepfe_IstGueltig()
    {
        var topf1 = Topf(1, 1, Enumerable.Range(1, 4).Select(Eintrag).ToArray());
        var topf2 = Topf(2, 2, Enumerable.Range(5, 4).Select(Eintrag).ToArray());
        var a     = Auslosung(Rundenart.KoRunde, Auslosungsart.NachToepfen, lostoepfe: [topf1, topf2]);

        _validator.Validieren(a, AlleEintraege(a)).IstGueltig.Should().BeTrue();
    }

    [Fact]
    public void KoRunde_NachSetzliste_IstGueltig()
    {
        var topf = Topf(1, 1, Enumerable.Range(1, 8).Select(Eintrag).ToArray());
        var a    = Auslosung(Rundenart.KoRunde, Auslosungsart.NachSetzliste, lostoepfe: [topf]);

        _validator.Validieren(a, AlleEintraege(a)).IstGueltig.Should().BeTrue();
    }

    [Fact]
    public void KoRunde_GruppensiegerGegenGruppenzweite_IstGueltig()
    {
        var topf1 = Topf(1, 1, Enumerable.Range(1, 4).Select(Eintrag).ToArray());
        var topf2 = Topf(2, 2, Enumerable.Range(5, 4).Select(Eintrag).ToArray());
        var a     = Auslosung(Rundenart.KoRunde, Auslosungsart.GruppensiegerGegenGruppenzweite,
                              lostoepfe: [topf1, topf2]);

        _validator.Validieren(a, AlleEintraege(a)).IstGueltig.Should().BeTrue();
    }

    [Fact]
    public void Finale_GruppensiegerGegenGruppenzweite_IstGueltig()
    {
        // Finale ist eine K.O.-Runde → GruppensiegerGegenGruppenzweite erlaubt
        var topf1 = Topf(1, 1, Eintrag(1));
        var topf2 = Topf(2, 2, Eintrag(2));
        var a     = Auslosung(Rundenart.Finale, Auslosungsart.GruppensiegerGegenGruppenzweite,
                              lostoepfe: [topf1, topf2]);

        _validator.Validieren(a, AlleEintraege(a)).IstGueltig.Should().BeTrue();
    }

    [Fact]
    public void SpielUmPlatzDrei_GruppensiegerGegenGruppenzweite_IstGueltig()
    {
        var topf1 = Topf(1, 1, Eintrag(1));
        var topf2 = Topf(2, 2, Eintrag(2));
        var a     = Auslosung(Rundenart.SpielUmPlatzDrei, Auslosungsart.GruppensiegerGegenGruppenzweite,
                              lostoepfe: [topf1, topf2]);

        _validator.Validieren(a, AlleEintraege(a)).IstGueltig.Should().BeTrue();
    }

    [Fact]
    public void Liga_Zufall_IstGueltig()
    {
        var topf = Topf(1, 1, Enumerable.Range(1, 6).Select(Eintrag).ToArray());
        var a    = Auslosung(Rundenart.Liga, Auslosungsart.Zufall, lostoepfe: [topf]);

        _validator.Validieren(a, AlleEintraege(a)).IstGueltig.Should().BeTrue();
    }

    [Fact]
    public void Liga_TopfZuordnung_GleicheToepfe_IstGueltig()
    {
        var topf1 = Topf(1, 1, Eintrag(1), Eintrag(2));
        var topf2 = Topf(2, 2, Eintrag(3), Eintrag(4));
        var a     = Auslosung(Rundenart.Liga, Auslosungsart.TopfZuordnung, lostoepfe: [topf1, topf2]);

        _validator.Validieren(a, AlleEintraege(a)).IstGueltig.Should().BeTrue();
    }

    [Fact]
    public void SchweizerSystem_Zufall_IstGueltig()
    {
        var topf = Topf(1, 1, Enumerable.Range(1, 8).Select(Eintrag).ToArray());
        var a    = Auslosung(Rundenart.SchweizerSystem, Auslosungsart.Zufall, lostoepfe: [topf]);

        _validator.Validieren(a, AlleEintraege(a)).IstGueltig.Should().BeTrue();
    }

    [Fact]
    public void TopfLiga_NachToepfen_WirdAbgelehnt()
    {
        // Issue #347: nur die Topf-Zuordnung liefert den 8-Spieltage-Plan der UCL-Ligaphase.
        var topf1 = Topf(1, 1, Enumerable.Range(1, 4).Select(Eintrag).ToArray());
        var topf2 = Topf(2, 2, Enumerable.Range(5, 4).Select(Eintrag).ToArray());
        var a     = Auslosung(Rundenart.TopfLiga, Auslosungsart.NachToepfen, lostoepfe: [topf1, topf2]);

        var ergebnis = _validator.Validieren(a, AlleEintraege(a));

        ergebnis.IstUngueltig.Should().BeTrue();
        ergebnis.Fehler.Should().ContainMatch("*Topf-Zuordnung*");
    }

    [Fact]
    public void TopfLiga_TopfZuordnung_ToepfeMitZweiTeams_WirdAbgelehnt()
    {
        // Issue #347: Heim- und Auswärtsgegner aus dem eigenen Topf wären bei 2 Teams dieselbe Paarung
        var topf1 = Topf(1, 1, Eintrag(1), Eintrag(2));
        var topf2 = Topf(2, 2, Eintrag(3), Eintrag(4));
        var a     = Auslosung(Rundenart.TopfLiga, Auslosungsart.TopfZuordnung, lostoepfe: [topf1, topf2]);

        var ergebnis = _validator.Validieren(a, AlleEintraege(a));

        ergebnis.IstUngueltig.Should().BeTrue();
        ergebnis.Fehler.Should().ContainMatch("*mindestens 3 Teams*");
    }

    [Theory]
    [InlineData(2, 3, true)]
    [InlineData(1, 3, false)]
    [InlineData(1, 4, true)]
    public void TopfLiga_TopfZuordnung_EinGegnerJeTopf_BrauchtGeradeTopfanzahl(int gegnerJeTopf, int topfAnzahl, bool gueltig)
    {
        // Issue #469: bei einem Gegner je Topf bilden die Töpfe Paare
        var toepfe = Enumerable.Range(0, topfAnzahl)
            .Select(t => Topf(t + 1, t + 1, Enumerable.Range(t * 4 + 1, 4).Select(Eintrag).ToArray()));
        var a = Auslosung(Rundenart.TopfLiga, Auslosungsart.TopfZuordnung, lostoepfe: toepfe);
        a.TurnierRunde!.GegnerJeTopf = gegnerJeTopf;

        _validator.Validieren(a, AlleEintraege(a)).IstGueltig.Should().Be(gueltig);
    }

    // ══════════════════════════════════════════════════════════════════════════
    // UNGÜLTIGE KOMBINATIONEN — Auslosungsart + Rundenart
    // ══════════════════════════════════════════════════════════════════════════

    [Fact]
    public void Gruppenphase_TopfZuordnung_WirdAbgelehnt()
    {
        var topf1 = Topf(1, 1, Eintrag(1), Eintrag(2));
        var topf2 = Topf(2, 2, Eintrag(3), Eintrag(4));
        var a     = Auslosung(Rundenart.Gruppenphase, Auslosungsart.TopfZuordnung,
                              gruppenAnzahl: 2, lostoepfe: [topf1, topf2]);

        var ergebnis = _validator.Validieren(a, AlleEintraege(a));

        ergebnis.IstUngueltig.Should().BeTrue();
        ergebnis.Fehler.Should().ContainMatch("*Ligaphase*");
    }

    [Fact]
    public void Gruppenphase_GruppensiegerGegenGruppenzweite_WirdAbgelehnt()
    {
        var topf1 = Topf(1, 1, Enumerable.Range(1, 4).Select(Eintrag).ToArray());
        var topf2 = Topf(2, 2, Enumerable.Range(5, 4).Select(Eintrag).ToArray());
        var a     = Auslosung(Rundenart.Gruppenphase, Auslosungsart.GruppensiegerGegenGruppenzweite,
                              gruppenAnzahl: 2, lostoepfe: [topf1, topf2]);

        var ergebnis = _validator.Validieren(a, AlleEintraege(a));

        ergebnis.IstUngueltig.Should().BeTrue();
        ergebnis.Fehler.Should().ContainMatch("*K.O.-Runden*");
    }

    [Fact]
    public void Liga_GruppensiegerGegenGruppenzweite_WirdAbgelehnt()
    {
        var topf1 = Topf(1, 1, Enumerable.Range(1, 4).Select(Eintrag).ToArray());
        var topf2 = Topf(2, 2, Enumerable.Range(5, 4).Select(Eintrag).ToArray());
        var a     = Auslosung(Rundenart.Liga, Auslosungsart.GruppensiegerGegenGruppenzweite,
                              lostoepfe: [topf1, topf2]);

        var ergebnis = _validator.Validieren(a, AlleEintraege(a));

        ergebnis.IstUngueltig.Should().BeTrue();
        ergebnis.Fehler.Should().ContainMatch("*K.O.-Runden*");
    }

    [Fact]
    public void SchweizerSystem_GruppensiegerGegenGruppenzweite_WirdAbgelehnt()
    {
        var topf1 = Topf(1, 1, Enumerable.Range(1, 4).Select(Eintrag).ToArray());
        var topf2 = Topf(2, 2, Enumerable.Range(5, 4).Select(Eintrag).ToArray());
        var a     = Auslosung(Rundenart.SchweizerSystem, Auslosungsart.GruppensiegerGegenGruppenzweite,
                              lostoepfe: [topf1, topf2]);

        var ergebnis = _validator.Validieren(a, AlleEintraege(a));

        ergebnis.IstUngueltig.Should().BeTrue();
        ergebnis.Fehler.Should().ContainMatch("*K.O.-Runden*");
    }

    [Fact]
    public void KoRunde_TopfZuordnung_WirdAbgelehnt()
    {
        var topf1 = Topf(1, 1, Eintrag(1), Eintrag(2));
        var topf2 = Topf(2, 2, Eintrag(3), Eintrag(4));
        var a     = Auslosung(Rundenart.KoRunde, Auslosungsart.TopfZuordnung, lostoepfe: [topf1, topf2]);

        var ergebnis = _validator.Validieren(a, AlleEintraege(a));

        ergebnis.IstUngueltig.Should().BeTrue();
        ergebnis.Fehler.Should().ContainMatch("*K.O.-Runden*");
    }

    [Fact]
    public void Finale_TopfZuordnung_WirdAbgelehnt()
    {
        var topf1 = Topf(1, 1, Eintrag(1));
        var topf2 = Topf(2, 2, Eintrag(2));
        var a     = Auslosung(Rundenart.Finale, Auslosungsart.TopfZuordnung, lostoepfe: [topf1, topf2]);

        var ergebnis = _validator.Validieren(a, AlleEintraege(a));

        ergebnis.IstUngueltig.Should().BeTrue();
        ergebnis.Fehler.Should().ContainMatch("*K.O.-Runden*");
    }

    // ══════════════════════════════════════════════════════════════════════════
    // UNGÜLTIGE KOMBINATIONEN — Gruppenphase-Struktur
    // ══════════════════════════════════════════════════════════════════════════

    [Fact]
    public void Gruppenphase_FehlendaGruppenAnzahl_WirdAbgelehnt()
    {
        var topf = Topf(1, 1, Enumerable.Range(1, 8).Select(Eintrag).ToArray());
        var a    = Auslosung(Rundenart.Gruppenphase, Auslosungsart.Zufall,
                             gruppenAnzahl: null, lostoepfe: [topf]);

        var ergebnis = _validator.Validieren(a, AlleEintraege(a));

        ergebnis.IstUngueltig.Should().BeTrue();
        ergebnis.Fehler.Should().ContainMatch("*Gruppenanzahl*");
    }

    [Fact]
    public void Gruppenphase_TeamsNichtGleichmaessigVerteilbar_WirdAbgelehnt()
    {
        // 7 Teams auf 2 Gruppen → 7 % 2 = 1 → nicht teilbar
        var topf = Topf(1, 1, Enumerable.Range(1, 7).Select(Eintrag).ToArray());
        var a    = Auslosung(Rundenart.Gruppenphase, Auslosungsart.Zufall,
                             gruppenAnzahl: 2, lostoepfe: [topf]);

        var ergebnis = _validator.Validieren(a, AlleEintraege(a));

        ergebnis.IstUngueltig.Should().BeTrue();
        ergebnis.Fehler.Should().ContainMatch("*gleichmäßig*");
    }

    [Fact]
    public void Gruppenphase_NachToepfen_TopfZuGross_WirdAbgelehnt()
    {
        // 4 Gruppen, aber Topf 1 hat 5 statt 4 Teams → falsche Topfgröße
        var topf1 = Topf(1, 1, Enumerable.Range(1, 5).Select(Eintrag).ToArray());
        var topf2 = Topf(2, 2, Enumerable.Range(6, 3).Select(Eintrag).ToArray());
        var a     = Auslosung(Rundenart.Gruppenphase, Auslosungsart.NachToepfen,
                              gruppenAnzahl: 4, lostoepfe: [topf1, topf2]);

        var ergebnis = _validator.Validieren(a, AlleEintraege(a));

        ergebnis.IstUngueltig.Should().BeTrue();
        ergebnis.Fehler.Should().ContainMatch("*Topf*");
    }

    // ══════════════════════════════════════════════════════════════════════════
    // UNGÜLTIGE KOMBINATIONEN — allgemeine Strukturprüfungen
    // ══════════════════════════════════════════════════════════════════════════

    [Fact]
    public void KeineTeilnehmer_WirdAbgelehnt()
    {
        var a = Auslosung(Rundenart.KoRunde, Auslosungsart.Zufall);

        var ergebnis = _validator.Validieren(a, []);

        ergebnis.IstUngueltig.Should().BeTrue();
        ergebnis.Fehler.Should().ContainMatch("*Keine Teilnehmer*");
    }

    [Fact]
    public void NurEinTeilnehmer_WirdAbgelehnt()
    {
        var topf = Topf(1, 1, Eintrag(1));
        var a    = Auslosung(Rundenart.KoRunde, Auslosungsart.Zufall, lostoepfe: [topf]);

        var ergebnis = _validator.Validieren(a, AlleEintraege(a));

        ergebnis.IstUngueltig.Should().BeTrue();
        ergebnis.Fehler.Should().ContainMatch("*Mindestens 2*");
    }

    [Fact]
    public void LeererLostopf_WirdAbgelehnt()
    {
        var leererTopf = Topf(1, 1);
        var vollerTopf = Topf(2, 2, Eintrag(1), Eintrag(2));
        var a          = Auslosung(Rundenart.KoRunde, Auslosungsart.Zufall,
                                   lostoepfe: [leererTopf, vollerTopf]);

        var ergebnis = _validator.Validieren(a, AlleEintraege(a));

        ergebnis.IstUngueltig.Should().BeTrue();
        ergebnis.Fehler.Should().ContainMatch("*leer*");
    }

    [Fact]
    public void NachToepfen_OhneToepfe_WirdAbgelehnt()
    {
        // NachToepfen benötigt mindestens 2 Töpfe (paarweise)
        // 1 Topf → NachToepfenAusloesen iteriert paarweise und liefert 0 Ergebnisse,
        // aber Validator prüft "mindestens einen Lostopf" — kein Fehler für 1 Topf allein.
        // Relevant: NachToepfen ohne Topf überhaupt (keine Lostoepfe)
        var ohneToepfe = Auslosung(Rundenart.KoRunde, Auslosungsart.NachToepfen);
        var ergebnis   = _validator.Validieren(ohneToepfe, []);

        ergebnis.IstUngueltig.Should().BeTrue();
        ergebnis.Fehler.Should().ContainMatch("*Keine Teilnehmer*");
    }

    [Fact]
    public void MannschaftInMehrerenToepfen_WirdAbgelehnt()
    {
        // Team 1 ist in Topf 1 UND Topf 2
        var team1 = Eintrag(1);
        var team1Duplikat = new LostopfEintrag { Id = 10, MannschaftId = 1, Mannschaft = Team(1) };
        var topf1 = Topf(1, 1, team1, Eintrag(2));
        var topf2 = Topf(2, 2, team1Duplikat, Eintrag(3));
        var a     = Auslosung(Rundenart.KoRunde, Auslosungsart.NachToepfen, lostoepfe: [topf1, topf2]);

        var ergebnis = _validator.Validieren(a, AlleEintraege(a));

        ergebnis.IstUngueltig.Should().BeTrue();
        ergebnis.Fehler.Should().ContainMatch("*mehreren Lostöpfen*");
    }

    [Fact]
    public void TopfZuordnung_UngleicheToepfe_WirdAbgelehnt()
    {
        var topf1 = Topf(1, 1, Eintrag(1), Eintrag(2), Eintrag(3));
        var topf2 = Topf(2, 2, Eintrag(4), Eintrag(5));
        var a     = Auslosung(Rundenart.Liga, Auslosungsart.TopfZuordnung, lostoepfe: [topf1, topf2]);

        var ergebnis = _validator.Validieren(a, AlleEintraege(a));

        ergebnis.IstUngueltig.Should().BeTrue();
        ergebnis.Fehler.Should().ContainMatch("*gleich*");
    }

    [Fact]
    public void TopfZuordnung_NurEinTopf_WirdAbgelehnt()
    {
        var topf = Topf(1, 1, Eintrag(1), Eintrag(2));
        var a    = Auslosung(Rundenart.Liga, Auslosungsart.TopfZuordnung, lostoepfe: [topf]);

        var ergebnis = _validator.Validieren(a, AlleEintraege(a));

        ergebnis.IstUngueltig.Should().BeTrue();
        ergebnis.Fehler.Should().ContainMatch("*2 Lostöpfe*");
    }

    [Fact]
    public void Zufall_MehrereToepfe_WirdAbgelehnt()
    {
        var topf1 = Topf(1, 1, Eintrag(1), Eintrag(2));
        var topf2 = Topf(2, 2, Eintrag(3), Eintrag(4));
        var a     = Auslosung(Rundenart.KoRunde, Auslosungsart.Zufall, lostoepfe: [topf1, topf2]);

        var ergebnis = _validator.Validieren(a, AlleEintraege(a));

        ergebnis.IstUngueltig.Should().BeTrue();
        ergebnis.Fehler.Should().ContainMatch("*1 Lostopf*");
    }

    [Fact]
    public void NachToepfen_PaarungsModus_EinTopf_WirdAbgelehnt()
    {
        // KoRunde = Paarungsmodus: NachToepfen paart Topf 1↔2 usw. — 1 Topf liefert keine Paarung.
        var topf = Topf(1, 1, Eintrag(1), Eintrag(2));
        var a    = Auslosung(Rundenart.KoRunde, Auslosungsart.NachToepfen, lostoepfe: [topf]);

        var ergebnis = _validator.Validieren(a, AlleEintraege(a));

        ergebnis.IstUngueltig.Should().BeTrue();
        ergebnis.Fehler.Should().ContainMatch("*mindestens 2 Lostöpfe*");
        ergebnis.Fehler.Should().ContainMatch("*Nach Töpfen*");
    }

    [Fact]
    public void NachToepfen_PaarungsModus_UngeradeAnzahlToepfe_WirdAbgelehnt()
    {
        // 3 Töpfe: Topf 1↔2 werden gepaart, Topf 3 bliebe stillschweigend unverlost.
        var topf1 = Topf(1, 1, Eintrag(1), Eintrag(2));
        var topf2 = Topf(2, 2, Eintrag(3), Eintrag(4));
        var topf3 = Topf(3, 3, Eintrag(5), Eintrag(6));
        var a     = Auslosung(Rundenart.KoRunde, Auslosungsart.NachToepfen, lostoepfe: [topf1, topf2, topf3]);

        var ergebnis = _validator.Validieren(a, AlleEintraege(a));

        ergebnis.IstUngueltig.Should().BeTrue();
        ergebnis.Fehler.Should().ContainMatch("*gerade Anzahl Lostöpfe*");
    }

    [Fact]
    public void NachToepfen_Gruppenphase_EinTopf_IstGueltig()
    {
        // Gruppenphase-Modus verteilt Topf-für-Topf je 1 Team pro Gruppe — kein Paarungsmodus,
        // 1 Topf ist hier gültig (gleichbedeutend mit Zufall, aber explizit).
        var topf = Topf(1, 1, Enumerable.Range(1, 4).Select(Eintrag).ToArray());
        var a    = Auslosung(Rundenart.Gruppenphase, Auslosungsart.NachToepfen, gruppenAnzahl: 4, lostoepfe: [topf]);

        _validator.Validieren(a, AlleEintraege(a)).IstGueltig.Should().BeTrue();
    }

    [Fact]
    public void GruppensiegerGegenGruppenzweite_EinTopf_WirdAbgelehnt()
    {
        var topf = Topf(1, 1, Eintrag(1), Eintrag(2));
        var a    = Auslosung(Rundenart.KoRunde, Auslosungsart.GruppensiegerGegenGruppenzweite, lostoepfe: [topf]);

        var ergebnis = _validator.Validieren(a, AlleEintraege(a));

        ergebnis.IstUngueltig.Should().BeTrue();
        ergebnis.Fehler.Should().ContainMatch("*mindestens 2 Lostöpfe*");
    }

    // ══════════════════════════════════════════════════════════════════════════
    // REGELKONFLIKTE
    // ══════════════════════════════════════════════════════════════════════════

    [Fact]
    public void RegelKonflikt_HeimrechtNachLos_UndHeimrechtNachSetzliste_WirdAbgelehnt()
    {
        var topf = Topf(1, 1, Enumerable.Range(1, 4).Select(Eintrag).ToArray());
        var a    = Auslosung(Rundenart.KoRunde, Auslosungsart.Zufall, lostoepfe: [topf],
            regeln:
            [
                Regel(AuslosungsRegelArt.HeimrechtNachLos),
                Regel(AuslosungsRegelArt.HeimrechtNachSetzliste)
            ]);

        var ergebnis = _validator.Validieren(a, AlleEintraege(a));

        ergebnis.IstUngueltig.Should().BeTrue();
        ergebnis.Fehler.Should().ContainMatch("*schließen sich gegenseitig aus*");
    }

    // ══════════════════════════════════════════════════════════════════════════
    // LÜCKEN VOR DER ZERLEGUNG (#499) — exakte Meldungen
    // ══════════════════════════════════════════════════════════════════════════

    [Fact]
    public void PlatzhalterInMehrerenToepfen_WirdAbgelehnt()
    {
        var topf1 = Topf(1, 1, Eintrag(1), new LostopfEintrag { Id = 20, PlatzhalterName = "Sieger A" });
        var topf2 = Topf(2, 2, Eintrag(2), new LostopfEintrag { Id = 21, PlatzhalterName = "Sieger A" });
        var a     = Auslosung(Rundenart.KoRunde, Auslosungsart.NachToepfen, lostoepfe: [topf1, topf2]);

        var ergebnis = _validator.Validieren(a, AlleEintraege(a));

        ergebnis.Fehler.Should().Equal("Platzhalter 'Sieger A' ist in mehreren Lostöpfen vorhanden.");
    }

    [Fact]
    public void Rundenerwartung_ZuWenigTeams_OhneFreilos_WirdAbgelehnt()
    {
        var topf = Topf(1, 1, Enumerable.Range(1, 6).Select(Eintrag).ToArray());
        var a    = Auslosung(Rundenart.KoRunde, Auslosungsart.Zufall, lostoepfe: [topf], eingangsAnzahl: 8);

        var ergebnis = _validator.Validieren(a, AlleEintraege(a));

        ergebnis.Fehler.Should().Equal("Die Runde erwartet 8 Teams, aber es sind erst 6 zugewiesen.");
    }

    [Fact]
    public void Rundenerwartung_MitFreilos_EinTeamWenigerIstGueltig()
    {
        var topf = Topf(1, 1, Enumerable.Range(1, 7).Select(Eintrag).ToArray());
        var a    = Auslosung(Rundenart.KoRunde, Auslosungsart.Zufall, lostoepfe: [topf],
                             regeln: [Regel(AuslosungsRegelArt.FreilosMoeglich)], eingangsAnzahl: 8);

        _validator.Validieren(a, AlleEintraege(a)).IstGueltig.Should().BeTrue();
    }

    [Fact]
    public void Rundenerwartung_MitFreilos_ZweiTeamsWenigerWirdAbgelehnt()
    {
        var topf = Topf(1, 1, Enumerable.Range(1, 6).Select(Eintrag).ToArray());
        var a    = Auslosung(Rundenart.KoRunde, Auslosungsart.Zufall, lostoepfe: [topf],
                             regeln: [Regel(AuslosungsRegelArt.FreilosMoeglich)], eingangsAnzahl: 8);

        var ergebnis = _validator.Validieren(a, AlleEintraege(a));

        ergebnis.Fehler.Should().Equal(
            "Die Runde erwartet 8 Teams (oder mindestens 7 mit Freilos), aber es sind erst 6 zugewiesen.");
    }

    // #548: Das Freilos gilt im Schweizer System immer, ersetzt dort aber kein fehlendes Team.
    [Fact]
    public void Rundenerwartung_SchweizerSystem_EinTeamWenigerWirdAbgelehnt()
    {
        var topf = Topf(1, 1, Enumerable.Range(1, 9).Select(Eintrag).ToArray());
        var a    = Auslosung(Rundenart.SchweizerSystem, Auslosungsart.Zufall, lostoepfe: [topf], eingangsAnzahl: 10);

        _validator.Validieren(a, AlleEintraege(a)).Fehler.Should().Equal(
            "Die Runde erwartet 10 Teams, aber es sind erst 9 zugewiesen.");
    }

    [Fact]
    public void Rundenerwartung_ZuVieleTeams_WirdAbgelehnt()
    {
        var topf = Topf(1, 1, Enumerable.Range(1, 10).Select(Eintrag).ToArray());
        var a    = Auslosung(Rundenart.KoRunde, Auslosungsart.Zufall, lostoepfe: [topf], eingangsAnzahl: 8);

        var ergebnis = _validator.Validieren(a, AlleEintraege(a));

        ergebnis.Fehler.Should().Equal("Die Runde erwartet 8 Teams, aber es sind 10 zugewiesen (2 zu viel).");
    }

    [Fact]
    public void Gruppenphase_NurEineGruppe_WirdAbgelehnt()
    {
        var topf = Topf(1, 1, Enumerable.Range(1, 4).Select(Eintrag).ToArray());
        var a    = Auslosung(Rundenart.Gruppenphase, Auslosungsart.Zufall, gruppenAnzahl: 1, lostoepfe: [topf]);

        var ergebnis = _validator.Validieren(a, AlleEintraege(a));

        ergebnis.Fehler.Should().Equal(
            "Gruppenphase: Die Runde benötigt eine definierte Gruppenanzahl (mindestens 2).");
    }

    [Fact]
    public void MehrereFehler_KommenInDerReihenfolgeDerPruefschritte()
    {
        // Ein Topf leer, ein Team doppelt, zu viele Teams für die Runde, Heimrecht-Konflikt.
        var team1 = Eintrag(1);
        var topf1 = Topf(1, 1, team1, Eintrag(2), Eintrag(3));
        var topf2 = Topf(2, 2, new LostopfEintrag { Id = 10, MannschaftId = 1, Mannschaft = Team(1) }, Eintrag(4));
        var topf3 = Topf(3, 3);
        var a     = Auslosung(Rundenart.KoRunde, Auslosungsart.Zufall, lostoepfe: [topf1, topf2, topf3],
                              regeln: [Regel(AuslosungsRegelArt.HeimrechtNachLos), Regel(AuslosungsRegelArt.HeimrechtNachSetzliste)],
                              eingangsAnzahl: 4);

        var ergebnis = _validator.Validieren(a, AlleEintraege(a));

        ergebnis.Fehler.Should().Equal(
            "Lostopf 'Topf 3' ist leer.",
            "Mannschaft 'Team 1' ist in mehreren Lostöpfen vorhanden.",
            "Auslosungsart 'Zufällig' erfordert genau 1 Lostopf (keine Topf-Struktur). Bitte zusammenführen oder Auslosungsart wechseln.",
            "Die Runde erwartet 4 Teams, aber es sind 5 zugewiesen (1 zu viel).",
            "Regelkonflikt: 'Heimrecht nach Los', 'Heimrecht nach Setzliste' legen alle das Heimrecht fest und schließen sich gegenseitig aus.");
    }

    [Fact]
    public void PaarungValidieren_GleichesLandBeiAktiverRegel_WirdAbgelehnt()
    {
        var kandidat = new Mannschaft { Id = 1, Name = "Team 1", LandId = 7 };
        var gewaehlt = new Mannschaft { Id = 2, Name = "Team 2", LandId = 7 };

        var ergebnis = _validator.PaarungValidieren(kandidat, gewaehlt, [Regel(AuslosungsRegelArt.KeinGleichesLand)]);

        ergebnis.Fehler.Should().Equal(
            "Regel 'KeinGleichesLand': 'Team 1' und 'Team 2' sind aus demselben Land und dürfen nicht gepaart werden.");
    }

    [Fact]
    public void PaarungValidieren_OhneRegelOderOhneErstesTeam_IstGueltig()
    {
        var kandidat = new Mannschaft { Id = 1, Name = "Team 1", LandId = 7 };
        var gewaehlt = new Mannschaft { Id = 2, Name = "Team 2", LandId = 7 };

        _validator.PaarungValidieren(kandidat, gewaehlt, []).IstGueltig.Should().BeTrue();
        _validator.PaarungValidieren(kandidat, null, [Regel(AuslosungsRegelArt.KeinGleichesLand)]).IstGueltig.Should().BeTrue();
    }

    // ══════════════════════════════════════════════════════════════════════════
    // VERBAND-QUOTEN (Issue #146/#27)
    // ══════════════════════════════════════════════════════════════════════════

    private static LostopfEintrag EintragMitVerband(int id, int verbandId) =>
        new() { Id = id, MannschaftId = id, Mannschaft = new Mannschaft { Id = id, Name = $"Team {id}", Land = new Land { VerbandId = verbandId } } };

    private static VerbandsQuote Quote(int verbandId, int anzahl) =>
        new() { VerbandId = verbandId, Anzahl = anzahl };

    [Fact]
    public void VerbandQuote_GenauErfuellt_IstGueltig()
    {
        var topf = Topf(1, 1, [EintragMitVerband(1, verbandId: 10), EintragMitVerband(2, verbandId: 10), EintragMitVerband(3, verbandId: 20)]);
        var a    = Auslosung(Rundenart.KoRunde, Auslosungsart.Zufall, lostoepfe: [topf]);

        var ergebnis = _validator.Validieren(a, AlleEintraege(a), [Quote(10, anzahl: 2)]);

        ergebnis.IstGueltig.Should().BeTrue();
    }

    [Fact]
    public void VerbandQuote_Ueberschritten_IstGueltig()
    {
        // Die Quote ist eine Mindestzahl (#572), das dritte Team belegt einen freien Platz.
        var topf = Topf(1, 1, [EintragMitVerband(1, verbandId: 10), EintragMitVerband(2, verbandId: 10), EintragMitVerband(3, verbandId: 10)]);
        var a    = Auslosung(Rundenart.KoRunde, Auslosungsart.Zufall, lostoepfe: [topf]);

        _validator.Validieren(a, AlleEintraege(a), [Quote(10, anzahl: 2)]).IstGueltig.Should().BeTrue();
    }

    [Fact]
    public void VerbandQuote_Unterschritten_WirdAbgelehnt()
    {
        var topf = Topf(1, 1, [EintragMitVerband(1, verbandId: 10), EintragMitVerband(2, verbandId: 20)]);
        var a    = Auslosung(Rundenart.KoRunde, Auslosungsart.Zufall, lostoepfe: [topf]);

        var ergebnis = _validator.Validieren(a, AlleEintraege(a), [Quote(10, anzahl: 2)]);

        ergebnis.IstUngueltig.Should().BeTrue();
        ergebnis.Fehler.Should().ContainMatch("*mindestens 2*");
    }

    [Fact]
    public void VerbandQuote_OhneKonfigurierteQuoten_WirdNichtGeprueft()
    {
        var topf = Topf(1, 1, [EintragMitVerband(1, verbandId: 10), EintragMitVerband(2, verbandId: 10), EintragMitVerband(3, verbandId: 10)]);
        var a    = Auslosung(Rundenart.KoRunde, Auslosungsart.Zufall, lostoepfe: [topf]);

        _validator.Validieren(a, AlleEintraege(a)).IstGueltig.Should().BeTrue();
    }

    // ══════════════════════════════════════════════════════════════════════════
    // LANDES-QUOTEN (Issue #189)
    // ══════════════════════════════════════════════════════════════════════════

    private static LostopfEintrag EintragMitLand(int id, int landId) =>
        new() { Id = id, MannschaftId = id, Mannschaft = new Mannschaft { Id = id, Name = $"Team {id}", LandId = landId } };

    private static LandesQuote LandQuote(int landId, int anzahl) =>
        new() { LandId = landId, Anzahl = anzahl };

    [Fact]
    public void LandesQuote_GenauErfuellt_IstGueltig()
    {
        var topf = Topf(1, 1, [EintragMitLand(1, landId: 10), EintragMitLand(2, landId: 10), EintragMitLand(3, landId: 20)]);
        var a    = Auslosung(Rundenart.KoRunde, Auslosungsart.Zufall, lostoepfe: [topf]);

        var ergebnis = _validator.Validieren(a, AlleEintraege(a), landesQuoten: [LandQuote(10, anzahl: 2)]);

        ergebnis.IstGueltig.Should().BeTrue();
    }

    [Fact]
    public void LandesQuote_Ueberschritten_IstGueltig()
    {
        // Die Quote ist eine Mindestzahl (#572), das dritte Team belegt einen freien Platz.
        var topf = Topf(1, 1, [EintragMitLand(1, landId: 10), EintragMitLand(2, landId: 10), EintragMitLand(3, landId: 10)]);
        var a    = Auslosung(Rundenart.KoRunde, Auslosungsart.Zufall, lostoepfe: [topf]);

        _validator.Validieren(a, AlleEintraege(a), landesQuoten: [LandQuote(10, anzahl: 2)]).IstGueltig.Should().BeTrue();
    }

    [Fact]
    public void LandesQuote_Unterschritten_WirdAbgelehnt()
    {
        var topf = Topf(1, 1, [EintragMitLand(1, landId: 10), EintragMitLand(2, landId: 20)]);
        var a    = Auslosung(Rundenart.KoRunde, Auslosungsart.Zufall, lostoepfe: [topf]);

        var ergebnis = _validator.Validieren(a, AlleEintraege(a), landesQuoten: [LandQuote(10, anzahl: 2)]);

        ergebnis.IstUngueltig.Should().BeTrue();
        ergebnis.Fehler.Should().ContainMatch("*mindestens 2*");
    }

    [Fact]
    public void LandesQuote_OhneKonfigurierteQuoten_WirdNichtGeprueft()
    {
        var topf = Topf(1, 1, [EintragMitLand(1, landId: 10), EintragMitLand(2, landId: 10), EintragMitLand(3, landId: 10)]);
        var a    = Auslosung(Rundenart.KoRunde, Auslosungsart.Zufall, lostoepfe: [topf]);

        _validator.Validieren(a, AlleEintraege(a)).IstGueltig.Should().BeTrue();
    }

    [Fact]
    public void LandesQuote_KontingenteEinesLandes_ZaehlenZusammen()
    {
        var topf = Topf(1, 1, [EintragMitLand(1, landId: 10), EintragMitLand(2, landId: 10), EintragMitLand(3, landId: 20)]);
        var a    = Auslosung(Rundenart.KoRunde, Auslosungsart.Zufall, lostoepfe: [topf]);
        LandesQuote[] kontingente =
        [
            new() { LandId = 10, Spielklasse = 1, AbPlatz = 1, Anzahl = 2 },
            new() { LandId = 10, Spielklasse = 2, AbPlatz = 1, Anzahl = 1 },
        ];

        _validator.Validieren(a, AlleEintraege(a), landesQuoten: kontingente)
            .Fehler.Should().ContainSingle().Which.Should().Be("Landes-Quote 'Land 10': mindestens 3 Team(s) erforderlich, aber 2 zugewiesen.");
    }

    // ── Gastquoten (#373) ─────────────────────────────────────────────────────

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public void Validieren_Gastquote_IstEineObergrenze(int gaeste, bool gueltig)
    {
        var teams = Enumerable.Range(1, gaeste)
            .Select(i => new LostopfEintrag
            {
                Id = i, MannschaftId = i,
                Mannschaft = new Mannschaft { Id = i, Name = $"Team {i}", Land = new Land { Id = i, VerbandId = 2 } },
            })
            .Concat([new LostopfEintrag { Id = 90, PlatzhalterName = "A" }, new LostopfEintrag { Id = 91, PlatzhalterName = "B" }])
            .ToArray();
        var a = Auslosung(Rundenart.Liga, Auslosungsart.Zufall, lostoepfe: [Topf(1, 1, teams)]);
        var quoten = new[] { new VerbandsQuote { VerbandId = 2, Anzahl = 2 } };

        var ergebnis = _validator.Validieren(a, AlleEintraege(a), quoten, gastverbaende: new HashSet<int> { 2 });

        ergebnis.IstGueltig.Should().Be(gueltig);
        if (!gueltig) ergebnis.Fehler.Should().ContainSingle().Which.Should().Contain("höchstens 2 Team(s) erlaubt");
    }
}
