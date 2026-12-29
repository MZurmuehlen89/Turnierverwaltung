using FluentAssertions;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Tests.Zugaenge;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>#865 K3: Wer die Auslosung nur ansieht, bekommt dieselbe Ansicht wie der Administrator, obwohl er keine ganze
/// Rangliste mehr lesen darf.</summary>
public class AuslosungOhneRechtTests
{
    [Fact]
    public async Task Zuschauer_SiehtTeilnehmerpoolUndRanglisteWieDerAdministrator()
    {
        var alsAdministrator = await AnsichtAsync(_ => Benutzer.Administrator);
        var alsZuschauer = await AnsichtAsync(turnier => ZugangsUmgebung.Mitglied(Benutzergruppe.Zuschauer, turnier));

        alsAdministrator.Pool.Should().NotBeEmpty();
        alsAdministrator.Rangliste.Should().Be("Vereinsrangliste");
        alsZuschauer.Should().BeEquivalentTo(alsAdministrator, o => o.WithStrictOrdering());
    }

    private sealed record Ansicht(IReadOnlyList<string> Pool, string Rangliste, string? Fehler);

    private static async Task<Ansicht> AnsichtAsync(Func<int, Benutzer> benutzer)
    {
        var sitzung = ZugangsUmgebung.Als(Benutzer.Administrator);
        using var umgebung = new ViewModelUmgebung(d => d.AddSingleton<IAktuellerBenutzer>(sitzung));
        var (turnier, auslosung) = await AuslosungTestaufbau.AnlegenAsync(umgebung, quote: true);
        umgebung.Kontext.TurnierRunden.Single(r => r.Id == auslosung.TurnierRundeId).StandardRanglisteId =
            umgebung.Kontext.Ranglisten.Single().Id;
        await umgebung.Kontext.SaveChangesAsync();
        umgebung.Kontext.ChangeTracker.Clear();
        sitzung.Setzen(benutzer(turnier.Id));

        var viewModel = umgebung.Erzeugen<AuslosungViewModel>();
        await viewModel.RanglistenLadenAsync();
        await AuslosungTestaufbau.OeffnenAsync(viewModel, turnier);

        return new(
            [.. viewModel.Teilnehmerpool.Gruppen.SelectMany(g => g).Select(z => $"{z.Rang} {z.Teilnehmer.AnzeigeName}")],
            viewModel.Arbeitsbereich.AusgewaehlteRanglisteOption.Anzeige,
            viewModel.Fehlermeldung);
    }
}
