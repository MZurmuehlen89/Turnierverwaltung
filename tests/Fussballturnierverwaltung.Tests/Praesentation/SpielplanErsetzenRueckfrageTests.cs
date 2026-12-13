using FluentAssertions;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Rückfrage vor dem Ersetzen eines Spielplans (#514): nur wenn Ergebnisse verloren gingen, mit dem Text
/// beider Aufrufer.</summary>
public class SpielplanErsetzenRueckfrageTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task OhneErgebnisse_GehtEsOhneDialogWeiter(int spieleOhneErgebnis)
    {
        using var umgebung = new ViewModelUmgebung();
        var rundeId = RundeAnlegen(umgebung, mitErgebnis: 0, ohneErgebnis: spieleOhneErgebnis);

        var weiter = await AuslosenAsync(umgebung, rundeId);

        weiter.Should().BeTrue();
        umgebung.Dialog.Bestaetigungen.Should().BeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MitErgebnissen_EntscheidetDieAntwort(bool antwort)
    {
        using var umgebung = new ViewModelUmgebung();
        var rundeId = RundeAnlegen(umgebung, mitErgebnis: 2, ohneErgebnis: 1);
        umgebung.Dialog.BestaetigenAntwort = antwort;

        var weiter = await AuslosenAsync(umgebung, rundeId);

        weiter.Should().Be(antwort);
        umgebung.Dialog.Bestaetigungen.Should().Equal((
            "Auslosung durchführen",
            "Die Runde hat bereits 2 Spiel(e) mit eingetragenem Ergebnis. Die Auslosung ersetzt den Spielplan der " +
            "Runde, diese Ergebnisse gehen dabei verloren. Trotzdem auslosen?"));
    }

    [Fact]
    public async Task Vorbelegung_NenntDasAbschliessen()
    {
        using var umgebung = new ViewModelUmgebung();
        var rundeId = RundeAnlegen(umgebung, mitErgebnis: 1, ohneErgebnis: 0);

        await SpielplanErsetzenRueckfrage.ErgebnisVerlustBestaetigtAsync(
            umgebung.Erzeugen<SpielplanService>(), umgebung.Dialog, rundeId,
            "Paarung abschließen", "Das Abschließen", "abschließen");

        umgebung.Dialog.Bestaetigungen.Should().Equal((
            "Paarung abschließen",
            "Die Runde hat bereits 1 Spiel(e) mit eingetragenem Ergebnis. Das Abschließen ersetzt den Spielplan der " +
            "Runde, diese Ergebnisse gehen dabei verloren. Trotzdem abschließen?"));
    }

    private static Task<bool> AuslosenAsync(ViewModelUmgebung umgebung, int rundeId) =>
        SpielplanErsetzenRueckfrage.ErgebnisVerlustBestaetigtAsync(
            umgebung.Erzeugen<SpielplanService>(), umgebung.Dialog, rundeId,
            "Auslosung durchführen", "Die Auslosung", "auslosen");

    private static int RundeAnlegen(ViewModelUmgebung umgebung, int mitErgebnis, int ohneErgebnis)
    {
        umgebung.Vorbereiten(ctx =>
        {
            var turnier = ViewModelTestdaten.Turnier(ctx);
            var runde = new TurnierRunde { Name = "Finale", Reihenfolge = 1, Rundenart = Rundenart.Finale };
            turnier.Runden.Add(runde);
            ctx.Spiele.AddRange(Enumerable.Range(1, mitErgebnis + ohneErgebnis).Select(nr => new Spiel
            {
                TurnierInstanz = turnier, TurnierRunde = runde, Spielnummer = nr,
                Ergebnis = nr <= mitErgebnis ? new SpielErgebnis { HeimToreRegulaer = 1 } : null
            }));
        });
        return umgebung.Kontext.TurnierRunden.Single().Id;
    }
}
