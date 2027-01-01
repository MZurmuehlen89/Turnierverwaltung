using FluentAssertions;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using static Fussballturnierverwaltung.Tests.Praesentation.TurnierlisteViewModelTests;
using static Fussballturnierverwaltung.Tests.Praesentation.ViewModelTestdaten;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>#551 K4–K7: Aufklappzustand, Suche und Auswahl der gruppierten Turnierliste.</summary>
public class TurnierGruppenlisteTests
{
    private const string CUP_ALT = "Cup 2026";
    private const string CUP_NEU = "Cup 2027";

    [Fact]
    public async Task Anfangs_IstNurDerPfadDerAuswahlOffen_UndDerZustandUebersteht_DenSeitenwechsel()
    {
        using var umgebung = new ViewModelUmgebung();
        var liste = (await OeffnenAsync(umgebung, MitCups)).TabKoordinator.Gruppenliste;
        liste.MarkierteZeile!.Titel.Should().Be(TURNIERNAME);
        var cup = Gruppe(liste, "Cup");
        cup.Aufgeklappt.Should().BeFalse();

        liste.Umschalten(cup);
        var neu = umgebung.Erzeugen<TurnierlisteViewModel>();
        await neu.AktivierenAsync();

        Titel(neu.TabKoordinator.Gruppenliste).Should().Contain([CUP_ALT, CUP_NEU]);
    }

    [Fact]
    public async Task Suche_OeffnetTrefferGruppen_NachDemLeerenGiltDerAlteStand()
    {
        using var umgebung = new ViewModelUmgebung();
        var koordinator = (await OeffnenAsync(umgebung, MitCups)).TabKoordinator;
        var liste = koordinator.Gruppenliste;
        var davor = Titel(liste);

        koordinator.Suchbegriff = "cup";

        Titel(liste).Should().Equal(Titel(liste)[0], "Cup", CUP_ALT, CUP_NEU);
        liste.Umschalten(Gruppe(liste, "Cup"));
        Titel(liste).Should().Contain(CUP_ALT, "während der Suche bleibt alles offen");

        koordinator.Suchbegriff = "";
        Titel(liste).Should().Equal(davor);
    }

    [Fact]
    public async Task Zuklappen_LaesstDasTurnierGewaehlt_AuchWennDieListViewIhreAuswahlLeert()
    {
        using var umgebung = new ViewModelUmgebung();
        var turnierliste = await OeffnenAsync(umgebung, MitCups);
        var koordinator = turnierliste.TabKoordinator;
        var liste = koordinator.Gruppenliste;
        var kategorie = liste.Zeilen.Single(z => z.Ebene == 0);

        liste.Umschalten(kategorie);
        liste.MarkierteZeile = null;
        liste.MarkierteZeile = kategorie;
        await HintergrundAbwartenAsync(turnierliste);

        Titel(liste).Should().Equal(kategorie.Titel);
        koordinator.AusgewaehlteInstanz!.Name.Should().Be(TURNIERNAME);
        turnierliste.TurnierkopfVm.Name.Should().Be(TURNIERNAME);
        liste.MarkierteZeile.Should().BeSameAs(kategorie);
        umgebung.Dialog.Rueckfragen.Should().Be(0);

        liste.Umschalten(kategorie);
        liste.MarkierteZeile.Should().BeSameAs(kategorie, "der Fokus bleibt auf dem Gruppenkopf");
    }

    [Fact]
    public async Task AbgelehnterWechsel_BehaeltDasTurnierInDerZugeklapptenGruppe()
    {
        using var umgebung = new ViewModelUmgebung();
        var turnierliste = await OeffnenAsync(umgebung, MitCups);
        var koordinator = turnierliste.TabKoordinator;
        var liste = koordinator.Gruppenliste;
        liste.Umschalten(Gruppe(liste, "Cup"));
        liste.MarkierteZeile = liste.Zeilen.Single(z => z.Titel == CUP_ALT);
        await HintergrundAbwartenAsync(turnierliste);
        koordinator.AktiverTabIndex = 1;
        RundeAnlegen(turnierliste.RundenVm, "Finale", Rundenart.KoRunde, 2, 1);
        liste.Umschalten(Gruppe(liste, "Cup"));
        umgebung.Dialog.UngespeichertAntwort = UngespeichertAntwort.Abbrechen;

        liste.MarkierteZeile = liste.Zeilen.Single(z => z.Titel == TURNIERNAME);
        await HintergrundAbwartenAsync(turnierliste);

        umgebung.Dialog.Rueckfragen.Should().Be(1);
        koordinator.AusgewaehlteInstanz!.Name.Should().Be(CUP_ALT);
        liste.MarkierteZeile.Should().BeNull("seine Gruppe ist zugeklappt");
    }

    [Fact]
    public async Task ZeileMarkieren_WaehltDasTurnier()
    {
        using var umgebung = new ViewModelUmgebung();
        var turnierliste = await OeffnenAsync(umgebung, MitCups);
        var liste = turnierliste.TabKoordinator.Gruppenliste;
        liste.Umschalten(Gruppe(liste, "Cup"));

        liste.MarkierteZeile = liste.Zeilen.Single(z => z.Titel == CUP_NEU);
        await HintergrundAbwartenAsync(turnierliste);

        turnierliste.TurnierkopfVm.Name.Should().Be(CUP_NEU);
    }

    private static void MitCups(TurnierverwaltungDbContext ctx)
    {
        Turnier(ctx);
        Turnier(ctx, name: CUP_ALT).SaisonOderJahr = "2026";
        Turnier(ctx, name: CUP_NEU);
    }

    private static TurnierListenzeile Gruppe(TurnierGruppenliste liste, string titel) =>
        liste.Zeilen.Single(z => z.IstGruppe && z.Titel == titel);

    private static List<string> Titel(TurnierGruppenliste liste) => [.. liste.Zeilen.Select(z => z.Titel)];
}
