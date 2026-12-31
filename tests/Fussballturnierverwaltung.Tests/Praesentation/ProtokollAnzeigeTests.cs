using FluentAssertions;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;
using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Die Anzeige „Angelegt … / Geändert …“ (#660, K6, K8, K9).</summary>
public sealed class ProtokollAnzeigeTests
{
    private static readonly DateTime _am = new(2026, 12, 31, 13, 32, 0, DateTimeKind.Utc);
    private static string Ortszeit(DateTime utc) => utc.ToLocalTime().ToString("dd.MM.yyyy, HH:mm");

    private static async Task<ProtokollViewModel> AnzeigeAsync(ViewModelUmgebung umgebung)
    {
        var anzeige = umgebung.Erzeugen<ProtokollViewModel>();
        await anzeige.NamenLadenAsync();
        return anzeige;
    }

    private static Mannschaft Datensatz(int? angelegtVon, int? geaendertVon) => new()
    {
        AngelegtAm = _am, AngelegtVonNummer = angelegtVon,
        GeaendertAm = geaendertVon is null ? null : _am.AddHours(1), GeaendertVonNummer = geaendertVon
    };

    [Fact]
    public async Task NamenUndOrtszeit()
    {
        using var umgebung = new ViewModelUmgebung();
        umgebung.Vorbereiten(ctx => ctx.Add(new Benutzerkonto { Id = 7, Name = "Anna" }));
        var anzeige = await AnzeigeAsync(umgebung);

        anzeige.Zeigen(Datensatz(7, ProtokollierteEntitaet.ADMINISTRATOR_NUMMER));

        anzeige.Angelegt.Should().Be($"Angelegt von Anna am {Ortszeit(_am)}");
        anzeige.Geaendert.Should().Be($"Geändert von Administrator am {Ortszeit(_am.AddHours(1))}");
        anzeige.Untereinander.Should().Be($"{anzeige.Angelegt}\n{anzeige.Geaendert}");
    }

    [Fact]
    public async Task AnonymisierterBenutzer_ZeigtDieNummer()
    {
        using var umgebung = new ViewModelUmgebung();
        umgebung.Vorbereiten(ctx => ctx.Add(new Benutzerkonto { Id = 7, Name = "Anna", Anonymisiert = true }));
        var anzeige = await AnzeigeAsync(umgebung);

        anzeige.Zeigen(Datensatz(7, null));

        anzeige.Angelegt.Should().StartWith("Angelegt von Anonymisiert #7 am ");
    }

    [Fact]
    public async Task GeloeschterBenutzer_ZeigtDieNummer()
    {
        using var umgebung = new ViewModelUmgebung();
        var anzeige = await AnzeigeAsync(umgebung);

        anzeige.Zeigen(Datensatz(9, null));

        anzeige.Angelegt.Should().StartWith("Angelegt von Anonymisiert #9 am ");
    }

    [Fact]
    public async Task SeedOhneVon_BestandOhneZeile()
    {
        using var umgebung = new ViewModelUmgebung();
        var anzeige = await AnzeigeAsync(umgebung);

        anzeige.Zeigen(Datensatz(null, null));
        anzeige.Untereinander.Should().Be($"Angelegt am {Ortszeit(_am)}");

        anzeige.Zeigen(new Mannschaft { GeaendertAm = _am, GeaendertVonNummer = 0 });
        anzeige.Untereinander.Should().Be($"Geändert von Administrator am {Ortszeit(_am)}");

        anzeige.Zeigen(new Mannschaft());
        anzeige.HatAngaben.Should().BeFalse();
    }

    [Fact]
    public async Task AuswahlZeigtDieAngaben_NeuanlageNicht()
    {
        using var umgebung = new ViewModelUmgebung();
        umgebung.Vorbereiten(ctx =>
        {
            var verband = new Verband { Name = "Verband", Kurzname = "VBD" };
            ctx.Add(new Mannschaft { Name = "Alpha", Kurzname = "ALP", Land = new Land { Name = "Land", Kurzname = "L", FifaCode = "LAN", Verband = verband } });
        });
        var vm = umgebung.Erzeugen<MannschaftenViewModel>();
        await vm.AktivierenAsync();

        vm.Ausgewaehlte = vm.Mannschaften.Single();
        vm.Protokoll.Angelegt.Should().StartWith("Angelegt von Administrator am ");

        vm.NeuCommand.Execute(null);
        vm.Protokoll.HatAngaben.Should().BeFalse();
    }
}
