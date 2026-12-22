using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Turnierbaum;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using static Fussballturnierverwaltung.Tests.Praesentation.ViewModelTestdaten;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Turnierbaum ohne Oberfläche (#804).</summary>
public class TurnierBaumViewModelTests
{
    private const string MIT_BAUM = "Mit Baum";
    private const string OHNE_BAUM = "Ohne Baum";

    /// <summary>#804 K8: In der Gesamtübersicht ist der Spielplan ausgeblendet. Hat das neu gewählte Turnier keinen
    /// Baum, fehlt auch der Knopf „Rundenweise“ — die Seite wäre leer.</summary>
    [Fact]
    public async Task Gesamtuebersicht_TurnierwechselOhneBaum_ZeigtDenSpielplan()
    {
        using var umgebung = new ViewModelUmgebung();
        var (seite, ohneBaum) = await GesamtuebersichtOeffnenAsync(umgebung);

        await seite.InstanzSetzenAsync(ohneBaum);

        seite.ZeigeSplitAnsicht.Should().BeTrue("das Turnier hat mehrere Runden");
        seite.ZeigtSpielplan.Should().BeTrue();
        seite.TurnierBaumVm.IstGesamtansicht.Should().BeFalse();
    }

    [Fact]
    public async Task Gesamtuebersicht_Tabellenrunde_ZeigtDenSpielplan()
    {
        using var umgebung = new ViewModelUmgebung();
        var (seite, _) = await GesamtuebersichtOeffnenAsync(umgebung);

        seite.SpielplanVm.AusgewaehlteRunde = seite.SpielplanVm.Runden.Single(r => r.Rundenart == Rundenart.Liga);

        seite.ZeigtSpielplan.Should().BeTrue();
        seite.TurnierBaumVm.IstGesamtansicht.Should().BeFalse();
    }

    [Fact]
    public async Task Gesamtuebersicht_DasselbeTurnierNeuGesetzt_BleibtOffen()
    {
        using var umgebung = new ViewModelUmgebung();
        var (seite, _) = await GesamtuebersichtOeffnenAsync(umgebung);

        await seite.InstanzSetzenAsync(seite.TurnierBaumVm.AusgewaehlteInstanz);

        seite.ZeigtBaumGesamtansicht.Should().BeTrue("ein Reiterwechsel setzt dasselbe Turnier erneut");
    }

    private static async Task<(SpielplanUndBaumViewModel Seite, TurnierInstanz OhneBaum)> GesamtuebersichtOeffnenAsync(
        ViewModelUmgebung umgebung)
    {
        umgebung.Vorbereiten(ctx =>
        {
            var mitBaum = KoTurnierAnlegen(ctx, MIT_BAUM);
            mitBaum.Runden.Add(new TurnierRunde { Name = "Liga", Reihenfolge = 3, Rundenart = Rundenart.Liga });
            var baum = new TurnierBaum { TurnierInstanz = mitBaum };
            baum.Knoten.Add(new TurnierBaumKnoten { Runde = 1 });
            ctx.TurnierBaeume.Add(baum);
            KoTurnierAnlegen(ctx, OHNE_BAUM);
        });
        var seite = umgebung.Erzeugen<SpielplanUndBaumViewModel>();
        await seite.InstanzSetzenAsync(umgebung.Kontext.TurnierInstanzen.Single(i => i.Name == MIT_BAUM));
        seite.TurnierBaumVm.GesamtansichtZeigenBefehl.Execute(null);
        seite.ZeigtBaumGesamtansicht.Should().BeTrue("davor steht die Gesamtübersicht");

        return (seite, umgebung.Kontext.TurnierInstanzen.Single(i => i.Name == OHNE_BAUM));
    }

    private static TurnierInstanz KoTurnierAnlegen(TurnierverwaltungDbContext ctx, string name)
    {
        var turnier = Turnier(ctx, name: name);
        turnier.Runden.Add(new TurnierRunde { Name = HALBFINALE, Reihenfolge = 1, Rundenart = Rundenart.KoRunde });
        turnier.Runden.Add(new TurnierRunde { Name = "Finale", Reihenfolge = 2, Rundenart = Rundenart.KoRunde });
        return turnier;
    }
}
