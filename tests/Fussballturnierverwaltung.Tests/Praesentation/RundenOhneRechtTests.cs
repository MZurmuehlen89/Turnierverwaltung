using FluentAssertions;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Tests.Zugaenge;
using Microsoft.Extensions.DependencyInjection;
using static Fussballturnierverwaltung.Tests.Praesentation.ViewModelTestdaten;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>#862: Die Web-Seite sperrt den Runden-Reiter nur im Browser. Kommt trotzdem eine Änderung an, zählt sie
/// nicht und löst keine Berechnung aus.</summary>
public class RundenOhneRechtTests
{
    private const int TURNIER = 1;

    [Fact]
    public async Task Rundenfeld_OhneRecht_LoestKeineBerechnungAus()
    {
        using var umgebung = Zuschauer();
        var runden = await OeffnenAsync(umgebung);
        int berechnungen = 0;
        runden.UebergaengeGeaendert += () => berechnungen++;

        runden.Formular.EingangsMannschaftsanzahl = 200;

        berechnungen.Should().Be(0);
        runden.IsDirty.Should().BeFalse();
    }

    [Fact]
    public async Task Regelzeile_OhneRecht_LoestKeineBerechnungAus()
    {
        using var umgebung = Zuschauer();
        var runden = await OeffnenAsync(umgebung);
        int berechnungen = 0;
        runden.UebergaengeGeaendert += () => berechnungen++;

        runden.AlleUebergaenge.Single().Zeilen.Single().PlatzierungBis = 3;

        berechnungen.Should().Be(0);
        runden.IsDirty.Should().BeFalse();
    }

    private static ViewModelUmgebung Zuschauer()
    {
        var umgebung = new ViewModelUmgebung(d => d.AddSingleton<IAktuellerBenutzer>(
            ZugangsUmgebung.Als(ZugangsUmgebung.Mitglied(Benutzergruppe.Zuschauer, TURNIER))));
        umgebung.Vorbereiten(ctx =>
        {
            var turnier = Turnier(ctx);
            turnier.Id = TURNIER;
            var liga = new TurnierRunde
                { Name = "Liga", Reihenfolge = 1, Rundenart = Rundenart.Liga, EingangsMannschaftsanzahl = 8, AusgangsMannschaftsanzahl = 2 };
            var finale = new TurnierRunde
                { Name = "Finale", Reihenfolge = 2, Rundenart = Rundenart.Finale, EingangsMannschaftsanzahl = 2, AusgangsMannschaftsanzahl = 1 };
            turnier.Runden.Add(liga);
            turnier.Runden.Add(finale);
            ctx.Uebergangsregeln.Add(new Uebergangsregel { QuellRunde = liga, ZielRunde = finale, PlatzierungVon = 1, PlatzierungBis = 2 });
        });
        return umgebung;
    }

    private static async Task<RundenViewModel> OeffnenAsync(ViewModelUmgebung umgebung)
    {
        var viewModel = umgebung.Erzeugen<RundenViewModel>();
        await viewModel.InstanzSetzenAsync(umgebung.Kontext.TurnierInstanzen.Single(i => i.Name == TURNIERNAME));
        viewModel.AusgewaehlteRunde = viewModel.Runden[0];
        return viewModel;
    }
}
