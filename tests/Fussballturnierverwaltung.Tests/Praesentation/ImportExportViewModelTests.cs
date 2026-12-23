using System.Text;
using CommunityToolkit.Mvvm.Input;
using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Ablauf von Import und Export (#807, K3/K4) mit Quelle und Ziel aus der <see cref="DialogAttrappe"/>.</summary>
public sealed class ImportExportViewModelTests : IDisposable
{
    private const string ALTE_MELDUNG = "alte Meldung";

    private readonly ViewModelUmgebung _umgebung = new();

    public void Dispose() => _umgebung.Dispose();

    private ImportExportViewModel Erzeugen()
    {
        var vm = _umgebung.Erzeugen<ImportExportViewModel>();
        vm.StatusMeldung = ALTE_MELDUNG;
        return vm;
    }

    private static Task Importieren(ImportExportViewModel vm) => ((IAsyncRelayCommand)vm.NeuBefehl).ExecuteAsync(null);

    private static Task MannschaftenExportieren(ImportExportViewModel vm)
        => ((IAsyncRelayCommand)vm.SpeichernBefehl).ExecuteAsync(null);

    /// <summary>Ein Ziel, das mitschreibt, was bei ihm ankommt.</summary>
    private DateiZiel ZielAnlegen(List<byte[]> geschrieben)
    {
        var ziel = new DateiZiel("Ordner/datei", async inhalt =>
        {
            using var puffer = new MemoryStream();
            await inhalt.CopyToAsync(puffer);
            geschrieben.Add(puffer.ToArray());
        });
        _umgebung.Dialog.Ziel = ziel;
        return ziel;
    }

    private TurnierInstanz TurnierAnlegen(string name)
    {
        _umgebung.Vorbereiten(ctx => ctx.TurnierInstanzen.Add(
            new TurnierInstanz { Id = 1, Name = name, SaisonOderJahr = "2026", Status = TurnierStatus.Laufend }));
        return new TurnierInstanz { Id = 1, Name = name, SaisonOderJahr = "2026" };
    }

    [Fact]
    public async Task Import_DateiFehlt_MeldetDenFehlerUndLoeschtDieAlteStatusmeldung()
    {
        var vm = Erzeugen();
        _umgebung.Dialog.Quelle = DateiQuelle.AusPfad(Path.Combine(Path.GetTempPath(), $"fehlt-{Guid.NewGuid():N}.csv"));

        await Importieren(vm);

        vm.Fehlermeldung.Should().StartWith("Datei nicht gefunden: ");
        vm.StatusMeldung.Should().BeNull();
        vm.IstLadend.Should().BeFalse();
    }

    [Fact]
    public async Task Import_GesperrteDatei_MeldetDenFehler()
    {
        var vm = Erzeugen();
        _umgebung.Dialog.Quelle = new DateiQuelle(() => throw new IOException("Datei ist gesperrt."));

        await Importieren(vm);

        vm.Fehlermeldung.Should().Be("Datei ist gesperrt.");
        vm.StatusMeldung.Should().BeNull();
    }

    [Fact]
    public async Task Import_GueltigeDatei_MeldetDieAnzahlUndSchliesstDenStrom()
    {
        _umgebung.Vorbereiten(ctx =>
        {
            ctx.Verbaende.Add(new Verband { Id = 1, Name = "Verband", Kurzname = "V" });
            ctx.Laender.Add(new Land { Id = 1, Name = "Land", Kurzname = "L", FifaCode = "LAN", VerbandId = 1 });
        });
        var vm = Erzeugen();
        var strom = new MemoryStream(Encoding.UTF8.GetBytes(
            "Name;Kurzname;LandFifaCode;OffensivRating;MittelfeldRating;DefensivRating\nEins;E1;LAN;70;70;70"));
        _umgebung.Dialog.Quelle = new DateiQuelle(() => strom);

        await Importieren(vm);

        vm.StatusMeldung.Should().Be("Mannschaft(en) importiert: 1 neu.");
        vm.Fehlermeldung.Should().BeNull();
        strom.CanRead.Should().BeFalse();
    }

    [Fact]
    public async Task MannschaftenExport_SchreibtInsZielUndNenntEs()
    {
        var geschrieben = new List<byte[]>();
        ZielAnlegen(geschrieben);
        var vm = Erzeugen();

        await MannschaftenExportieren(vm);

        _umgebung.Dialog.LetzterVorschlag.Should().Be("Mannschaften.csv");
        vm.StatusMeldung.Should().Be("0 Mannschaft(en) exportiert → Ordner/datei");
        geschrieben.Should().ContainSingle().Which.Should().StartWith(new byte[] { 0xEF, 0xBB, 0xBF });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TurnierExport_Scheitert_SchreibtNichtsInsZiel(bool json)
    {
        var geschrieben = new List<byte[]>();
        ZielAnlegen(geschrieben);
        var vm = Erzeugen();
        vm.AusgewaehlteInstanz = new TurnierInstanz { Id = 99, Name = "Weg", SaisonOderJahr = "2026" };

        await (json ? vm.TurnierJsonExportierenBefehl : vm.SpielplanExportierenBefehl).ExecuteAsync(null);

        vm.Fehlermeldung.Should().Be("Turnier 99 nicht gefunden.");
        vm.StatusMeldung.Should().BeNull();
        geschrieben.Should().BeEmpty();
    }

    [Fact]
    public async Task Export_ZielNichtBeschreibbar_MeldetDenFehler()
    {
        _umgebung.Dialog.Ziel = new DateiZiel("Ordner/datei", _ => throw new IOException("Ziel ist gesperrt."));
        var vm = Erzeugen();

        await MannschaftenExportieren(vm);

        vm.Fehlermeldung.Should().Be("Ziel ist gesperrt.");
        vm.StatusMeldung.Should().BeNull();
        vm.IstLadend.Should().BeFalse();
    }

    [Fact]
    public async Task Vorschlagsname_ErsetztZeichenDieKeinDateisystemErlaubt_UndBehaeltUmlaute()
    {
        var vm = Erzeugen();
        vm.AusgewaehlteInstanz = new TurnierInstanz { Id = 1, Name = "Über<>:\"/\\|?*\tCup", SaisonOderJahr = "26/27" };

        await vm.SpielplanExportierenBefehl.ExecuteAsync(null);

        _umgebung.Dialog.LetzterVorschlag.Should().Be("Spielplan_Über__________Cup_26_27.csv");
    }

    [Theory]
    [InlineData("import")]
    [InlineData("mannschaften")]
    [InlineData("spielplan")]
    [InlineData("json")]
    public async Task AbgebrochenerDialog_LaesstAllesWieEsWar(string vorgang)
    {
        var instanz = TurnierAnlegen("Cup");
        var vm = Erzeugen();
        vm.AusgewaehlteInstanz = instanz;
        var ladezustaende = new List<string?>();
        vm.PropertyChanged += (_, e) => ladezustaende.Add(e.PropertyName);

        await (vorgang switch
        {
            "import" => Importieren(vm),
            "mannschaften" => MannschaftenExportieren(vm),
            "spielplan" => vm.SpielplanExportierenBefehl.ExecuteAsync(null),
            _ => vm.TurnierJsonExportierenBefehl.ExecuteAsync(null),
        });

        vm.StatusMeldung.Should().Be(ALTE_MELDUNG);
        vm.Fehlermeldung.Should().BeNull();
        ladezustaende.Should().BeEmpty();
    }
}
