using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;
using Fussballturnierverwaltung.Infrastructure.Zugaenge;
using Microsoft.AspNetCore.DataProtection;
using FluentAssertions;
using Fussballturnierverwaltung.Tests.Zugaenge;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.Helpers;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Praesentation.Ribbon;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Web.Sitzung;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Seite „Benutzer“ (#847). Codes und PINs werden nie in Testmeldungen ausgegeben (K11).</summary>
public sealed class BenutzerViewModelTests : IDisposable
{
    private readonly ViewModelUmgebung _umgebung = new();

    public BenutzerViewModelTests()
    {
        _umgebung.Vorbereiten(kontext =>
        {
            kontext.Add(new TurnierInstanz { Id = 1, Name = "Sommerturnier", SaisonOderJahr = "2027" });
            kontext.Add(new TurnierInstanz { Id = 2, Name = "Winterturnier", SaisonOderJahr = "2027" });
            kontext.Add(new TurnierInstanz { Id = 3, Name = "Liga", Status = TurnierStatus.Vorlage });
        });
    }

    public void Dispose() => _umgebung.Dispose();

    [Fact]
    public async Task Code_DerErstNachDemVerbergenAnkommt_WirdNichtGezeigt()
    {
        var geheimnisse = new ZugangsGeheimnisse(new GeheimnisSchutz(new EphemeralDataProtectionProvider()));
        var zugang = new Benutzerkonto { Name = "Feld 1" };
        geheimnisse.NeuVergeben(zugang, []);
        var ablage = new WartendeAblage();
        var service = new BenutzerkontoService(ablage, geheimnisse, new BenutzerkontoValidator(), new HostBenutzer(),
            new ZugangsUmgebung().Protokoll(), TimeProvider.System);
        var code = new ZugangCodeViewModel(service, new ServerAdresseAttrappe());

        var zeigen = code.ZeigenAsync(1);
        code.Verbergen();
        ablage.Antwort.SetResult(zugang);
        await zeigen;

        code.IstSichtbar.Should().BeFalse();
        (code.QrPng is null).Should().BeTrue();
    }

    /// <summary>Antwortet erst, wenn der Test es will.</summary>
    private sealed class WartendeAblage : IBenutzerkontoRepository
    {
        public TaskCompletionSource<Benutzerkonto?> Antwort { get; } = new();

        public Task<Benutzerkonto?> FindenAsync(int id, CancellationToken ct = default) => Antwort.Task;

        public Task<IReadOnlyList<Benutzerkonto>> AlleAsync(CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task HinzufuegenAsync(Benutzerkonto konto, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<T?> AendernAsync<T>(int id, Func<Benutzerkonto, T> aendern, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlySet<int>> ZugeordneteAsync(CancellationToken ct = default) => throw new NotSupportedException();
        public Task LoeschenAsync(int id, Action<bool> pruefen, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<bool> AendernOhneTurniereAsync(int id, Action<Benutzerkonto> aendern, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }

    private async Task<BenutzerViewModel> SeiteAsync()
    {
        var seite = _umgebung.Erzeugen<BenutzerViewModel>();
        await seite.AktivierenAsync();
        return seite;
    }

    private static async Task AnlegenAsync(BenutzerViewModel seite, string name)
    {
        await seite.NeuCommand.ExecuteAsync(null);
        seite.Formular.Name = name;
        await seite.SpeichernCommand.ExecuteAsync(null);
    }

    /// <summary>#859 K14: Während des Speicherns nimmt das Formular keine Eingaben an.</summary>
    [Fact]
    public async Task Speichern_SperrtDieEingaben_BisEsFertigIst()
    {
        var seite = await SeiteAsync();
        await AnlegenAsync(seite, "Anna");
        var team = _umgebung.Erzeugen<TurnierteamViewModel>();
        await team.InstanzSetzenAsync(new TurnierInstanz { Id = 1 });
        seite.Formular.Name = "Berta";
        Anhaken(team.Liste, "Anna");
        team.Liste.HinzufuegenCommand.Execute(null);

        var besetzt = await seite.Turniere.DbContextSchutz.BetretenAsync();
        var speichern = seite.SpeichernCommand.ExecuteAsync(null);
        seite.EingabeFrei.Should().BeFalse();
        besetzt.Dispose();
        await speichern;
        seite.EingabeFrei.Should().BeTrue();

        besetzt = await team.Liste.DbContextSchutz.BetretenAsync();
        speichern = team.SpeichernCommand.ExecuteAsync(null);
        team.EingabeFrei.Should().BeFalse();
        besetzt.Dispose();
        await speichern;
        team.EingabeFrei.Should().BeTrue();
    }

    private static async Task ZuordnenUndSpeichernAsync(BenutzerViewModel seite, params string[] turniere)
    {
        Anhaken(seite.Turniere, turniere);
        seite.Turniere.HinzufuegenCommand.Execute(null);
        await seite.SpeichernCommand.ExecuteAsync(null);
        await seite.LaufendeArbeitAbwartenAsync();
    }

    /// <summary>Was in der Datenbank steht.</summary>
    private List<(int BenutzerId, int TurnierId, Benutzergruppe Gruppe)> Zuordnungen()
    {
        List<(int, int, Benutzergruppe)> zuordnungen = [];
        _umgebung.Vorbereiten(kontext => zuordnungen = [.. kontext.Turnierzuordnungen
            .OrderBy(z => z.BenutzerkontoId).ThenBy(z => z.TurnierInstanzId).AsEnumerable()
            .Select(z => (z.BenutzerkontoId, z.TurnierInstanzId, z.Gruppe))]);
        return zuordnungen;
    }

    private static void Anhaken(ZuordnungslisteViewModel liste, params string[] bezeichnungen)
    {
        foreach (var bezeichnung in bezeichnungen)
            liste.Kandidaten.Single(k => k.Bezeichnung.StartsWith(bezeichnung, StringComparison.Ordinal)).IstAngehakt = true;
    }

    [Fact]
    public async Task Neu_OhneTurnierUndOhneFrist_LegtAnUndGibtEinenCode()
    {
        var seite = await SeiteAsync();

        await seite.NeuCommand.ExecuteAsync(null);

        seite.Formular.Aktiv.Should().BeTrue();
        seite.Formular.FristDatum.Should().BeNull("die Frist ist freiwillig");
        seite.SpeichernCommand.CanExecute(null).Should().BeFalse("der Name fehlt noch");
        seite.Turniere.IstBelegt.Should().BeFalse("Turniere gibt es erst für gespeicherte Benutzer");

        seite.Formular.Name = "Anna Becker";
        await seite.SpeichernCommand.ExecuteAsync(null);

        seite.Fehlermeldung.Should().BeNull();
        var zeile = seite.Benutzer.Should().ContainSingle().Subject;
        zeile.Titel.Should().Be("Anna Becker");
        zeile.Frist.Should().Be("unbefristet");
        seite.Ausgewaehlt.Should().Be(zeile);
        seite.HatUngespeicherteAenderungen.Should().BeFalse();
        await seite.CodeZeigenCommand.ExecuteAsync(null);
        (seite.Code.Pin?.Length == ZugangsGeheimnisse.PIN_LAENGE).Should().BeTrue();
        seite.Code.QrPng.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task GleicheNamen_BleibenUnterscheidbar()
    {
        var seite = await SeiteAsync();

        await AnlegenAsync(seite, "Anna");
        await AnlegenAsync(seite, "Anna");

        seite.Benutzer.Select(z => z.ToString()).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public async Task Umbenennen_BehaeltDieFristUndDenCode()
    {
        var seite = await SeiteAsync();
        await seite.NeuCommand.ExecuteAsync(null);
        seite.Formular.Name = "Anna";
        seite.Formular.FristDatum = DateTimeOffset.Now.AddDays(3);
        seite.Formular.FristUhrzeit = new TimeSpan(23, 59, 0);
        await seite.SpeichernCommand.ExecuteAsync(null);
        await seite.CodeZeigenCommand.ExecuteAsync(null);
        string pin = seite.Code.Pin!;
        var frist = seite.Ausgewaehlt!.GueltigBis;

        seite.Formular.Name = "Berta";
        await seite.SpeichernCommand.ExecuteAsync(null);

        seite.Ausgewaehlt.Name.Should().Be("Berta");
        seite.Ausgewaehlt.GueltigBis.Should().Be(frist).And.NotBeNull();
        await seite.CodeZeigenCommand.ExecuteAsync(null);
        (seite.Code.Pin == pin).Should().BeTrue("der Code gilt weiter");
    }

    [Fact]
    public async Task HalbeFrist_SperrtSpeichern()
    {
        var seite = await SeiteAsync();
        await seite.NeuCommand.ExecuteAsync(null);
        seite.Formular.Name = "Anna";

        seite.Formular.FristUhrzeit = new TimeSpan(21, 30, 0);

        seite.Formular.Fehler.Should().ContainSingle();
        seite.SpeichernCommand.CanExecute(null).Should().BeFalse();

        seite.Formular.FristEntfernenCommand.Execute(null);

        seite.Formular.Fehler.Should().BeEmpty();
        seite.Formular.FristEntfernenCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task UnlesbareFrist_SperrtSpeichern_BisSieEntferntIst()
    {
        var seite = await SeiteAsync();
        await seite.NeuCommand.ExecuteAsync(null);
        seite.Formular.Name = "Anna";

        seite.Formular.FristDatumUnlesbar = true;

        seite.SpeichernCommand.CanExecute(null).Should().BeFalse();
        int stand = seite.Formular.Stand;
        seite.Formular.FristEntfernenCommand.Execute(null);
        seite.SpeichernCommand.CanExecute(null).Should().BeTrue();
        seite.Formular.Stand.Should().NotBe(stand, "das Web-Feld muss seinen Text verwerfen");
    }

    [Fact]
    public async Task NeuerCode_ZeigtDieVerlaengerteFristImFormular()
    {
        var seite = await SeiteAsync();
        await seite.NeuCommand.ExecuteAsync(null);
        seite.Formular.Name = "Anna";
        await seite.SpeichernCommand.ExecuteAsync(null);
        // Eine Frist in der Vergangenheit lässt sich nicht speichern: Sie ist erst nach dem Speichern verstrichen
        _umgebung.Vorbereiten(kontext => kontext.Benutzerkonten.Single(k => k.Name == "Anna").GueltigBis = DateTime.UtcNow.AddDays(-1));
        seite = await SeiteAsync();
        seite.Ausgewaehlt = seite.Benutzer.Single(z => z.Name == "Anna");
        await seite.CodeZeigenCommand.ExecuteAsync(null);
        seite.Code.Hinweis.Should().Contain("abgelaufen");

        _umgebung.Dialog.BestaetigenAntwort = true;
        await seite.NeuerCodeCommand.ExecuteAsync(null);

        var nachher = seite.Ausgewaehlt.GueltigBis;
        nachher.Should().BeAfter(DateTime.UtcNow.AddHours(23));
        seite.Formular.FristDatum.Should().NotBeNull();
        seite.Formular.FristDatum.Value.Date.Should().Be(seite.Formular.Ortszeit(nachher.Value).Date);
        seite.Code.Hinweis.Should().NotContain("abgelaufen");
    }

    [Fact]
    public async Task AppAdministrator_WirdGespeichert()
    {
        var seite = await SeiteAsync();
        await AnlegenAsync(seite, "Anna");

        seite.Formular.IstAppAdministrator = true;
        await seite.SpeichernCommand.ExecuteAsync(null);

        seite.Ausgewaehlt!.IstAppAdministrator.Should().BeTrue();
        seite.Ausgewaehlt.Untertitel.Should().EndWith("App-Administrator");
    }

    [Fact]
    public async Task CodeZeigen_OhneServer_ZeigtNurDiePinUndSagtWarum_UndDerWechselVerbirgtBeides()
    {
        _umgebung.Server.Adresse = null;
        var seite = await SeiteAsync();
        await AnlegenAsync(seite, "Anna");

        await seite.CodeZeigenCommand.ExecuteAsync(null);

        seite.Code.IstSichtbar.Should().BeTrue();
        seite.Code.QrPng.Should().BeNull();
        seite.Code.Hinweis.Should().Contain("Web-Zugang");

        seite.Ausgewaehlt = null;

        seite.Code.IstSichtbar.Should().BeFalse();
    }

    /// <summary>Wartet „Code zeigen“ noch auf den DbContext, während ein anderer gewählt wird, darf dessen Nachfolger nicht den
    /// Code des Vorgängers zeigen.</summary>
    [Fact]
    public async Task CodeZeigen_NachAuswahlwechsel_ZeigtNichts()
    {
        var seite = await SeiteAsync();
        await AnlegenAsync(seite, "Anna");
        await AnlegenAsync(seite, "Berta");
        seite.Ausgewaehlt = seite.Benutzer.Single(z => z.Name == "Anna");
        var belegt = await seite.Turniere.DbContextSchutz.BetretenAsync();

        var zeigen = seite.CodeZeigenCommand.ExecuteAsync(null);
        seite.Ausgewaehlt = seite.Benutzer.Single(z => z.Name == "Berta");
        belegt.Dispose();
        await zeigen;

        seite.Code.IstSichtbar.Should().BeFalse();
    }

    /// <summary>App und Web-Server ändern gleichzeitig: Wer mit einem alten Formular umbenennt, holt kein inzwischen
    /// entzogenes Recht und keine alte Frist zurück.</summary>
    [Fact]
    public async Task Umbenennen_HoltEinEntzogenesRechtNichtZurueck()
    {
        var seite = await SeiteAsync();
        await seite.NeuCommand.ExecuteAsync(null);
        seite.Formular.Name = "Anna";
        seite.Formular.IstAppAdministrator = true;
        await seite.SpeichernCommand.ExecuteAsync(null);
        var frist = new DateTime(2099, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        _umgebung.Vorbereiten(kontext =>
        {
            var konto = kontext.Benutzerkonten.Single();
            konto.IstAppAdministrator = false;
            konto.GueltigBis = frist;
        });

        seite.Formular.Name = "Berta";
        await seite.SpeichernCommand.ExecuteAsync(null);

        seite.Fehlermeldung.Should().BeNull();
        seite.Ausgewaehlt!.Name.Should().Be("Berta");
        seite.Ausgewaehlt.IstAppAdministrator.Should().BeFalse();
        seite.Ausgewaehlt.GueltigBis.Should().Be(frist);
    }

    // ── Filter (K12) ───────────────────────────────

    [Fact]
    public async Task Filter_ZeigtAnfangsDieAktiven_UndDeaktivierteNurUnterIhremFilter()
    {
        var seite = await SeiteAsync();
        await AnlegenAsync(seite, "Anna");
        await AnlegenAsync(seite, "Berta");
        _umgebung.Dialog.BestaetigenAntwort = true;

        await seite.DeaktivierenUmschaltenCommand.ExecuteAsync(null);

        seite.Filter.Should().Be(BenutzerFilter.Aktive);
        seite.Benutzer.Select(z => z.Name).Should().Equal("Anna");
        seite.Formular.Aktiv.Should().BeFalse("Berta passt nicht mehr zum Filter");

        seite.Filter = BenutzerFilter.Deaktivierte;
        seite.Benutzer.Select(z => z.Name).Should().Equal("Berta");

        seite.Filter = BenutzerFilter.Alle;
        seite.Benutzer.Select(z => z.Name).Should().Equal("Anna", "Berta");
    }

    [Fact]
    public async Task Filterwechsel_LeertDieAuswahlDesAusgeblendeten()
    {
        var seite = await SeiteAsync();
        await AnlegenAsync(seite, "Anna");

        seite.Filter = BenutzerFilter.Deaktivierte;

        seite.Ausgewaehlt.Should().BeNull();
        seite.Formular.Aktiv.Should().BeFalse();
        seite.Turniere.IstBelegt.Should().BeFalse();
    }

    [Fact]
    public async Task AnlegenUnterDeaktivierte_SchaltetAufAktiveUm()
    {
        var seite = await SeiteAsync();
        seite.Filter = BenutzerFilter.Deaktivierte;

        await AnlegenAsync(seite, "Anna");

        seite.Filter.Should().Be(BenutzerFilter.Aktive);
        seite.Ausgewaehlt!.Name.Should().Be("Anna");
    }

    // ── Deaktivieren, Code, Löschen, Anonymisieren ─

    [Fact]
    public async Task Deaktivieren_FragtNach_UndAktivierenNicht()
    {
        var seite = await SeiteAsync();
        await AnlegenAsync(seite, "Anna");
        seite.Filter = BenutzerFilter.Alle;
        seite.RibbonZusatzGruppen[0].Aktionen.Select(a => a.Symbol)
            .Should().Equal(Symbol.Abbrechen, Symbol.Erneuern, Symbol.Anonymisieren);

        _umgebung.Dialog.BestaetigenAntwort = false;
        await seite.DeaktivierenUmschaltenCommand.ExecuteAsync(null);
        seite.Ausgewaehlt!.Zustand.Should().Be(BenutzerZustand.NichtAngemeldet);

        _umgebung.Dialog.BestaetigenAntwort = true;
        await seite.DeaktivierenUmschaltenCommand.ExecuteAsync(null);
        seite.Ausgewaehlt.Zustand.Should().Be(BenutzerZustand.Deaktiviert);
        seite.RibbonZusatzGruppen[0].Aktionen[0].Header.Should().Be("Aktivieren");
        seite.RibbonZusatzGruppen[0].Aktionen[0].Symbol.Should().Be(Symbol.Bestaetigen, "Aktivieren sieht nicht aus wie Deaktivieren");

        int rueckfragen = _umgebung.Dialog.Bestaetigungen.Count;
        await seite.DeaktivierenUmschaltenCommand.ExecuteAsync(null);
        seite.Ausgewaehlt.Zustand.Should().Be(BenutzerZustand.NichtAngemeldet);
        _umgebung.Dialog.Bestaetigungen.Should().HaveCount(rueckfragen);
    }

    [Fact]
    public async Task UngespeicherteEingaben_SperrenDieAktionen()
    {
        var seite = await SeiteAsync();
        await AnlegenAsync(seite, "Anna");

        seite.Formular.Name = "Berta";

        seite.DeaktivierenUmschaltenCommand.CanExecute(null).Should().BeFalse();
        seite.NeuerCodeCommand.CanExecute(null).Should().BeFalse();
        seite.AnonymisierenCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task NeuerCode_FragtNach_UndZeigtDenNeuen()
    {
        var seite = await SeiteAsync();
        await AnlegenAsync(seite, "Anna");
        await seite.CodeZeigenCommand.ExecuteAsync(null);
        string alt = seite.Code.Pin!;
        _umgebung.Dialog.BestaetigenAntwort = true;

        await seite.NeuerCodeCommand.ExecuteAsync(null);

        seite.Code.IstSichtbar.Should().BeTrue();
        (seite.Code.Pin == alt).Should().BeFalse();
    }

    [Fact]
    public async Task Loeschen_FragtNach()
    {
        var seite = await SeiteAsync();
        await AnlegenAsync(seite, "Anna");

        _umgebung.Dialog.BestaetigenAntwort = false;
        await seite.LoeschenCommand.ExecuteAsync(null);
        seite.Benutzer.Should().ContainSingle();

        _umgebung.Dialog.BestaetigenAntwort = true;
        await seite.LoeschenCommand.ExecuteAsync(null);
        seite.Benutzer.Should().BeEmpty();
        seite.Formular.Aktiv.Should().BeFalse();
    }

    /// <summary>K6, K14: Die Sperre folgt den Turnierzuordnungen sofort, ohne neu zu laden.</summary>
    [Fact]
    public async Task Zugeordnet_LoeschenErstNachDemEntfernen_MitHinweis()
    {
        const string hinweis = "Löschen geht erst, wenn er keinem Turnier mehr zugeordnet ist.";
        var seite = await SeiteAsync();
        await AnlegenAsync(seite, "Anna");
        seite.LoeschenCommand.CanExecute(null).Should().BeTrue("noch keinem Turnier zugeordnet");
        seite.LoeschHinweis.Should().BeNull();

        await ZuordnenUndSpeichernAsync(seite, "Sommerturnier");

        seite.LoeschenCommand.CanExecute(null).Should().BeFalse();
        seite.LoeschHinweis.Should().Be(hinweis);

        // Auch nach dem erneuten Laden der Seite
        await seite.AktivierenAsync();
        seite.Ausgewaehlt = null;
        seite.Ausgewaehlt = seite.Benutzer.Single();
        seite.LoeschenCommand.CanExecute(null).Should().BeFalse();
        seite.LoeschHinweis.Should().Be(hinweis);

        seite.Turniere.EntfernenCommand.Execute(seite.Turniere.Zugeordnete.Single());
        seite.LoeschenCommand.CanExecute(null).Should().BeFalse("entfernt ist erst die Anzeige");
        seite.LoeschHinweis.Should().Be(hinweis);

        await seite.SpeichernCommand.ExecuteAsync(null);

        seite.LoeschenCommand.CanExecute(null).Should().BeTrue();
        seite.LoeschHinweis.Should().BeNull();
    }

    /// <summary>K7.</summary>
    [Fact]
    public async Task Anonymisieren_SagtDassEsEndgueltigIst_UndSperrtDanachAllesBisAufLoeschen()
    {
        var seite = await SeiteAsync();
        await AnlegenAsync(seite, "Anna");
        seite.Filter = BenutzerFilter.Alle;
        int id = seite.Ausgewaehlt!.Id;

        _umgebung.Dialog.BestaetigenAntwort = false;
        await seite.AnonymisierenCommand.ExecuteAsync(null);
        _umgebung.Dialog.Bestaetigungen.Last().Nachricht.Should().Contain("nicht rückgängig");
        seite.Ausgewaehlt.Name.Should().Be("Anna");

        _umgebung.Dialog.BestaetigenAntwort = true;
        await seite.AnonymisierenCommand.ExecuteAsync(null);

        seite.Fehlermeldung.Should().BeNull();
        seite.Ausgewaehlt.Titel.Should().Be($"Anonymisiert #{id}");
        seite.IstAnonymisiert.Should().BeTrue();
        seite.Formular.Aktiv.Should().BeFalse();
        seite.Turniere.IstBelegt.Should().BeFalse();
        seite.DeaktivierenUmschaltenCommand.CanExecute(null).Should().BeFalse();
        seite.NeuerCodeCommand.CanExecute(null).Should().BeFalse();
        seite.CodeZeigenCommand.CanExecute(null).Should().BeFalse();
        seite.AnonymisierenCommand.CanExecute(null).Should().BeFalse();
        seite.LoeschenCommand.CanExecute(null).Should().BeTrue("Anonymisieren hat die Zuordnungen entfernt");
    }

    // ── Turniere (K2, K3, K13) ─────────────────────

    [Fact]
    public async Task MehrereTurniere_WerdenMitEinerRolleZugeordnet_UndStehenImTurnierteam()
    {
        var seite = await SeiteAsync();
        await AnlegenAsync(seite, "Anna");
        var turniere = seite.Turniere;
        turniere.Kandidaten.Select(k => k.Bezeichnung).Should()
            .Equal("Sommerturnier 2027", "Winterturnier 2027");
        turniere.HinzufuegenCommand.CanExecute(null).Should().BeFalse("noch nichts angehakt");

        Anhaken(turniere, "Sommerturnier", "Winterturnier");
        turniere.NeueRolle = RollenOption.Von(Benutzergruppe.Turnierhelfer);
        turniere.HinzufuegenCommand.Execute(null);
        await seite.SpeichernCommand.ExecuteAsync(null);

        seite.Fehlermeldung.Should().BeNull();
        turniere.Zugeordnete.Select(z => (z.Bezeichnung, z.Rolle!.Wert)).Should().Equal(
            ("Sommerturnier 2027", Benutzergruppe.Turnierhelfer), ("Winterturnier 2027", Benutzergruppe.Turnierhelfer));
        turniere.Kandidaten.Should().BeEmpty("zur Auswahl stehen nur noch nicht zugeordnete");

        // K3: dieselbe Zuordnung am Turnier
        var team = _umgebung.Erzeugen<TurnierteamViewModel>();
        await team.InstanzSetzenAsync(new TurnierInstanz { Id = 1 });
        var mitglied = team.Liste.Zugeordnete.Should().ContainSingle().Subject;
        mitglied.Bezeichnung.Should().StartWith("Anna #");
        mitglied.Rolle!.Wert.Should().Be(Benutzergruppe.Turnierhelfer);
    }

    /// <summary>#859 K1, K3.</summary>
    [Fact]
    public async Task Turnieraenderungen_BleibenInDerListe_BisGespeichert_UndAbbrechenVerwirftSie()
    {
        var seite = await SeiteAsync();
        await AnlegenAsync(seite, "Anna");
        await ZuordnenUndSpeichernAsync(seite, "Sommerturnier");
        var vorher = Zuordnungen();

        seite.Turniere.Zugeordnete.Single().Rolle = RollenOption.Von(Benutzergruppe.Turnierleitung);
        Anhaken(seite.Turniere, "Winterturnier");
        seite.Turniere.HinzufuegenCommand.Execute(null);
        seite.Turniere.EntfernenCommand.Execute(seite.Turniere.Zugeordnete.First());

        seite.Turniere.Zugeordnete.Select(z => z.Bezeichnung).Should().Equal("Winterturnier 2027");
        seite.Turniere.Kandidaten.Select(k => k.Bezeichnung).Should().Equal("Sommerturnier 2027");
        Zuordnungen().Should().Equal(vorher);
        seite.HatUngespeicherteAenderungen.Should().BeTrue();
        seite.SpeichernCommand.CanExecute(null).Should().BeTrue();
        seite.DeaktivierenUmschaltenCommand.CanExecute(null).Should().BeFalse("es lädt neu");
        seite.NeuerCodeCommand.CanExecute(null).Should().BeFalse();
        seite.AnonymisierenCommand.CanExecute(null).Should().BeFalse();

        seite.AbbrechenCommand.Execute(null);
        await seite.LaufendeArbeitAbwartenAsync();

        seite.HatUngespeicherteAenderungen.Should().BeFalse();
        seite.Turniere.Zugeordnete.Select(z => (z.Bezeichnung, z.Rolle!.Wert)).Should()
            .Equal(("Sommerturnier 2027", Benutzergruppe.Zuschauer));
        Zuordnungen().Should().Equal(vorher);
    }

    /// <summary>#859 K2.</summary>
    [Fact]
    public async Task Speichern_SchreibtFormularUndTurniereZusammen()
    {
        var seite = await SeiteAsync();
        await AnlegenAsync(seite, "Anna");
        await ZuordnenUndSpeichernAsync(seite, "Sommerturnier");
        int id = seite.Ausgewaehlt!.Id;

        seite.Formular.Name = "Berta";
        seite.Turniere.Zugeordnete.Single().Rolle = RollenOption.Von(Benutzergruppe.Turnierhelfer);
        await seite.SpeichernCommand.ExecuteAsync(null);

        seite.Fehlermeldung.Should().BeNull();
        seite.Ausgewaehlt.Name.Should().Be("Berta");
        Zuordnungen().Should().Equal((id, 1, Benutzergruppe.Turnierhelfer));
        seite.HatUngespeicherteAenderungen.Should().BeFalse();
        seite.SpeichernCommand.CanExecute(null).Should().BeFalse();
    }

    /// <summary>#859 K4.</summary>
    [Fact]
    public async Task ZurueckgenommeneAenderung_GiltNichtAlsUngespeichert()
    {
        var seite = await SeiteAsync();
        await AnlegenAsync(seite, "Anna");
        await ZuordnenUndSpeichernAsync(seite, "Sommerturnier");
        var zeile = seite.Turniere.Zugeordnete.Single();

        zeile.Rolle = RollenOption.Von(Benutzergruppe.Turnierleitung);
        zeile.Rolle = RollenOption.Von(Benutzergruppe.Zuschauer);
        seite.HatUngespeicherteAenderungen.Should().BeFalse();

        Anhaken(seite.Turniere, "Winterturnier");
        seite.HatUngespeicherteAenderungen.Should().BeFalse("angehakt ist noch nicht hinzugefügt");
        seite.Turniere.HinzufuegenCommand.Execute(null);
        seite.HatUngespeicherteAenderungen.Should().BeTrue();
        seite.Turniere.EntfernenCommand.Execute(seite.Turniere.Zugeordnete.Last());
        seite.HatUngespeicherteAenderungen.Should().BeFalse();

        seite.Turniere.EntfernenCommand.Execute(seite.Turniere.Zugeordnete.Single());
        Anhaken(seite.Turniere, "Sommerturnier");
        seite.Turniere.HinzufuegenCommand.Execute(null);
        seite.HatUngespeicherteAenderungen.Should().BeFalse("wieder wie gespeichert");
    }

    /// <summary>#859 K5.</summary>
    [Theory]
    [InlineData(UngespeichertAntwort.Speichern)]
    [InlineData(UngespeichertAntwort.Verwerfen)]
    [InlineData(UngespeichertAntwort.Abbrechen)]
    public async Task OffeneTurnieraenderung_BeimWechsel_WirdErfragt(UngespeichertAntwort antwort)
    {
        var seite = await SeiteAsync();
        await AnlegenAsync(seite, "Anna");
        await AnlegenAsync(seite, "Berta");
        seite.Ausgewaehlt = seite.Benutzer.Single(z => z.Name == "Anna");
        await seite.LaufendeArbeitAbwartenAsync();
        Anhaken(seite.Turniere, "Sommerturnier");
        seite.Turniere.HinzufuegenCommand.Execute(null);
        _umgebung.Dialog.UngespeichertAntwort = antwort;

        seite.Ausgewaehlt = seite.Benutzer.Single(z => z.Name == "Berta");
        await seite.LaufendeArbeitAbwartenAsync();

        _umgebung.Dialog.Rueckfragen.Should().Be(1);
        seite.Ausgewaehlt.Name.Should().Be(antwort == UngespeichertAntwort.Abbrechen ? "Anna" : "Berta");
        Zuordnungen().Should().HaveCount(antwort == UngespeichertAntwort.Speichern ? 1 : 0);
    }

    [Fact]
    public async Task InzwischenZugeordnet_LoeschenMeldetEs_UndZeigtDasTurnier()
    {
        var seite = await SeiteAsync();
        await AnlegenAsync(seite, "Anna");
        int id = seite.Ausgewaehlt!.Id;
        _umgebung.Vorbereiten(kontext =>
            kontext.Add(new Turnierzuordnung { BenutzerkontoId = id, TurnierInstanzId = 1 }));
        _umgebung.Dialog.BestaetigenAntwort = true;

        await seite.LoeschenCommand.ExecuteAsync(null);

        seite.Fehlermeldung.Should().Be(BenutzerkontoService.NOCH_ZUGEORDNET);
        seite.Turniere.Zugeordnete.Should().ContainSingle();
        seite.LoeschenCommand.CanExecute(null).Should().BeFalse();
        seite.LoeschHinweis.Should().NotBeNull();
    }

    /// <summary>K3: die Gegenrichtung.</summary>
    [Fact]
    public async Task AmTurnierZugeordnet_StehtBeimBenutzer_UndMehrereAufEinmal()
    {
        var seite = await SeiteAsync();
        await AnlegenAsync(seite, "Anna");
        await AnlegenAsync(seite, "Berta");
        var team = _umgebung.Erzeugen<TurnierteamViewModel>();
        await team.InstanzSetzenAsync(new TurnierInstanz { Id = 2 });

        Anhaken(team.Liste, "Anna", "Berta");
        team.Liste.NeueRolle = RollenOption.Von(Benutzergruppe.Turnierleitung);
        team.Liste.HinzufuegenCommand.Execute(null);
        await team.SpeichernCommand.ExecuteAsync(null);

        team.Liste.Zugeordnete.Should().HaveCount(2);
        team.Liste.Kandidaten.Should().BeEmpty();
        seite.Ausgewaehlt = null;
        seite.Ausgewaehlt = seite.Benutzer.Single(z => z.Name == "Anna");
        seite.Turniere.Zugeordnete.Single().Bezeichnung.Should().Be("Winterturnier 2027");
    }

    [Fact]
    public async Task Deaktivierte_BehaltenIhreRolleUndBekommenNichtsDazu()
    {
        var seite = await SeiteAsync();
        await AnlegenAsync(seite, "Anna");
        await ZuordnenUndSpeichernAsync(seite, "Sommerturnier");
        seite.Filter = BenutzerFilter.Alle;
        _umgebung.Dialog.BestaetigenAntwort = true;

        await seite.DeaktivierenUmschaltenCommand.ExecuteAsync(null);

        seite.Turniere.ZeigtHinzufuegen.Should().BeFalse();
        seite.Turniere.Zugeordnete.Single().IstAenderbar.Should().BeFalse();
        var team = _umgebung.Erzeugen<TurnierteamViewModel>();
        await team.InstanzSetzenAsync(new TurnierInstanz { Id = 1 });
        var mitglied = team.Liste.Zugeordnete.Single();
        mitglied.IstAenderbar.Should().BeFalse();
        mitglied.Bezeichnung.Should().EndWith("(deaktiviert)");
        team.Liste.Kandidaten.Should().BeEmpty("nur aktive lassen sich wählen");
    }

    /// <summary>K13, #859 K7: scheitert das Speichern, ist niemand zugeordnet, und die Eingaben stehen noch.</summary>
    [Fact]
    public async Task Speichern_ScheitertGanz_WennEinerInzwischenDeaktiviertWurde()
    {
        var seite = await SeiteAsync();
        await AnlegenAsync(seite, "Anna");
        await AnlegenAsync(seite, "Berta");
        var team = _umgebung.Erzeugen<TurnierteamViewModel>();
        await team.InstanzSetzenAsync(new TurnierInstanz { Id = 1 });
        Anhaken(team.Liste, "Anna", "Berta");
        team.Liste.HinzufuegenCommand.Execute(null);
        _umgebung.Vorbereiten(kontext => kontext.Benutzerkonten.Single(k => k.Name == "Berta").Deaktiviert = true);

        await team.SpeichernCommand.ExecuteAsync(null);

        team.Liste.Fehlermeldung.Should().Contain("nur aktive");
        Zuordnungen().Should().BeEmpty();
        team.Liste.Zugeordnete.Should().HaveCount(2);
        team.HatUngespeicherteAenderungen.Should().BeTrue();
    }

    /// <summary>#859: Das Turnierteam entfernt erst mit „Speichern“; „Abbrechen“ holt das Mitglied zurück.</summary>
    [Fact]
    public async Task Turnierteam_EntfernenGiltErstMitSpeichern()
    {
        var seite = await SeiteAsync();
        await AnlegenAsync(seite, "Anna");
        await ZuordnenUndSpeichernAsync(seite, "Sommerturnier");
        var team = _umgebung.Erzeugen<TurnierteamViewModel>();
        await team.InstanzSetzenAsync(new TurnierInstanz { Id = 1 });
        team.SpeichernCommand.CanExecute(null).Should().BeFalse();

        team.Liste.EntfernenCommand.Execute(team.Liste.Zugeordnete.Single());
        Zuordnungen().Should().ContainSingle();
        await team.AbbrechenCommand.ExecuteAsync(null);
        team.Liste.Zugeordnete.Should().ContainSingle();

        team.Liste.EntfernenCommand.Execute(team.Liste.Zugeordnete.Single());
        await team.SpeichernCommand.ExecuteAsync(null);

        Zuordnungen().Should().BeEmpty();
        team.HatUngespeicherteAenderungen.Should().BeFalse();
    }

    [Theory]
    [InlineData(TurnierStatus.Vorlage, TurnierteamViewModel.VORLAGE_HINWEIS)]
    [InlineData(TurnierStatus.Geplant, null)]
    public async Task Turnierteam_GibtEsNichtBeiVorlagen(TurnierStatus status, string? hinweis)
    {
        var team = _umgebung.Erzeugen<TurnierteamViewModel>();

        await team.InstanzSetzenAsync(new TurnierInstanz { Id = status == TurnierStatus.Vorlage ? 3 : 1, Status = status });

        team.Hinweis.Should().Be(hinweis);
        team.Liste.IstBelegt.Should().Be(hinweis is null);
    }

    /// <summary>K9: Wer nicht App-Administrator ist, bekommt den Reiter nicht und löst keine Abfrage aus, die der Dienst
    /// abwiese.</summary>
    [Fact]
    public async Task Turnierteam_FuerHelfer_WirdNichtAngebotenUndLaedtNichts()
    {
        var sitzung = new SitzungsBenutzer();
        sitzung.Setzen(Benutzer.Helfer(1, "Anna"));
        using var umgebung = new ViewModelUmgebung(dienste => dienste.AddSingleton<IAktuellerBenutzer>(sitzung));
        var team = umgebung.Erzeugen<TurnierteamViewModel>();

        await team.InstanzSetzenAsync(new TurnierInstanz { Id = 1 });

        team.IstAngeboten.Should().BeFalse();
        team.Liste.IstBelegt.Should().BeFalse();
    }

    /// <summary>#659 K8: Die Turnierleitung vergibt Zuschauer und Turnierhelfer; Turnierleitungen stehen fest.</summary>
    [Fact]
    public async Task Turnierteam_FuerDieTurnierleitung_VergibtKeineTurnierleitung()
    {
        var sitzung = new SitzungsBenutzer();
        sitzung.Setzen(ZugangsUmgebung.Mitglied((1, Benutzergruppe.Turnierleitung), (2, Benutzergruppe.Zuschauer)));
        using var umgebung = new ViewModelUmgebung(dienste => dienste.AddSingleton<IAktuellerBenutzer>(sitzung));
        umgebung.Vorbereiten(ctx =>
        {
            ctx.TurnierInstanzen.AddRange(
                new TurnierInstanz { Id = 1, Name = "Eigenes" }, new TurnierInstanz { Id = 2, Name = "Fremdes" });
            ctx.Turnierzuordnungen.AddRange(
                new Turnierzuordnung
                {
                    TurnierInstanzId = 1, Gruppe = Benutzergruppe.Turnierleitung,
                    Benutzerkonto = new Benutzerkonto { Name = "Leitung" }
                },
                new Turnierzuordnung
                {
                    TurnierInstanzId = 1, Gruppe = Benutzergruppe.Turnierhelfer,
                    Benutzerkonto = new Benutzerkonto { Name = "Helfer" }
                });
        });
        var team = umgebung.Erzeugen<TurnierteamViewModel>();

        await team.InstanzSetzenAsync(new TurnierInstanz { Id = 1 });

        team.IstAngeboten.Should().BeTrue();
        team.Liste.Rollen.Select(r => r.Wert).Should().Equal(Benutzergruppe.Zuschauer, Benutzergruppe.Turnierhelfer);
        var leitung = team.Liste.Zugeordnete.Single(z => z.Bezeichnung.StartsWith("Leitung", StringComparison.Ordinal));
        (leitung.IstAenderbar, leitung.IstEntfernbar).Should().Be((false, false));
        var helfer = team.Liste.Zugeordnete.Single(z => z.Bezeichnung.StartsWith("Helfer", StringComparison.Ordinal));
        (helfer.IstAenderbar, helfer.IstEntfernbar).Should().Be((true, true));
        helfer.Rollen.Select(r => r.Wert).Should().Equal(Benutzergruppe.Zuschauer, Benutzergruppe.Turnierhelfer);

        await team.InstanzSetzenAsync(new TurnierInstanz { Id = 2 });

        team.Hinweis.Should().NotBeNull("im fremden Turnier ist sie nur Zuschauer");
        team.Liste.IstBelegt.Should().BeFalse();
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Menue_BietetDieSeiteNurDemAdministratorAn(bool administrator, bool erwartet)
    {
        var benutzer = new SitzungsBenutzer();
        benutzer.Setzen(administrator ? Benutzer.Administrator : Benutzer.Helfer(1, "Anna"));
        var navigation = new NavigationService(_umgebung.Erzeugen<IServiceScopeFactory>(), _umgebung.Dialog,
            NullLogger<NavigationService>.Instance);
        var menue = new MainViewModel(navigation, new ThemeService(new HellSpeicher()),
            new WebNavigationsMenue(), benutzer);

        var eintraege = menue.NavigationsGruppen.SelectMany(g => g.Eintraege);

        eintraege.Any(e => e.ZielTyp == typeof(BenutzerViewModel)).Should().Be(erwartet);
        // Ohne sichtbaren Eintrag entfällt auch die Überschrift
        menue.NavigationsGruppen.Where(g => g.Titel == "Administration").SelectMany(g => g.Eintraege)
            .Select(e => e.ZielTyp).Should().Equal(erwartet ? [typeof(BenutzerViewModel), typeof(AnmeldeprotokollViewModel)] : []);
        eintraege.Should().Contain(e => e.ZielTyp == typeof(TurnierlisteViewModel));
    }

    private sealed class HellSpeicher : IThemeSpeicher
    {
        public ThemeModus Laden() => ThemeModus.Hell;
        public void Speichern(ThemeModus modus) { }
    }
}
