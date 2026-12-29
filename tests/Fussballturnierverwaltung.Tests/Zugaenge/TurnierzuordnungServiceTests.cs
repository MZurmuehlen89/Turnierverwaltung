using FluentAssertions;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Web.Sitzung;

namespace Fussballturnierverwaltung.Tests.Zugaenge;

/// <summary>#847 K2, K3, K9, K13: das Turnierteam und die Turniere eines Benutzers sind dieselben Daten.</summary>
public class TurnierzuordnungServiceTests
{
    private const int SOMMER = ZugangsUmgebung.TURNIER;
    private const int WINTER = ZugangsUmgebung.ZWEITES_TURNIER;

    private readonly ZugangsUmgebung _umgebung = new();

    private async Task<int> BenutzerAsync(string name) => (await _umgebung.ZugangAnlegenAsync(name)).Id;

    [Fact]
    public async Task JeTurnierGiltEineGruppe_EineZweiteErsetztDieErste()
    {
        int anna = await BenutzerAsync("Anna");
        var zuordnung = _umgebung.Zuordnung();

        await zuordnung.ZuordnenAsync([anna], [SOMMER], Benutzergruppe.Turnierleitung);
        await zuordnung.ZuordnenAsync([anna], [WINTER], Benutzergruppe.Zuschauer);
        await zuordnung.ZuordnenAsync([anna], [WINTER], Benutzergruppe.Turnierhelfer, bisher: Benutzergruppe.Zuschauer);

        (await _umgebung.Zuordnung().TurniereAbrufenAsync(anna)).Should().Equal(
            new BenutzerTurnier(SOMMER, "Sommerturnier", "2027", Benutzergruppe.Turnierleitung),
            new BenutzerTurnier(WINTER, "Winterturnier", "2027", Benutzergruppe.Turnierhelfer));
    }

    [Fact]
    public async Task ZuordnungIstVonBeidenSeitenSichtbar_AuchAufEinerOffenenSeite()
    {
        int anna = await BenutzerAsync("Anna"), ben = await BenutzerAsync("Ben");
        var amTurnier = _umgebung.Zuordnung();
        var amBenutzer = _umgebung.Zuordnung();

        await amTurnier.ZuordnenAsync([ben, anna], [SOMMER], Benutzergruppe.Turnierhelfer);
        (await amBenutzer.TurniereAbrufenAsync(anna)).Select(t => t.TurnierId).Should().Equal(SOMMER);
        (await amTurnier.TeamAbrufenAsync(SOMMER)).Should().Equal(
            new Teammitglied(anna, "Anna", false, Benutzergruppe.Turnierhelfer), new Teammitglied(ben, "Ben", false, Benutzergruppe.Turnierhelfer));

        await amBenutzer.EntfernenAsync(anna, SOMMER, Benutzergruppe.Turnierhelfer);
        // Schon entfernt ist kein Fehler (#866 K3b)
        await amBenutzer.EntfernenAsync(anna, SOMMER, Benutzergruppe.Turnierhelfer);
        (await amTurnier.TeamAbrufenAsync(SOMMER)).Select(m => m.BenutzerId).Should().Equal(ben);
    }

    [Fact]
    public async Task Auswahl_NenntNurAktiveNochNichtZugeordnete_UndKeineVorlage()
    {
        int anna = await BenutzerAsync("Anna"), ben = await BenutzerAsync("Ben"), cem = await BenutzerAsync("Cem");
        await _umgebung.Verwaltung().DeaktiviertSetzenAsync(cem, true);
        var zuordnung = _umgebung.Zuordnung();
        await zuordnung.ZuordnenAsync([anna], [SOMMER], Benutzergruppe.Zuschauer);

        (await zuordnung.WaehlbareBenutzerAbrufenAsync(SOMMER)).Should().Equal(new WaehlbarerBenutzer(ben, "Ben"));
        (await zuordnung.WaehlbareTurniereAbrufenAsync(anna)).Should().Equal(new WaehlbaresTurnier(WINTER, "Winterturnier", "2027"));
        (await zuordnung.WaehlbareTurniereAbrufenAsync(ben)).Select(t => t.Id).Should().Equal(SOMMER, WINTER);
    }

    [Fact]
    public async Task IstEinerNichtAktiv_WirdKeinerZugeordnet()
    {
        int anna = await BenutzerAsync("Anna"), ben = await BenutzerAsync("Ben");
        await _umgebung.Verwaltung().DeaktiviertSetzenAsync(ben, true);

        await FluentActions.Awaiting(() => _umgebung.Zuordnung().ZuordnenAsync([anna, ben], [SOMMER], Benutzergruppe.Zuschauer))
            .Should().ThrowAsync<InvalidOperationException>().WithMessage("*aktive*");

        (await _umgebung.Zuordnung().TeamAbrufenAsync(SOMMER)).Should().BeEmpty();
    }

    // ── Rechte (K9) ────────────────────────────────

    private static readonly Dictionary<string, Func<TurnierzuordnungService, int, Task>> _aufrufe = new()
    {
        ["Team"] = (s, _) => s.TeamAbrufenAsync(SOMMER),
        ["Turniere"] = (s, id) => s.TurniereAbrufenAsync(id),
        ["Wählbare Benutzer"] = (s, _) => s.WaehlbareBenutzerAbrufenAsync(SOMMER),
        ["Wählbare Turniere"] = (s, id) => s.WaehlbareTurniereAbrufenAsync(id),
        ["Zuordnen"] = (s, id) => s.ZuordnenAsync([id], [SOMMER], Benutzergruppe.Zuschauer),
        ["Entfernen"] = (s, id) => s.EntfernenAsync(id, SOMMER, Benutzergruppe.Zuschauer),
    };

    public static TheoryData<string> Aufrufe() => [.. _aufrufe.Keys];

    [Theory]
    [MemberData(nameof(Aufrufe))]
    public async Task WerNichtZugeordnetIst_ErreichtDenDienstNicht(string name)
    {
        int id = await BenutzerAsync("Anna");
        Task AufrufenAls(IAktuellerBenutzer benutzer) => _aufrufe[name](_umgebung.Zuordnung(benutzer), id);

        await FluentActions.Awaiting(() => AufrufenAls(ZugangsUmgebung.Als(Benutzer.Helfer(id, "Anna")))).Should().ThrowAsync<KeinZugriffException>();
        await FluentActions.Awaiting(() => AufrufenAls(new SitzungsBenutzer())).Should().ThrowAsync<NichtAngemeldetException>();
        await FluentActions.Awaiting(() => AufrufenAls(new HostBenutzer())).Should().NotThrowAsync();
        await FluentActions.Awaiting(() => AufrufenAls(ZugangsUmgebung.Als(new Benutzer(BenutzerArt.Administrator, "Ben", 7)))).Should().NotThrowAsync();
    }

    // ── Turnierleitung (#659 K5) ───────────────────

    /// <summary>Anna leitet das Sommerturnier, Ben leitet mit, Cem hilft, Dora gehört nicht dazu.</summary>
    private async Task<(TurnierzuordnungService AlsAnna, int Anna, int Ben, int Cem, int Dora)> LeitungAsync()
    {
        int anna = await BenutzerAsync("Anna"), ben = await BenutzerAsync("Ben"), cem = await BenutzerAsync("Cem"), dora = await BenutzerAsync("Dora");
        await _umgebung.Zuordnung().ZuordnenAsync([anna, ben], [SOMMER], Benutzergruppe.Turnierleitung);
        await _umgebung.Zuordnung().ZuordnenAsync([cem], [SOMMER, WINTER], Benutzergruppe.Turnierhelfer);
        var benutzer = ZugangsUmgebung.Mitglied(Benutzergruppe.Turnierleitung, SOMMER) with { KontoId = anna };
        return (_umgebung.Zuordnung(ZugangsUmgebung.Als(benutzer)), anna, ben, cem, dora);
    }

    [Fact]
    public async Task Turnierleitung_VerwaltetHelferUndZuschauerIhresTurniers()
    {
        var (alsAnna, anna, ben, cem, dora) = await LeitungAsync();

        (await alsAnna.WaehlbareBenutzerAbrufenAsync(SOMMER)).Should().Equal(new WaehlbarerBenutzer(dora, "Dora"));
        await alsAnna.ZuordnenAsync([dora], [SOMMER], Benutzergruppe.Turnierhelfer);
        await alsAnna.ZuordnenAsync([dora], [SOMMER], Benutzergruppe.Zuschauer, bisher: Benutzergruppe.Turnierhelfer);
        await alsAnna.EntfernenAsync(cem, SOMMER, Benutzergruppe.Turnierhelfer);

        (await alsAnna.TeamAbrufenAsync(SOMMER)).Select(m => (m.BenutzerId, m.Gruppe)).Should().Equal(
            (anna, Benutzergruppe.Turnierleitung), (ben, Benutzergruppe.Turnierleitung), (dora, Benutzergruppe.Zuschauer));
    }

    [Fact]
    public async Task Turnierleitung_VergibtUndNimmtKeineTurnierleitung_AuchNichtDieEigene()
    {
        var (alsAnna, anna, ben, cem, dora) = await LeitungAsync();
        Func<Task>[] verboten =
        [
            () => alsAnna.ZuordnenAsync([cem], [SOMMER], Benutzergruppe.Turnierleitung),
            () => alsAnna.ZuordnenAsync([anna], [SOMMER], Benutzergruppe.Turnierhelfer),
            () => alsAnna.ZuordnenAsync([dora, ben], [SOMMER], Benutzergruppe.Zuschauer),
            () => alsAnna.EntfernenAsync(anna, SOMMER, Benutzergruppe.Turnierleitung),
            () => alsAnna.EntfernenAsync(ben, SOMMER, Benutzergruppe.Turnierleitung),
            // #859 K8: Auch im Paket mit Erlaubtem
            () => alsAnna.AendernAsync([new(dora, SOMMER, Benutzergruppe.Zuschauer, null), new(ben, SOMMER, null, Benutzergruppe.Turnierleitung)]),
        ];

        foreach (var aufruf in verboten) await aufruf.Should().ThrowAsync<KeinZugriffException>();

        (await _umgebung.Zuordnung().TeamAbrufenAsync(SOMMER)).Select(m => (m.BenutzerId, m.Gruppe)).Should().Equal(
            (anna, Benutzergruppe.Turnierleitung), (ben, Benutzergruppe.Turnierleitung), (cem, Benutzergruppe.Turnierhelfer));
    }

    [Fact]
    public async Task Turnierleitung_ErreichtWederFremdeTeamsNochDieTurniereEinesBenutzers()
    {
        var (alsAnna, _, _, cem, dora) = await LeitungAsync();
        Func<Task>[] verboten =
        [
            () => alsAnna.TeamAbrufenAsync(WINTER),
            () => alsAnna.WaehlbareBenutzerAbrufenAsync(WINTER),
            () => alsAnna.ZuordnenAsync([dora], [SOMMER, WINTER], Benutzergruppe.Zuschauer),
            () => alsAnna.EntfernenAsync(cem, WINTER, Benutzergruppe.Turnierhelfer),
            () => alsAnna.TurniereAbrufenAsync(cem),
            () => alsAnna.WaehlbareTurniereAbrufenAsync(cem),
        ];

        foreach (var aufruf in verboten) await aufruf.Should().ThrowAsync<KeinZugriffException>();

        (await _umgebung.Zuordnung().TurniereAbrufenAsync(dora)).Should().BeEmpty("sonst wäre die Hälfte zugeordnet");
    }

    [Fact]
    public void AufrufListe_NenntJedeOeffentlicheMethode() =>
        typeof(TurnierzuordnungService).GetMethods().Count(m => m.DeclaringType == typeof(TurnierzuordnungService))
            // Zuordnen und Entfernen gehen beide durch AendernAsync
            .Should().Be(_aufrufe.Count - 1);
}
