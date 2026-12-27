using FluentAssertions;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Application.Spiele;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Tests.Zugaenge;

/// <summary>#659 K8: Außer dem App-Administrator sieht jeder nur zugeordnete und freigegebene Turniere, Vorlagen nie.</summary>
public class SichtbarkeitTests
{
    private const int TURNIER = RechteUmgebung.TURNIER;
    private const int FREMDES_TURNIER = RechteUmgebung.FREMDES_TURNIER;
    private const int VORLAGE = 9;

    [Theory]
    [InlineData(Benutzergruppe.Zuschauer)]
    [InlineData(Benutzergruppe.Turnierhelfer)]
    [InlineData(Benutzergruppe.Turnierleitung)]
    public async Task FremdesTurnierUndVorlage_GibtEsFuerDenBenutzerNicht(Benutzergruppe gruppe)
    {
        using var umgebung = await MitVorlageAsync();
        var fremd = umgebung.Ziel(FREMDES_TURNIER);
        umgebung.AnmeldenAls(ZugangsUmgebung.Mitglied(gruppe, TURNIER));
        var dienste = umgebung.Dienste;

        (await dienste.Erzeugen<TurnierInstanzService>().AlleAbrufenAsync()).Select(t => t.Id).Should().Equal(TURNIER);
        (await dienste.Erzeugen<TurnierInstanzService>().FindenNachIdMitRundenAsync(FREMDES_TURNIER)).Should().BeNull();
        (await dienste.Erzeugen<TurnierInstanzService>().FindenNachIdMitRundenAsync(VORLAGE)).Should().BeNull();
        (await dienste.Erzeugen<SpielErgebnisService>().AlleNachRundeAsync(fremd.RundeId)).Should().BeEmpty();
        (await dienste.Erzeugen<SpielErgebnisService>().FindenNachIdAsync(fremd.SpielId)).Should().BeNull();
        (await dienste.Erzeugen<AuslosungService>().FindenNachIdAsync(fremd.AuslosungId)).Should().BeNull();
        (await dienste.Erzeugen<UebergangsregelService>().AlleNachTurnierInstanzIdAsync(VORLAGE)).Should().BeEmpty();
        (await dienste.Erzeugen<SpielErgebnisService>().AlleNachRundeAsync(RechteUmgebung.Gruppenphase(TURNIER))).Should().HaveCount(12);
    }

    [Fact]
    public async Task AppAdministratorUndServer_SehenAlles()
    {
        using var umgebung = await MitVorlageAsync();

        foreach (var benutzer in new[] { Benutzer.Administrator, Benutzer.Server })
        {
            umgebung.AnmeldenAls(benutzer);
            (await umgebung.Dienste.Erzeugen<TurnierInstanzService>().AlleAbrufenAsync()).Should().HaveCount(3);
        }
    }

    /// <summary>Derselbe Kontext wie eine offene Seite: Sie muss dafür nicht neu geladen werden.</summary>
    [Fact]
    public async Task NeuZugeordnetesTurnier_IstAufDerOffenenSeiteSofortDa()
    {
        using var umgebung = await RechteUmgebung.ErstellenAsync();
        var service = umgebung.Dienste.Erzeugen<TurnierInstanzService>();
        var vorher = ZugangsUmgebung.Mitglied(Benutzergruppe.Zuschauer, TURNIER);
        umgebung.AnmeldenAls(vorher);
        (await service.AlleAbrufenAsync()).Should().ContainSingle();

        var nachher = ZugangsUmgebung.Mitglied(Benutzergruppe.Zuschauer, TURNIER, FREMDES_TURNIER);
        umgebung.AnmeldenAls(nachher);

        (await service.AlleAbrufenAsync()).Should().HaveCount(2);
        nachher.PasstZuSeitenVon(vorher).Should().BeTrue();
    }

    [Fact]
    public async Task Vorschlagsmuster_BekommtDieTurnierleitung_AberNichtDieVorlagen()
    {
        using var umgebung = await MitVorlageAsync();
        var service = umgebung.Dienste.Erzeugen<TurnierInstanzService>();
        umgebung.AnmeldenAls(ZugangsUmgebung.Mitglied(Benutzergruppe.Turnierleitung, TURNIER));

        var muster = (await service.VorlagenMusterAbrufenAsync()).Should().ContainSingle().Subject;
        muster.Name.Should().Be("Vorlage");
        muster.Runden.Select(r => r.Name).Should().Equal("Liga", "Finale");
        muster.Regeln.Should().ContainSingle().Which.Should().Be(new Fussballturnierverwaltung.Application.Spielplan.Eingaben.UebergangsregelPositionsEingabe(1, 2, null, 1, 2));
        (await service.AlleAbrufenAsync()).Should().NotContain(t => t.Status == TurnierStatus.Vorlage);

        umgebung.AnmeldenAls(ZugangsUmgebung.Mitglied(Benutzergruppe.Turnierhelfer, TURNIER));
        (await service.VorlagenMusterAbrufenAsync()).Should().BeEmpty();
    }

    // ── Schalter „Für alle Zuschauer sichtbar“ ─────

    [Fact]
    public async Task Freigabe_SetztDieTurnierleitung_UndEinKlonUebernimmtSieNicht()
    {
        using var umgebung = await RechteUmgebung.ErstellenAsync(zweitesNetz: true);
        umgebung.AnmeldenAls(ZugangsUmgebung.Mitglied(Benutzergruppe.Turnierleitung, TURNIER));

        await umgebung.Dienste.Erzeugen<TurnierInstanzService>().VollAktualisierenAsync(
            TURNIER, Dienstaufrufe.Turnierkopf(TurnierStatus.Geplant) with { FuerAlleSichtbar = true });

        umgebung.AnmeldenAls(Benutzer.Administrator);
        var klon = await umgebung.Dienste.Erzeugen<TurnierKlonService>().KlonenAsync(TURNIER, "Klon", "2028", TurnierStatus.Geplant);
        klon.FuerAlleSichtbar.Should().BeFalse();
        (await umgebung.Dienste.Kontext.TurnierInstanzen.AsNoTracking().SingleAsync(t => t.Id == TURNIER)).FuerAlleSichtbar.Should().BeTrue();
    }

    /// <summary>Der Zugang, den die Anmeldung alle paar Sekunden neu liest.</summary>
    [Fact]
    public async Task Zugang_NenntZugeordneteUndFreigegebene_NieEineVorlage()
    {
        using var umgebung = await MitVorlageAsync();
        umgebung.Dienste.Vorbereiten(context =>
        {
            context.TurnierInstanzen.Find(FREMDES_TURNIER)!.FuerAlleSichtbar = true;
            context.TurnierInstanzen.Find(VORLAGE)!.FuerAlleSichtbar = true;
            context.Add(new Domain.Entitaeten.Zugaenge.Benutzerkonto { Id = 1, Name = "Anna" });
            context.AddRange(new[] { TURNIER, VORLAGE }.Select(t => new Domain.Entitaeten.Zugaenge.Turnierzuordnung
                { BenutzerkontoId = 1, TurnierInstanzId = t, Gruppe = Benutzergruppe.Turnierleitung }));
        });

        var zugang = await umgebung.Dienste.Erzeugen<ITurnierzuordnungRepository>().ZugangAsync(1);

        zugang.Sichtbare.Should().Equal(TURNIER, FREMDES_TURNIER);
        var benutzer = Benutzer.Helfer(1, "Anna") with { Turniere = zugang };
        benutzer.Darf(Berechtigung.TurniereBearbeiten, TURNIER).Should().BeTrue();
        benutzer.Darf(Berechtigung.ErgebnisseEintragen, FREMDES_TURNIER).Should().BeFalse("freigegeben heißt nur ansehen");
        (await umgebung.Dienste.Erzeugen<ITurnierzuordnungRepository>().ZugangAsync(2)).Sichtbare.Should().Equal(FREMDES_TURNIER);
    }

    // ── Vollständigkeit ────────────────────────────

    [Fact]
    public void AllesMitTurnierId_IstGefiltert()
    {
        using var context = new TurnierverwaltungDbContext(
            new DbContextOptionsBuilder<TurnierverwaltungDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

        context.Model.GetEntityTypes().Where(t => t.GetDeclaredQueryFilters().Count > 0).Select(t => t.ClrType)
            .Should().BeEquivalentTo(context.Model.GetEntityTypes()
                .Where(t => t.ClrType == typeof(TurnierInstanz) || t.FindProperty("TurnierInstanzId") is not null).Select(t => t.ClrType))
            .And.HaveCountGreaterThan(9);
    }

    private static async Task<RechteUmgebung> MitVorlageAsync()
    {
        var umgebung = await RechteUmgebung.ErstellenAsync();
        umgebung.Dienste.Vorbereiten(context =>
        {
            var liga = new TurnierRunde { Name = "Liga", Reihenfolge = 1, Rundenart = Rundenart.Liga, EingangsMannschaftsanzahl = 4, AusgangsMannschaftsanzahl = 2 };
            var finale = new TurnierRunde { Name = "Finale", Reihenfolge = 2, Rundenart = Rundenart.Finale, EingangsMannschaftsanzahl = 2, AusgangsMannschaftsanzahl = 1 };
            liga.Uebergangsregeln.Add(new Uebergangsregel { QuellRunde = liga, ZielRunde = finale, PlatzierungVon = 1, PlatzierungBis = 2 });
            context.Add(new TurnierInstanz { Id = VORLAGE, Name = "Vorlage", Status = TurnierStatus.Vorlage, Runden = [liga, finale] });
        });
        return umgebung;
    }
}
