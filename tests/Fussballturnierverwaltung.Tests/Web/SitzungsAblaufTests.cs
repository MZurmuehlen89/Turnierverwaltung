using FluentAssertions;
using Fussballturnierverwaltung.Application.Diagnose;
using Fussballturnierverwaltung.Praesentation.Helpers;
using Fussballturnierverwaltung.Tests.Praesentation;
using Fussballturnierverwaltung.Web.Sitzung;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#794 K4/K8: Jede eingehende Aktivität einer Sitzung trägt deren Zuordnung in alles, was sie startet.</summary>
public class SitzungsAblaufTests
{
    /// <summary>Wie Blazor Server eine eingehende Aktivität (Klick, JS-Aufruf) durch den Handler schickt.</summary>
    private static Task AktivitaetAsync(SitzungsAblauf ablauf, Func<Task> arbeit) =>
        Task.Run(() => ablauf.CreateInboundActivityHandler(_ => arbeit())(null!));

    [Fact]
    public async Task Aktivitaet_ReihtTaktAusFremdemThreadBeiDerEigenenOberflaecheEin()
    {
        var ablauf = new SitzungsAblauf();
        // Nur für den Start aktuell (wie das Wurzel-Bauteil im Circuit), sonst landete auch die Fortsetzung des Tests
        // nach dem await im Sammelkontext und liefe nie
        var oberflaeche = new SammelKontext();
        ablauf.OberflaecheGestartet();
        oberflaeche.Dispose();
        var gelaufen = false;

        await AktivitaetAsync(ablauf, () => Task.Run(() => OberflaechenTakt.Einreihen(() => gelaufen = true)));

        oberflaeche.Wartend.Should().Be(1);
        oberflaeche.AllesAusfuehren();
        gelaufen.Should().BeTrue();
    }

    [Fact]
    public async Task Aktivitaet_OrdnetVorgaengeDerSitzungZu()
    {
        var a = new SitzungsAblauf();
        var b = new SitzungsAblauf();
        IDisposable? vorgang = null;

        await AktivitaetAsync(a, () =>
        {
            vorgang = NullLogger.Instance.Vorgang("Sitzungsablauf", "lädt");
            return Task.CompletedTask;
        });
        try
        {
            AblaufVorgang.Offene(a.Id).Should().ContainSingle();
            AblaufVorgang.Offene(b.Id).Should().BeEmpty();
        }
        finally
        {
            vorgang?.Dispose();
        }
    }
}
