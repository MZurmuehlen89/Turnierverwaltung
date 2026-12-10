using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Rundenart „Topf-Liga“ (#560), an der Ligaphase der UEFA-Klubwettbewerbe, hier die Champions League
/// (4 Töpfe à 9, je 2 Gegner aus jedem Topf). Nur ausgelost, nicht simuliert – das Rechnen der Tabelle deckt
/// <see cref="LigaTests"/> ab. Die Regeln der Auslosung (kein Gegner aus dem eigenen Land, je Topf zwei Gegner,
/// Heim-/Auswärtshälfte; auch Conference League mit 6 Töpfen) prüft <c>VorlagenAuslosungTests</c> als Unit-Test (#774);
/// hier nur die Verdrahtung. Das Szenario liegt mit 31 s knapp über dem Zeitbudget: Es legt 36 Vereine an und baut
/// den Spielplan mit 144 Spielen, beides ohne Klickweg nicht kürzer.</summary>
public sealed class TopfLigaTests(TurnierverwaltungApp app, TestDatenbank datenbank)
    : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    private const string VARIANTE = "36 Teams · ab 2024/25";
    private const string LIGAPHASE = "Ligaphase";
    private const int TEAMS = 36;
    private const int GEGNER = 8;

    /// <summary>36 Vereine aus sieben Ländern, reihum in die Rangliste: Bei höchstens zwei Gegnern je Land braucht
    /// ein Team in der Champions League mindestens vier fremde Länder. Reihum hat jeder Topf höchstens zwei Vereine
    /// eines Landes, die Auslosung bleibt so gut lösbar.</summary>
    private static readonly (string Land, int Anzahl)[] _laender =
    [
        ("England", 6), ("Deutschland", 6), ("Italien", 6), ("Spanien", 6), ("Frankreich", 6),
        ("Portugal", 3), ("Niederlande", 3),
    ];

    [Fact]
    public async Task Ligaphase_ChampionsLeague_WirdAusgelostUndImSpielplanSichtbar()
    {
        var (rangliste, vereine) = await TestRanglisten.VereineAnlegenAsync(datenbank, _laender);
        string name = app.Hauptfenster.TurnierAusVorlageErstellen("UEFA Champions League", VARIANTE);
        // Die Kontingente der Champions-League-Vorlage (#574) verlangen Vereine aus den Ranglisten ihrer Länder, die
        // Testvereine stehen nur in der eigenen Rangliste. Mit dem Klub-Koeffizienten als Standard-Rangliste (#381)
        // befüllt die App die Töpfe schon beim Anlegen – die eigene Rangliste käme nicht mehr zum Zug.
        await TestTurniere.QuotenEntfernenAsync(datenbank, name);
        await TestTurniere.StandardRanglisteEntfernenAsync(datenbank, name);
        var turnier = app.Hauptfenster.TurnierdurchfuehrungOeffnen(name);
        var auslosung = turnier.Auslosung();
        auslosung.Anlegen(LIGAPHASE);
        auslosung.RanglisteWaehlen(rangliste);
        auslosung.ToepfeAutomatischBefuellen();
        auslosung.Durchfuehren();
        var spielplan = turnier.Spielplan();
        spielplan.RundeWaehlen(LIGAPHASE);
        var spiele = spielplan.SpieleJeSpieltag(GEGNER);

        spiele.Should().HaveCount(TEAMS * GEGNER / 2);
        spiele.SelectMany(s => new[] { s.Heim, s.Auswaerts }).Distinct()
            .Should().BeEquivalentTo(vereine.Select(v => v.Verein));
    }

    public void Dispose() => app.BeiFehlschlagBelegeSichern();
}
