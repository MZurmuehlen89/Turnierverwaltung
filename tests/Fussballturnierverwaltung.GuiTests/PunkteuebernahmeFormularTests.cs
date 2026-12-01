using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;
using static Fussballturnierverwaltung.GuiTests.HandTurnier;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Auswahl „Punkteübernahme“ im Rundenformular (#719, Lücke aus #355), an der Vorlage „Belgische Pro League“:
/// Die Champions-Play-offs übernehmen „halbiert, aufgerundet (Belgien)“. Die Regel, wann die Auswahl erscheint
/// (<c>PunkteuebernahmeMoeglich</c>), sitzt im WinUi-Projekt, das die Unit-Tests nicht erreichen – deshalb dieses
/// Szenario. Es simuliert nichts (die Vorlage hat 240 Grunddurchgangsspiele). Eigene Klasse und damit eigene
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

    /// <summary>K3: Mit einer zweiten Quellrunde und mit der Rundenart „K.o.-Runde“ verschwindet die Auswahl; „Abbrechen“
    /// stellt sie mit dem gespeicherten Wert wieder her.</summary>
    [Fact]
    public void Auswahl_VerschwindetBeiZweiterQuellrundeUndBeiKoRunde_KommtMitAbbrechenZurueck()
    {
        var (turniere, _) = TurnierAnlegen();
        var runden = turniere.Runden();
        runden.Auswaehlen(CHAMPIONS);
        runden.PunkteuebernahmeSichtbarAbwarten(true).Should().BeTrue("davor: genau eine Quellrunde, Rundenart Liga");

        runden.RundenartWaehlen("K.o.-Runde");
        runden.PunkteuebernahmeSichtbarAbwarten(false).Should().BeFalse("eine K.o.-Runde hat keine Tabelle");
        runden.Abbrechen();
        runden.PunkteuebernahmeSichtbarAbwarten(true).Should().BeTrue("Abbrechen verwirft die Rundenart");
        runden.PunkteuebernahmeAbwarten(HALBIERT).Should().Be(HALBIERT, "der gespeicherte Wert ist wieder da");

        runden.Auswaehlen(EUROPE);
        runden.AusgehendeRegelAnlegen(CHAMPIONS);
        runden.Auswaehlen(CHAMPIONS);
        runden.PunkteuebernahmeSichtbarAbwarten(false).Should().BeFalse("die Champions-Play-offs haben jetzt zwei Quellrunden");
        runden.Abbrechen();
        runden.Auswaehlen(CHAMPIONS);
        runden.PunkteuebernahmeSichtbarAbwarten(true).Should().BeTrue("Abbrechen verwirft die zweite Regel");
        runden.PunkteuebernahmeAbwarten(HALBIERT).Should().Be(HALBIERT);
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
