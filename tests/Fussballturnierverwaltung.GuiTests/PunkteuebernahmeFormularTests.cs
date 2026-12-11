using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;
using static Fussballturnierverwaltung.GuiTests.HandTurnier;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Auswahl „Punkteübernahme“ im Rundenformular (#719, Lücke aus #355), an der Vorlage „Belgische Pro League“:
/// Die Champions-Play-offs übernehmen „halbiert, aufgerundet (Belgien)“. Die Regel, wann die Auswahl erscheint
/// (<c>PunkteuebernahmeMoeglich</c>, K3: weg bei zweiter Quellrunde und bei K.o.-Runde, „Abbrechen“ stellt sie wieder
/// her), prüft <c>RundenViewModelTests</c> (#782); die Sichtbarkeit selbst belegen dieses Szenario und
/// <c>PunktevortragTabelle</c>. Hier bleibt der Roundtrip des Modus. Es simuliert nichts (die Vorlage hat 240 Grunddurchgangsspiele). Eigene Klasse und damit eigene
/// App-Sitzung: ein Abbruch mit ungespeicherten Änderungen soll nur den eigenen Test treffen.</summary>
public sealed class PunkteuebernahmeFormularTests(TurnierverwaltungApp app) : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    private const string VORLAGE = "Belgische Pro League";
    private const string VARIANTE = "16 Teams · Play-offs 2024/25";
    private const string CHAMPIONS = "Champions-Play-offs";
    private const string EUROPE = "Europe-Play-offs";

    private const string HALBIERT = "halbiert, aufgerundet (Belgien)";
    private const string ALLE = "alle Punkte";

    /// <summary>K2: Der Modus der Vorlage steht im Formular; ein gewählter anderer Modus bleibt nach dem Speichern und dem
    /// Verlassen und erneuten Öffnen der Seite stehen (der Handtest fand hier „beim Laden auf keine zurückgesetzt“).</summary>
    [Fact]
    public void Modus_AusDerVorlage_WirdUmgestelltGespeichertUndBleibtNachDemNeuLaden()
    {
        var (turniere, name) = TurnierAnlegen();
        var runden = turniere.Runden();
        runden.Auswaehlen(CHAMPIONS);
        runden.PunkteuebernahmeSichtbarAbwarten(true).Should().BeTrue("die Champions-Play-offs haben genau eine Quellrunde mit Tabelle");
        runden.PunkteuebernahmeAbwarten(HALBIERT).Should().Be(HALBIERT, "davor: so steht es in der Vorlage");

        runden.PunkteuebernahmeWaehlen(ALLE);
        runden.PunkteuebernahmeAbwarten(ALLE).Should().Be(ALLE);
        runden.SpeichernFreigabeAbwarten(true).Should().BeTrue("die Umstellung ist eine ungespeicherte Änderung");
        runden.Speichern();

        app.Hauptfenster.MannschaftenOeffnen();
        var wieder = app.Hauptfenster.TurniereOeffnen();
        wieder.Kopf().Auswaehlen(name);
        var geladen = wieder.Runden();
        geladen.Auswaehlen(CHAMPIONS);
        geladen.PunkteuebernahmeAbwarten(ALLE).Should().Be(ALLE, "der gespeicherte Modus gilt nach dem Laden der Seite");
    }

    public void Dispose() => app.BeiFehlschlagBelegeSichern();

    private (TurnierlisteSeite Turniere, string Name) TurnierAnlegen()
    {
        string name = EindeutigerName();
        var turniere = app.Hauptfenster.TurniereOeffnen();
        turniere.AusVorlageErstellen(VORLAGE, VARIANTE, "2027", name);
        turniere.Kopf().Auswaehlen(name);
        return (turniere, name);
    }
}
