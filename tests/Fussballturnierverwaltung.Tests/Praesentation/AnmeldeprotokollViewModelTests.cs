using FluentAssertions;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Seite „Anmeldeprotokoll“ (#846 K8) und „Zuletzt angemeldet“ auf der Seite „Benutzer“ (K9).</summary>
public sealed class AnmeldeprotokollViewModelTests : IDisposable
{
    private readonly ViewModelUmgebung _umgebung = new();

    public void Dispose() => _umgebung.Dispose();

    [Fact]
    public async Task OhneEintraege_ZeigtDieSeiteDenLeerzustand()
    {
        var seite = _umgebung.Erzeugen<AnmeldeprotokollViewModel>();

        await seite.AktivierenAsync();

        seite.IstLeer.Should().BeTrue();
        seite.MehrLadenCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task Eintraege_ErscheinenNeuesteZuerst_UndAeltereAufWunsch()
    {
        _umgebung.Vorbereiten(kontext =>
        {
            for (int i = 1; i <= AnmeldeprotokollService.JE_SEITE + 1; i++)
                kontext.Add(new Anmeldeeintrag
                {
                    ZeitUtc = DateTime.UtcNow, Ereignis = AnmeldeEreignis.Angemeldet, BenutzerNummer = i, Name = $"Anna {i}"
                });
        });
        var seite = _umgebung.Erzeugen<AnmeldeprotokollViewModel>();

        await seite.AktivierenAsync();

        seite.Eintraege.Should().HaveCount(AnmeldeprotokollService.JE_SEITE);
        seite.Eintraege[0].Titel.Should().Be("Angemeldet · Anna 101 #101");
        await seite.MehrLadenCommand.ExecuteAsync(null);
        seite.Eintraege.Should().HaveCount(AnmeldeprotokollService.JE_SEITE + 1);
        seite.Eintraege[^1].Titel.Should().Be("Angemeldet · Anna 1 #1");
        seite.HatMehr.Should().BeFalse();
    }

    [Fact]
    public void Zeile_NenntWegAdresseGeraetUndGrund()
    {
        var zeile = AnmeldeprotokollZeile.Von(new()
        {
            Ereignis = AnmeldeEreignis.Abgelehnt, Weg = AnmeldeWeg.QrCode, BenutzerNummer = 4,
            Name = Anmeldeeintrag.AnonymerName(4), Netzadresse = "10.0.0.2", Geraet = "ab12", Grund = "Zugang deaktiviert"
        }, new DateTime(2027, 6, 12, 10, 5, 7, DateTimeKind.Unspecified));

        zeile.Titel.Should().Be("Abgelehnt · Anonymisiert #4");
        zeile.Untertitel.Should().Be("12.06.2027 10:05:07 · QR-Code · 10.0.0.2 · Gerät ab12 · Zugang deaktiviert");
    }

    [Fact]
    public async Task Benutzerliste_NenntDieLetzteAnmeldungOderNochNie()
    {
        _umgebung.Vorbereiten(kontext =>
        {
            kontext.Add(new Benutzerkonto { Name = "Anna", LetzteAnmeldung = new DateTime(2027, 6, 12, 10, 0, 0, DateTimeKind.Utc) });
            kontext.Add(new Benutzerkonto { Name = "Ben" });
        });
        var seite = _umgebung.Erzeugen<BenutzerViewModel>();

        await seite.AktivierenAsync();

        var texte = seite.Benutzer.Select(b => b.ZuletztAngemeldet).ToList();
        texte[0].Should().StartWith("Zuletzt angemeldet: 12.06.2027");
        texte[1].Should().Be("Zuletzt angemeldet: noch nie");
    }
}
