using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Web.Components.Formular;
using Fussballturnierverwaltung.Web.Components.Seiten;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#799 K3: Quoten im Browser – Zeilen hinzufügen und entfernen, gesperrte Felder ohne Land und die
/// Fehleranzahl am zugeklappten Bereich. Die Regeln prüfen die ViewModel-Tests der Quoten.</summary>
public class TurnierQuotenTests
{
    [Fact]
    public async Task LandesQuote_OhneLand_SperrtSpielklasseUndAbPlatz_UndLaesstSichEntfernen()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var vm = await VorbereitenAsync(kontext);
        var bereich = kontext.Render<TurnierQuoten>(p => p.Add(s => s.ViewModel, vm));

        await bereich.AusloesenAsync("[data-testid='Turnierkopf.LandesQuoteHinzufuegen']", e => e.Click());

        bereich.WaitForAssertion(() => bereich.Find("[data-testid='Turnierkopf.LandesQuoteSpielklasse']")
            .HasAttribute("disabled").Should().BeTrue());
        bereich.Find("[data-testid='Turnierkopf.LandesQuoteAbPlatz']").HasAttribute("disabled").Should().BeTrue();
        bereich.Find("[data-testid='Turnierkopf.LandesQuoteAnzahl']").HasAttribute("disabled").Should().BeFalse();

        await bereich.AusloesenAsync("[data-testid='Turnierkopf.LandesQuoteEntfernen']", e => e.Click());

        bereich.WaitForAssertion(() => bereich.FindAll("[data-testid='Turnierkopf.LandesQuoteLand']").Should().BeEmpty());
    }

    [Fact]
    public async Task ZugeklappterBereich_HaeltDieZeilenImDomUndZeigtDieFehleranzahl()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var vm = await VorbereitenAsync(kontext);
        vm.VerbandsQuotenZeilen.Add(new VerbandsQuoteZeile { Verband = vm.AlleVerbaende[0] });
        vm.VerbandsQuotenZeilen[0].MeldungenSetzen([new("Anzahl muss größer 0 sein.", "Anzahl")]);

        var bereich = kontext.Render<TurnierQuoten>(p => p.Add(s => s.ViewModel, vm));

        bereich.Find("[data-testid='Turnierkopf.QuotenFehler']").TextContent.Should().Contain("1 Fehler");
        bereich.Find("[data-testid='Turnierkopf.VerbandsQuoteAnzahl']").GetAttribute("aria-invalid").Should().Be("true");
        bereich.Find(".klappbereich-inhalt").HasAttribute("hidden").Should().BeTrue();
    }

    [Fact]
    public async Task Gastquote_TraegtIhreKennzeichnung_UndVerliertSieMitDemFilter()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var vm = await VorbereitenAsync(kontext);
        vm.VerbandsQuotenZeilen.Add(new VerbandsQuoteZeile { Verband = vm.AlleVerbaende[0] });
        var bereich = kontext.Render<TurnierQuoten>(p => p.Add(s => s.ViewModel, vm));
        bereich.FindAll("[data-testid='Turnierkopf.VerbandsQuoteGast']").Should().BeEmpty();

        await bereich.InvokeAsync(() => vm.GastregelSetzen(_ => true));

        bereich.WaitForAssertion(() => bereich.Find("[data-testid='Turnierkopf.VerbandsQuoteGast']")
            .TextContent.Should().Be("Gäste, höchstens"));

        await bereich.InvokeAsync(() => vm.GastregelSetzen(_ => false));

        bereich.WaitForAssertion(() => bereich.FindAll("[data-testid='Turnierkopf.VerbandsQuoteGast']").Should().BeEmpty());
    }

    private static async Task<TurnierQuotenViewModel> VorbereitenAsync(BunitContext kontext)
    {
        var db = kontext.Services.GetRequiredService<TurnierverwaltungDbContext>();
        var verband = new Verband { Name = "Europa", Kurzname = "UEFA" };
        db.Add(verband);
        await db.SaveChangesAsync(Xunit.TestContext.Current.CancellationToken);
        var vm = kontext.Services.GetRequiredService<TurnierlisteViewModel>().TurnierkopfVm.Quoten;
        vm.StammdatenSetzen([verband], []);
        vm.SichtbarkeitSetzen(verbandsQuoten: true, landesQuoten: true);
        return vm;
    }
}
