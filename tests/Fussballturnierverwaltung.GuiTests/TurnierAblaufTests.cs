using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;
using GuiTest.Framework;
using static Fussballturnierverwaltung.GuiTests.MiniTurnier;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Kernablauf (#522): Turnier aus Vorlage anlegen → Runde für Runde auslosen und simulieren → der Spielplan
/// zeigt alle Spiele und der Turnierbaum (#534) in beiden Ansichten dieselben K.-o.-Spiele, das Siegerfeld den
/// Finalsieger. Die Fachinvarianten des Ablaufs (K.-o.-Folge, Gesamtbilanz, Platzierungen, Halbfinale über Kreuz)
/// prüft <c>GruppenUndKoAblaufTests</c> als Unit-Test (#775); hier bleibt die Verdrahtung und die Anzeige des
/// Baums. Der Seed (4711) macht einen Fehlschlag reproduzierbar.</summary>
public sealed class TurnierAblaufTests(TurnierverwaltungApp app) : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    [Fact]
    public void MiniTurnier_KomplettDurchgespielt_ZeigtSpielplanUndTurnierbaum()
    {
        var (turnier, auslosung) = GruppenauslosungVorbereiten(app.Hauptfenster);
        auslosung.Durchfuehren();
        var spiele = new Dictionary<string, IReadOnlyList<SpielZeile>>
        {
            [GRUPPENPHASE] = turnier.RundeSimulieren(GRUPPENPHASE, SPIELE_GRUPPENPHASE),
        };
        foreach (var (runde, anzahl) in KoRunden)
        {
            var koAuslosung = turnier.Auslosung();
            koAuslosung.Anlegen(runde);
            koAuslosung.ToepfeAutomatischBefuellen();
            koAuslosung.Durchfuehren();
            spiele[runde] = turnier.RundeSimulieren(runde, anzahl);
        }

        var spielplan = turnier.Spielplan();
        var fortschritt = spielplan.Fortschritt;
        var baum = BaumLesen(spielplan);

        fortschritt.Should().Be((SPIELE_GESAMT, SPIELE_GESAMT));
        string sieger = spiele[FINALE].Single().Sieger!;
        BaumZeigtDieKoSpiele(baum, spiele, sieger);
        TestContext.Current.TestOutputHelper?.WriteLine($"Turniersieger: {sieger}");
    }

    /// <summary>K4 (#780): Der Dienstaufbau (<c>Szenarioaufbau</c>) ergibt dasselbe Turnier wie der Klickweg – je Runde
    /// dieselben Paarungen, Ergebnisse und Sieger. Weicht ein ViewModel vom Dienstaufbau ab (ein Schritt mehr, eine andere
    /// Reihenfolge), zeigt das hier und nicht erst in einem Szenario, das auf dem Aufbau steht.</summary>
    [Fact]
    public async Task MiniTurnier_PerDienstAufgebaut_ErgibtDasselbeWieDerKlickweg()
    {
        string perKlick = KlickturnierDurchspielen();
        string perDienst = Aufbauen(app.Aufbau, Stand.Komplett);

        var klick = await TestTurniere.SpielstaendeLesenAsync(app.Datenbank, perKlick);
        var dienst = await TestTurniere.SpielstaendeLesenAsync(app.Datenbank, perDienst);

        klick.Should().HaveCount(SPIELE_GESAMT);
        dienst.Should().Equal(klick, "der Dienstaufbau muss denselben Zustand ergeben wie die Klicks");
    }

    private string KlickturnierDurchspielen()
    {
        var (turnier, auslosung) = GruppenauslosungVorbereiten(app.Hauptfenster);
        string name = turnier.GewaehltesTurnier;
        auslosung.Durchfuehren();
        turnier.RundeSimulieren(GRUPPENPHASE, SPIELE_GRUPPENPHASE);
        foreach (var (runde, anzahl) in KoRunden)
        {
            var koAuslosung = turnier.Auslosung();
            koAuslosung.Anlegen(runde);
            koAuslosung.ToepfeAutomatischBefuellen();
            koAuslosung.Durchfuehren();
            turnier.RundeSimulieren(runde, anzahl);
        }
        return name;
    }

    public void Dispose() => app.BeiFehlschlagBelegeSichern();

    // ── Turnierbaum lesen ─────────────────────────────────────────────────────

    private sealed record BaumStand(
        IReadOnlyList<BaumKarte> Rundenweise, string SiegerRundenweise,
        IReadOnlyList<BaumKarte> Gesamt, string SiegerGesamt);

    /// <summary>Rundenweise: Halbfinale | Spiel um Platz 3, dann Spiel um Platz 3 | Finale mit dem Siegerfeld unter
    /// der Finalkarte. Danach die Gesamtübersicht mit allen K.-o.-Spielen und dem Siegerfeld über dem Finale.</summary>
    private static BaumStand BaumLesen(SpielplanReiter spielplan)
    {
        spielplan.RundeWaehlen(HALBFINALE);
        var baum = spielplan.Turnierbaum();
        baum.WarteAufFenster(HALBFINALE, SPIEL_UM_PLATZ_DREI);
        var rundenweise = baum.KartenNachAufbau(3).ToList();
        baum.NaechsteRunde();
        baum.WarteAufFenster(SPIEL_UM_PLATZ_DREI, FINALE);
        rundenweise.AddRange(baum.KartenNachAufbau(2));
        string siegerRundenweise = Wait.UntilFound(() => baum.Turniersieger is { Length: > 0 } s ? s : null,
            Wait.DefaultTimeout, "Siegerfeld unter der Finalkarte");

        baum.GesamtuebersichtZeigen();
        var gesamt = baum.KartenNachAufbau(SPIELE_GESAMT - SPIELE_GRUPPENPHASE);
        string siegerGesamt = Wait.UntilFound(() => baum.Turniersieger is { Length: > 0 } s ? s : null,
            Wait.DefaultTimeout, "Siegerfeld der Gesamtübersicht");
        baum.RundenweiseZeigen();
        return new BaumStand(rundenweise.Distinct().ToList(), siegerRundenweise, gesamt, siegerGesamt);
    }

    // ── Anzeige ───────────────────────────────────────────────────────────────

    /// <summary>Beide Ansichten des Baums zeigen genau die K.-o.-Spiele des Spielplans mit ihrem Stand, das
    /// Siegerfeld den Finalsieger.</summary>
    private static void BaumZeigtDieKoSpiele(
        BaumStand baum, Dictionary<string, IReadOnlyList<SpielZeile>> spiele, string sieger)
    {
        var koSpiele = KoRunden.SelectMany(r => spiele[r.Runde]).Select(s => (s.Heim, s.Ergebnis, s.Auswaerts)).ToList();
        baum.Rundenweise.Select(k => (k.Heim, k.Ergebnis, k.Auswaerts)).Should().BeEquivalentTo(koSpiele,
            "die rundenweise Ansicht zeigt die K.-o.-Spiele wie der Spielplan");
        baum.Gesamt.Select(k => (k.Heim, k.Ergebnis, k.Auswaerts)).Should().BeEquivalentTo(koSpiele,
            "die Gesamtübersicht zeigt die K.-o.-Spiele wie der Spielplan");
        (baum.SiegerRundenweise, baum.SiegerGesamt).Should().Be((sieger, sieger), "das Siegerfeld zeigt den Finalsieger");
    }
}
