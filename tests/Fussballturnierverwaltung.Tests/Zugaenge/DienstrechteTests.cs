using FluentAssertions;
using Fussballturnierverwaltung.Application;
using Fussballturnierverwaltung.Application.Simulation;
using Fussballturnierverwaltung.Application.Spiele;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Application.Turnierbaum;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;

namespace Fussballturnierverwaltung.Tests.Zugaenge;

/// <summary>#659 K1 bis K4: Die Dienste verlangen genau die Rechte aus der <see cref="Rechtetabelle"/>.</summary>
public class DienstrechteTests
{
    private const int TURNIER = RechteUmgebung.TURNIER;
    private const int FREMDES_TURNIER = RechteUmgebung.FREMDES_TURNIER;

    private static readonly Dictionary<string, Dienstaufruf> _aufrufe = Dienstaufrufe.MitRecht.ToDictionary(a => a.Name);

    public static TheoryData<string> Aufrufe() => [.. _aufrufe.Keys];

    // ── Je Gruppe (K1) ─────────────────────────────

    [Theory]
    [MemberData(nameof(Aufrufe))]
    public async Task JedeGruppe_ErreichtDenDienst_GenauWennDieTabelleEsSagt(string name)
    {
        var aufruf = _aufrufe[name];
        foreach (var gruppe in Enum.GetValues<Benutzergruppe>())
        {
            // Je Gruppe neu: Der Aufruf davor kann das Ziel gelöscht haben
            using var umgebung = await RechteUmgebung.ErstellenAsync();
            var ziel = umgebung.Ziel(TURNIER);
            umgebung.AnmeldenAls(ZugangsUmgebung.Mitglied(gruppe, TURNIER));

            (await AbgewiesenAsync(umgebung, aufruf, ziel)).Should().Be(
                !Rechtetabelle.Zu(aufruf.Berechtigung).GiltFuer(gruppe), $"{gruppe} ruft {name} auf");
        }
    }

    [Theory]
    [MemberData(nameof(Aufrufe))]
    public async Task AppAdministrator_ErreichtJedenDienst_DerServerKeinen(string name)
    {
        using var umgebung = await RechteUmgebung.ErstellenAsync();
        var ziel = umgebung.Ziel(TURNIER);

        umgebung.AnmeldenAls(Benutzer.Server);
        (await AbgewiesenAsync(umgebung, _aufrufe[name], ziel)).Should().BeTrue();
        umgebung.AnmeldenAls(Benutzer.Administrator);
        (await AbgewiesenAsync(umgebung, _aufrufe[name], ziel)).Should().BeFalse();
    }

    // ── Fremde Turniere (K3) ───────────────────────

    [Theory]
    [MemberData(nameof(Aufrufe))]
    public async Task Turnierleitung_ErreichtKeinFremdesTurnier(string name)
    {
        var aufruf = _aufrufe[name];
        if (aufruf.OhneTurnier) return;
        using var umgebung = await RechteUmgebung.ErstellenAsync();
        var fremd = umgebung.Ziel(FREMDES_TURNIER);
        umgebung.AnmeldenAls(ZugangsUmgebung.Mitglied((TURNIER, Benutzergruppe.Turnierleitung), (FREMDES_TURNIER, Benutzergruppe.Zuschauer)));

        (await AbgewiesenAsync(umgebung, aufruf, fremd)).Should().BeTrue();
    }

    [Fact]
    public async Task EinFremdesSpielInDerAuswahl_WeistDieGanzeAuswahlAb()
    {
        using var umgebung = await RechteUmgebung.ErstellenAsync();
        int[] auswahl = [umgebung.Ziel(TURNIER).SpielId, umgebung.Ziel(FREMDES_TURNIER).SpielId];
        umgebung.AnmeldenAls(ZugangsUmgebung.Mitglied(Benutzergruppe.Turnierleitung, TURNIER));

        await FluentActions.Awaiting(() => umgebung.Dienste.Erzeugen<SimulationsService>().SpieleSimulierenAsync(auswahl))
            .Should().ThrowAsync<KeinZugriffException>();
        await FluentActions.Awaiting(() => umgebung.Dienste.Erzeugen<SpielErgebnisService>().MehrereErgebnisseLoeschenAsync(auswahl))
            .Should().ThrowAsync<KeinZugriffException>();

        umgebung.Dienste.Kontext.SpielErgebnisse.Should().BeEmpty();
    }

    [Fact]
    public async Task UnbekannteId_GiltAlsFremd_NurDerAppAdministratorErfaehrt_DassEsSieNichtGibt()
    {
        using var umgebung = await RechteUmgebung.ErstellenAsync();
        var service = umgebung.Dienste.Erzeugen<SpielErgebnisService>();
        Task Eintragen() => service.ErgebnisErfassenAsync(999_999, new(1, 0, EntscheidungArt.RegulaereSpielzeit));

        await FluentActions.Awaiting(Eintragen).Should().ThrowAsync<InvalidOperationException>().WithMessage("*nicht gefunden*");
        umgebung.AnmeldenAls(ZugangsUmgebung.Mitglied(Benutzergruppe.Turnierleitung, TURNIER));
        await FluentActions.Awaiting(Eintragen).Should().ThrowAsync<KeinZugriffException>();
    }

    // ── Vorlagen ───────────────────────────────────

    [Fact]
    public async Task ZurVorlageMachen_DarfNurDerAppAdministrator_AufBeidenWegen()
    {
        using var umgebung = await RechteUmgebung.ErstellenAsync();
        var service = umgebung.Dienste.Erzeugen<TurnierInstanzService>();
        umgebung.AnmeldenAls(ZugangsUmgebung.Mitglied(Benutzergruppe.Turnierleitung, TURNIER));

        await FluentActions.Awaiting(() => service.StatusAendernAsync(TURNIER, TurnierStatus.Vorlage)).Should().ThrowAsync<KeinZugriffException>();
        await FluentActions.Awaiting(() => service.VollAktualisierenAsync(TURNIER, Dienstaufrufe.Turnierkopf(TurnierStatus.Vorlage)))
            .Should().ThrowAsync<KeinZugriffException>();

        umgebung.AnmeldenAls(Benutzer.Administrator);
        await service.StatusAendernAsync(TURNIER, TurnierStatus.Vorlage);
        umgebung.AnmeldenAls(ZugangsUmgebung.Mitglied(Benutzergruppe.Turnierleitung, TURNIER));
        await FluentActions.Awaiting(() => service.StatusAendernAsync(TURNIER, TurnierStatus.Geplant)).Should().ThrowAsync<KeinZugriffException>();
        await FluentActions.Awaiting(() => service.VollAktualisierenAsync(TURNIER, Dienstaufrufe.Turnierkopf(TurnierStatus.Geplant)))
            .Should().ThrowAsync<KeinZugriffException>();
    }

    // ── Was beim Eintragen nachzieht (K4) ──────────

    [Fact]
    public async Task Turnierhelfer_TraegtErgebnisseEin_UndAllesZiehtNachWieBeimAppAdministrator()
    {
        var alsAdministrator = await DurchspielenAsync(Benutzer.Administrator);
        var alsHelfer = await DurchspielenAsync(ZugangsUmgebung.Mitglied(Benutzergruppe.Turnierhelfer, TURNIER));

        alsHelfer.Should().BeEquivalentTo(alsAdministrator, o => o.WithStrictOrdering());
        alsHelfer.Halbfinale.Should().HaveCount(2).And.OnlyContain(p => p.Heim != null && p.Auswaerts != null);
        alsHelfer.Finale.Should().ContainSingle(p => p.Heim != null && p.Auswaerts != null);
        alsHelfer.Baumknoten.Should().Be(3);
    }

    [Theory]
    [InlineData(Benutzergruppe.Zuschauer, TURNIER, 0)]
    [InlineData(Benutzergruppe.Turnierleitung, FREMDES_TURNIER, 0)]
    [InlineData(Benutzergruppe.Turnierhelfer, TURNIER, 3)]
    public async Task OeffnenDesSpielplans_ErneuertDenTurnierbaum_NurMitRechtImTurnier(Benutzergruppe gruppe, int zugeordnet, int knoten)
    {
        using var umgebung = await RechteUmgebung.ErstellenAsync();
        await umgebung.Dienste.Erzeugen<PlatzhalterKaskadeService>().KaskadeAusloesenAsync(TURNIER);
        umgebung.AnmeldenAls(ZugangsUmgebung.Mitglied(gruppe, zugeordnet));

        await umgebung.Dienste.Erzeugen<TurnierBaumService>().NachSpielplanAenderungAktualisierenAsync(TURNIER);

        umgebung.Dienste.Kontext.TurnierBaumKnotenMenge.Should().HaveCount(knoten);
    }

    private sealed record Paarung(int? Heim, int? Auswaerts);

    private sealed record Verlauf(IReadOnlyList<Paarung> Halbfinale, IReadOnlyList<Paarung> Finale, int Baumknoten);

    /// <summary>Trägt wie der Spielplan Ergebnis für Ergebnis ein, das Heimteam gewinnt mit einem Tor je Spielnummer.</summary>
    private static async Task<Verlauf> DurchspielenAsync(Benutzer benutzer)
    {
        using var umgebung = await RechteUmgebung.ErstellenAsync();
        // Das Halbfinale steht wie nach der Auslosung mit Platzhaltern da
        await umgebung.Dienste.Erzeugen<PlatzhalterKaskadeService>().KaskadeAusloesenAsync(TURNIER);
        umgebung.AnmeldenAls(benutzer);

        foreach (int runde in new[] { RechteUmgebung.Gruppenphase(TURNIER), RechteUmgebung.Halbfinale(TURNIER) })
        {
            var spiele = await umgebung.Dienste.Erzeugen<SpielErgebnisService>().AlleNachRundeAsync(runde);
            foreach (var spiel in spiele.OrderBy(s => s.Spielnummer).ToList())
            {
                await umgebung.Dienste.Erzeugen<SpielErgebnisService>().ErgebnisErfassenAsync(
                    spiel.Id, new(spiel.Spielnummer, 0, EntscheidungArt.RegulaereSpielzeit));
                await umgebung.Dienste.Erzeugen<FinaleAutomatik>().AbgleichenAsync(TURNIER);
                await umgebung.Dienste.Erzeugen<TurnierBaumService>().NachSpielplanAenderungAktualisierenAsync(TURNIER);
            }
        }

        var context = umgebung.Dienste.Kontext;
        List<Paarung> Paarungen(int runde) => [.. context.Spiele.AsNoTracking().Where(s => s.TurnierRundeId == runde)
            .OrderBy(s => s.Spielnummer).Select(s => new Paarung(s.HeimMannschaftId, s.AuswaertsMannschaftId))];
        return new(Paarungen(RechteUmgebung.Halbfinale(TURNIER)), Paarungen(RechteUmgebung.Finale(TURNIER)),
            context.TurnierBaumKnotenMenge.Count());
    }

    // ── Vollständigkeit (K2) ───────────────────────

    [Fact]
    public void JedeOeffentlicheDienstmethode_VerlangtEinRecht_OderIstAlsLesendEingetragen()
    {
        var eingetragen = Dienstaufrufe.MitRecht.Select(a => a.Name)
            .Concat(Dienstaufrufe.Lesend.SelectMany(d => d.Value.Select(m => $"{d.Key.Name}.{m}")));
        var vorhanden = DiensteMitDatenbank().Except(Dienstaufrufe.EigeneTests).SelectMany(d => d
                .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => !m.IsSpecialName).Select(m => $"{d.Name}.{m.Name}"))
            .Distinct();

        vorhanden.Should().BeEquivalentTo(eingetragen,
            "eine neue Methode ruft Verlangen auf und steht in Dienstaufrufe.MitRecht, oder sie liest nur und steht in Lesend");
    }

    /// <summary>Validatoren, Generatoren und Ähnliches erreichen kein Repository und können nichts speichern.</summary>
    private static List<Type> DiensteMitDatenbank() =>
        [.. new ServiceCollection().AddFachdienste().Select(d => d.ImplementationType).OfType<Type>().Distinct().Where(ErreichtDatenbank)];

    private static bool ErreichtDatenbank(Type typ) =>
        typ.GetConstructors().SelectMany(k => k.GetParameters()).Select(p => p.ParameterType)
            .Any(t => t.Name.EndsWith("Repository") || (t.IsClass && t.Assembly == typ.Assembly && ErreichtDatenbank(t)));

    private static async Task<bool> AbgewiesenAsync(RechteUmgebung umgebung, Dienstaufruf aufruf, Ziel ziel)
    {
        try
        {
            await aufruf.Ausfuehren(umgebung.Dienste, ziel);
            return false;
        }
        catch (KeinZugriffException)
        {
            return true;
        }
        catch (Exception ex) when (ex is not NichtAngemeldetException)
        {
            // Hinter der Prüfung angekommen; ob die Eingabe fachlich passt, prüfen die Tests des Dienstes
            return false;
        }
    }
}
