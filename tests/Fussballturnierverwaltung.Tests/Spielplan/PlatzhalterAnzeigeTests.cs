using FluentAssertions;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Tests.Spielplan;

/// <summary>Anzeige von Gruppen-Platzhaltern nach der Gruppenbezeichnung der Quellrunde (#710) – Runden wie
/// bei der WM 1982: Vorrunde, Zwischenrunde (je Gruppenphase), Halbfinale.</summary>
public class PlatzhalterAnzeigeTests
{
    private static readonly TurnierRunde _vorrunde  = new() { Id = 1, Reihenfolge = 1, Rundenart = Rundenart.Gruppenphase };
    private static readonly TurnierRunde _zwischen  = new() { Id = 2, Reihenfolge = 2, Rundenart = Rundenart.Gruppenphase };
    private static readonly TurnierRunde _halbfinale = new() { Id = 3, Reihenfolge = 3, Rundenart = Rundenart.KoRunde };
    private static readonly List<TurnierRunde> _wm1982 = [_vorrunde, _zwischen, _halbfinale];

    [Theory]
    [InlineData("1. Gruppe C", "1. Gruppe 3")]
    [InlineData("Sieger Gruppe B", "Sieger Gruppe 2")]
    [InlineData("3. Gruppe A/D/E/F", "3. Gruppe 1/4/5/6")]
    public void ZwischenrundeNachVorrundeMitNummern_Uebersetzt(string name, string erwartet) =>
        PlatzhalterAnzeige.Text(name, _zwischen, _wm1982).Should().Be(erwartet);

    [Fact]
    public void HalbfinaleNachZwischenrundeMitBuchstaben_Unveraendert() =>
        PlatzhalterAnzeige.Text("1. Gruppe A", _halbfinale, _wm1982).Should().Be("1. Gruppe A");

    [Theory]
    [InlineData("Sieger Halbfinale 1")]
    [InlineData("2. bester 3. Platz")]
    [InlineData("Platz 3 (Liga)")]
    [InlineData("Irgendein Freitext")]
    [InlineData("1. Gruppe 3")]
    public void AndereNamen_Unveraendert(string name) =>
        PlatzhalterAnzeige.Text(name, _zwischen, _wm1982).Should().Be(name);

    [Fact]
    public void ZielrundeOhneVorhergehendeGruppenphase_Unveraendert() =>
        PlatzhalterAnzeige.Text("1. Gruppe C", _vorrunde, _wm1982).Should().Be("1. Gruppe C");

    [Fact]
    public void LeerOderNull_WirdDurchgereicht()
    {
        PlatzhalterAnzeige.Text(null, _zwischen, _wm1982).Should().BeNull();
        PlatzhalterAnzeige.Text("", _zwischen, _wm1982).Should().BeEmpty();
    }
}
