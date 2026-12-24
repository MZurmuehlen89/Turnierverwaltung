using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using FlaUI.Core.Tools;
using FluentAssertions;

namespace GuiTest.Framework.Tests;

public class WaitTests
{
    private static readonly TimeSpan _kurz = TimeSpan.FromMilliseconds(300);

    [Fact]
    public void UntilFound_LiefertDenErstenTreffer()
    {
        int versuche = 0;

        var ergebnis = Wait.UntilFound(() => ++versuche < 3 ? null : "gefunden", TimeSpan.FromSeconds(5), "Testwert");

        ergebnis.Should().Be("gefunden");
        versuche.Should().Be(3);
    }

    [Fact]
    public void UntilFound_OhneTreffer_MeldetZeitueberschreitungMitBeschreibung()
    {
        var aktion = () => Wait.UntilFound<string>(() => null, _kurz, "Hauptfenster");

        aktion.Should().Throw<WaitTimeoutException>().WithMessage("*Hauptfenster*");
    }

    [Fact]
    public void UntilFound_ComFehler_ZaehltAlsNochNichtUndWirdBeimTimeoutMitgeliefert()
    {
        var aktion = () => Wait.UntilFound<string>(() => throw new COMException("Element wird neu aufgebaut"), _kurz, "Element");

        aktion.Should().Throw<WaitTimeoutException>().WithInnerException<COMException>();
    }

    [Fact]
    public void UntilFound_AndereFehler_WerdenSofortWeitergereicht()
    {
        var dauer = Stopwatch.StartNew();
        var aktion = () => Wait.UntilFound<string>(() => throw new InvalidOperationException("App beendet"), TimeSpan.FromSeconds(5), "Element");

        aktion.Should().Throw<InvalidOperationException>();
        dauer.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(1));
    }

    // ── Erwarteter Wert (#834) ───────────────────────────────────────────

    [Fact]
    public void UntilExpected_LiefertDenWertDerDasWartenBeendet_OhneNeuZuLesen()
    {
        int gelesen = 0;

        var ergebnis = Wait.UntilExpected(() => ++gelesen, wert => wert == 2, TimeSpan.FromSeconds(5));

        ergebnis.Should().Be(2);
        gelesen.Should().Be(2);
    }

    [Fact]
    public void UntilExpected_NieErwartet_LiefertDenZuletztGelesenenWert()
    {
        int gelesen = 0;

        var ergebnis = Wait.UntilExpected(() => ++gelesen, _ => false, _kurz);

        ergebnis.Should().Be(gelesen).And.BePositive();
    }

    [Fact]
    public void UntilExpected_NieLesbar_MeldetDenFehlerDesLesens()
    {
        var aktion = () => Wait.UntilExpected<string>(() => throw new COMException("weg"), _ => true, _kurz);

        aktion.Should().Throw<COMException>();
    }

    // ── UIA-Zeitüberschreitung (#741) ────────────────────────────────────

    [Fact]
    public void UntilFound_EinmaligeZeitueberschreitung_ZaehltAlsNochNicht()
    {
        int versuche = 0;

        var ergebnis = Wait.UntilFound(
            () => ++versuche == 1 ? throw new TimeoutException("UIA Timeout") : "gefunden", TimeSpan.FromSeconds(5), "Element");

        ergebnis.Should().Be("gefunden");
    }

    [Fact]
    public void UntilStable_EinmaligeZeitueberschreitung_ZaehltAlsNochNicht()
    {
        int versuche = 0;

        var aktion = () => Wait.UntilStable(
            () => ++versuche == 1 ? throw new TimeoutException("UIA Timeout") : true,
            TimeSpan.FromMilliseconds(250), TimeSpan.FromSeconds(5), "stabil");

        aktion.Should().NotThrow();
    }

    [Fact]
    public void UntilFound_VerschachtelteAbgelaufeneWartezeit_WirdSofortWeitergereicht()
    {
        var dauer = Stopwatch.StartNew();
        var aktion = () => Wait.UntilFound<string>(
            () => Wait.UntilFound<string>(() => null, TimeSpan.FromMilliseconds(50), "innen"),
            TimeSpan.FromSeconds(5), "aussen");

        aktion.Should().Throw<WaitTimeoutException>().WithMessage("*innen*");
        dauer.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void UntilFound_DauerhafteZeitueberschreitung_MeldetWaitTimeoutMitInnererAusnahme()
    {
        var aktion = () => Wait.UntilFound<string>(() => throw new TimeoutException("UIA Timeout"), _kurz, "Element");

        aktion.Should().Throw<WaitTimeoutException>().WithInnerException<TimeoutException>().WithMessage("UIA Timeout");
    }

    // ── Win32 timeout from FlaUI (#788) ──────────────────────────────────

    // Built by FlaUI itself: its Win32Exception carries the code 0x800705B4 only in the message
    private static string Win32Timeout() => Com.Call<string>(
        () => throw new COMException("Timeout expired. (0x800705B4)", unchecked((int)0x800705B4)));

    [Fact]
    public void UntilFound_EinmaligerWin32Timeout_ZaehltAlsNochNicht()
    {
        int versuche = 0;

        var ergebnis = Wait.UntilFound(
            () => ++versuche == 1 ? Win32Timeout() : "gefunden", TimeSpan.FromSeconds(5), "Element");

        ergebnis.Should().Be("gefunden");
    }

    [Fact]
    public void UntilFound_DauerhafterWin32Timeout_MeldetWaitTimeoutMitInnererAusnahme()
    {
        var aktion = () => Wait.UntilFound(Win32Timeout, _kurz, "Element");

        aktion.Should().Throw<WaitTimeoutException>().WithInnerException<Win32Exception>();
    }

    [Fact]
    public void UntilFound_AndererWin32Fehler_WirdSofortWeitergereicht()
    {
        var dauer = Stopwatch.StartNew();
        var aktion = () => Wait.UntilFound<string>(
            () => throw new Win32Exception(5, "Zugriff verweigert"), TimeSpan.FromSeconds(5), "Element");

        aktion.Should().Throw<Win32Exception>();
        dauer.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void Until_ErfuellteBedingung_KehrtZurueck()
    {
        var aktion = () => Wait.Until(() => true, _kurz, "Bedingung");

        aktion.Should().NotThrow();
    }

    [Fact]
    public void UntilHasValue_LiefertDenErstenVorhandenenWert()
    {
        int versuche = 0;

        var ergebnis = Wait.UntilHasValue(() => ++versuche < 2 ? null : (int?)(versuche * 10), TimeSpan.FromSeconds(5), "Zahl");

        ergebnis.Should().Be(20);
    }

    [Fact]
    public void Within_ErfuellteBedingung_LiefertTrue()
    {
        Wait.Within(() => true, _kurz).Should().BeTrue();
    }

    [Fact]
    public void Within_Zeitueberschreitung_LiefertFalseStattZuWerfen()
    {
        Wait.Within(() => false, _kurz).Should().BeFalse();
    }

    [Fact]
    public void UntilStable_BedingungHaeltLangGenug_KehrtZurueck()
    {
        var dauer = Stopwatch.StartNew();

        Wait.UntilStable(() => true, TimeSpan.FromMilliseconds(250), TimeSpan.FromSeconds(5), "stabil");

        dauer.Elapsed.Should().BeGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(250));
    }

    [Fact]
    public void UntilStable_FlackerndeBedingung_ErreichtNieDieStabilitaet()
    {
        bool wert = false;

        var aktion = () => Wait.UntilStable(() => wert = !wert, TimeSpan.FromMilliseconds(250), TimeSpan.FromSeconds(1), "flackert");

        aktion.Should().Throw<WaitTimeoutException>().WithMessage("*flackert*");
    }
}
