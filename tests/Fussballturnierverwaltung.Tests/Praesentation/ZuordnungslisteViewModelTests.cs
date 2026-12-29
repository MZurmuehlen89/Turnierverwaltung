using FluentAssertions;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Tests.Zugaenge;
using Fussballturnierverwaltung.Web.Sitzung;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>#866 K3a: Die Liste schreibt nur über den Stand, den sie gezeigt hat.</summary>
public class ZuordnungslisteViewModelTests
{
    private const int TURNIER = ZugangsUmgebung.TURNIER;

    private readonly ZugangsUmgebung _umgebung = new();

    [Fact]
    public async Task InzwischenGeaendert_SpeichertNicht_UndAbbrechenZeigtDenNeuenStand()
    {
        var (id, _) = await _umgebung.ZugangAnlegenAsync("Anna");
        await _umgebung.Zuordnung().ZuordnenAsync([id], [TURNIER], Benutzergruppe.Zuschauer);
        var liste = new ZuordnungslisteViewModel(_umgebung.Zuordnung(), new HostBenutzer());
        await liste.AmTurnierAsync(TURNIER);
        await _umgebung.Zuordnung().ZuordnenAsync([id], [TURNIER], Benutzergruppe.Turnierleitung, bisher: Benutzergruppe.Zuschauer);
        liste.Zugeordnete.Single().Rolle = RollenOption.Von(Benutzergruppe.Turnierhelfer);

        await liste.Invoking(l => l.AenderungenSpeichernAsync())
            .Should().ThrowAsync<InvalidOperationException>().WithMessage("*an anderer Stelle geändert*");

        liste.HatAenderungen.Should().BeTrue("sonst ließe sich „Abbrechen“ nicht drücken");
        await liste.VerwerfenAsync();
        liste.Zugeordnete.Single().Rolle!.Wert.Should().Be(Benutzergruppe.Turnierleitung);
    }

    [Fact]
    public async Task NachDemSpeichern_GiltDerNeueStandAlsGesehen()
    {
        var (id, _) = await _umgebung.ZugangAnlegenAsync("Anna");
        await _umgebung.Zuordnung().ZuordnenAsync([id], [TURNIER], Benutzergruppe.Zuschauer);
        var liste = new ZuordnungslisteViewModel(_umgebung.Zuordnung(), new HostBenutzer());
        await liste.AmTurnierAsync(TURNIER);
        liste.Zugeordnete.Single().Rolle = RollenOption.Von(Benutzergruppe.Turnierhelfer);
        await liste.AenderungenSpeichernAsync();
        liste.Zugeordnete.Single().Rolle = RollenOption.Von(Benutzergruppe.Zuschauer);

        await liste.AenderungenSpeichernAsync();

        (await _umgebung.Zuordnung().TeamAbrufenAsync(TURNIER)).Single().Gruppe.Should().Be(Benutzergruppe.Zuschauer);
    }
}
