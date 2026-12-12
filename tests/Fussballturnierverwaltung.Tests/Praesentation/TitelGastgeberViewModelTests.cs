using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Titelverteidiger als Mehrfachauswahl im Turnierkopf (#577, #731) ohne Oberfläche (#782): Zeilen hinzufügen,
/// Mannschaft wählen, entfernen — was das GUI-Szenario <c>Titelverteidiger_Mehrfachauswahl…</c> bisher mit App und
/// PostgreSQL geprüft hat. Speichern und Neuladen bleiben dem Szenario.</summary>
public class TitelGastgeberViewModelTests
{
    [Fact]
    public async Task Titelverteidiger_HinzufuegenWaehlenEntfernen_MeldetAenderungenUndFuehrtDieKopfzeile()
    {
        using var umgebung = new ViewModelUmgebung();
        umgebung.Vorbereiten(ctx =>
        {
            var verband = new Verband { Name = "UEFA", Kurzname = "UEFA" };
            List<string> namen = ["Spanien", "Frankreich"];
            foreach (var name in namen)
            {
                var land = new Land { Name = name, Kurzname = name[..3], FifaCode = name[..3].ToUpperInvariant(), Verband = verband };
                ctx.Mannschaften.Add(new Mannschaft
                    { Name = name, Kurzname = name[..3], Mannschaftsart = Mannschaftsart.Nationalmannschaft, Land = land });
            }
        });
        var titelGastgeber = umgebung.Erzeugen<TitelGastgeberViewModel>();
        await titelGastgeber.LadenAsync();
        titelGastgeber.NeuesTurnier();
        int geaendert = 0;
        titelGastgeber.Geaendert += () => geaendert++;

        titelGastgeber.TitelverteidigerHinzufuegenCommand.Execute(null);
        titelGastgeber.TitelverteidigerHinzufuegenCommand.Execute(null);
        titelGastgeber.TitelverteidigerIds().Should().BeEmpty("Zeilen ohne gewählte Mannschaft zählen nicht");
        var spanien = titelGastgeber.TitelverteidigerKandidaten.Single(m => m.Name == "Spanien");
        var frankreich = titelGastgeber.TitelverteidigerKandidaten.Single(m => m.Name == "Frankreich");
        titelGastgeber.TitelverteidigerZeilen[0].Mannschaft = spanien;
        titelGastgeber.TitelverteidigerZeilen[1].Mannschaft = frankreich;

        titelGastgeber.TitelverteidigerIds().Should().BeEquivalentTo([spanien.Id, frankreich.Id]);
        titelGastgeber.Kopf.Zusammenfassung.Should().Be("Titelverteidiger: Spanien, Frankreich");
        geaendert.Should().BeGreaterThan(0, "jede Zeile und jede Wahl ist eine Nutzeränderung");

        titelGastgeber.TitelverteidigerEntfernenCommand.Execute(titelGastgeber.TitelverteidigerZeilen[0]);

        titelGastgeber.TitelverteidigerIds().Should().Equal(frankreich.Id);
        titelGastgeber.Kopf.Zusammenfassung.Should().Be("Titelverteidiger: Frankreich");
    }
}
