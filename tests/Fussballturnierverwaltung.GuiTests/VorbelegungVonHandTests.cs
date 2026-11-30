using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;
using static Fussballturnierverwaltung.GuiTests.HandTurnier;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Vorbelegung einer Runde mit fest vorgegebener Paarung (#531). Eigene Klasse und damit eigene App-Sitzung,
/// siehe <see cref="HandTurnier"/>.</summary>
public sealed class VorbelegungVonHandTests(TurnierverwaltungApp app) : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    /// <summary>Vorbelegung des Halbfinales: Teams per Doppelklick setzen und per Rechtsklick wieder herausnehmen,
    /// abschließen, zurücksetzen. Abgeschlossen steht der Spielplan des Halbfinales mit den gesetzten Paarungen da.</summary>
    public static TheoryData<int> Durchlaeufe => [.. Enumerable.Range(1, 20)];

    [Theory]
    [MemberData(nameof(Durchlaeufe))]
    public void Vorbelegung_SetzenEntfernenAbschliessenZuruecksetzen(int durchlauf)
    {
        string name = EindeutigerName();
        var vorbelegung = RundenAufbauen(app.Hauptfenster, name).Vorbelegung();
        vorbelegung.RundeWaehlen(HALBFINALE);
        vorbelegung.Plaetze.Should().Equal(Enumerable.Repeat(VorbelegungReiter.FREI, 4));
        vorbelegung.Verfuegbar.Should().BeEquivalentTo(KreuzPaarungen);

        foreach (var platzhalter in KreuzPaarungen)
            vorbelegung.Platzieren(platzhalter);
        vorbelegung.Plaetze.Should().Equal(KreuzPaarungen);
        vorbelegung.Verfuegbar.Should().BeEmpty();

        vorbelegung.Entfernen(KreuzPaarungen[1]);
        vorbelegung.Plaetze.Should().Equal(KreuzPaarungen[0], VorbelegungReiter.FREI, KreuzPaarungen[2], KreuzPaarungen[3]);
        vorbelegung.Verfuegbar.Should().Equal(KreuzPaarungen[1]);
        vorbelegung.Platzieren(KreuzPaarungen[1]);
        vorbelegung.Abschliessen();

        var spielplan = app.Hauptfenster.TurnierdurchfuehrungOeffnen().Spielplan();
        spielplan.RundeWaehlen(HALBFINALE);
        spielplan.Spiele().Select(s => (s.Heim, s.Auswaerts)).Should().Equal(
            (KreuzPaarungen[0], KreuzPaarungen[1]), (KreuzPaarungen[2], KreuzPaarungen[3]));

        // Nur Diagnose #733: CPU-Last vom Seitenwechsel bis zum ersten Lesen, der Timer der App bleibt bei 120 ms
        using var lastEnde = new CancellationTokenSource();
        var last = Enumerable.Range(0, Environment.ProcessorCount * 2).Select(_ => new Thread(() =>
        {
            while (!lastEnde.IsCancellationRequested) Thread.SpinWait(1000);
        })
        { IsBackground = true }).ToList();
        last.ForEach(t => t.Start());
        string zustand;
        try
        {
            vorbelegung = app.Hauptfenster.TurniereOeffnen().Vorbelegung();
            vorbelegung.RundeWaehlen(HALBFINALE);
            vorbelegung.Notieren("vor dem ersten Lesen");
            zustand = vorbelegung.KnopfZustand();
            vorbelegung.Notieren($"ERSTES LESEN: {zustand}");
        }
        finally
        {
            lastEnde.Cancel();
            last.ForEach(t => t.Join());
        }
        var uhr = System.Diagnostics.Stopwatch.StartNew();
        while (uhr.ElapsedMilliseconds < 2000)
        {
            string jetzt = vorbelegung.KnopfZustand();
            if (jetzt != zustand) vorbelegung.Notieren($"Wechsel: {jetzt}");
            zustand = jetzt;
            Thread.Sleep(20);
        }
        vorbelegung.Notieren($"am Ende: {zustand}");
        vorbelegung.Zuruecksetzen();
        vorbelegung.Verfuegbar.Should().BeEquivalentTo(KreuzPaarungen);
        throw new InvalidOperationException($"DIAG733 #{durchlauf:00} | {string.Join(" | ", vorbelegung.Diagnose)}");
    }

    public void Dispose() => app.BeiFehlschlagBelegeSichern();
}
