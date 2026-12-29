using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Ein Eintrag des Anmeldeprotokolls (#846) als zwei Textzeilen.</summary>
/// <param name="Id">Für das Nachladen.</param>
/// <param name="Titel">Was geschah und wem.</param>
/// <param name="Untertitel">Wann und wie.</param>
public sealed record AnmeldeprotokollZeile(int Id, string Titel, string Untertitel)
{
    /// <param name="ortszeit">Zeitpunkt des Eintrags in Ortszeit.</param>
    public static AnmeldeprotokollZeile Von(Anmeldeeintrag e, DateTime ortszeit) => new(
        e.Id,
        Verbunden(Ereignistext(e.Ereignis), Person(e)),
        Verbunden(
            $"{ortszeit:dd.MM.yyyy HH:mm:ss}", Wegtext(e.Weg), Leer(e.Netzadresse),
            e.Geraet.Length == 0 ? null : $"Gerät {e.Geraet}", e.NeuesGeraet ? "neu gebunden" : null, Leer(e.Grund)));

    /// <summary>So lesen Screenreader die Zeile.</summary>
    public override string ToString() => Verbunden(Titel, Untertitel);

    private static string Verbunden(params string?[] teile) => string.Join(" · ", teile.Where(t => t is not null));

    private static string? Leer(string text) => text.Length == 0 ? null : text;

    private static string? Person(Anmeldeeintrag e) => e switch
    {
        { BenutzerNummer: { } nummer } when e.Name == Anmeldeeintrag.AnonymerName(nummer) => e.Name,
        { BenutzerNummer: { } nummer } => $"{e.Name} #{nummer}",
        _ => Leer(e.Name)
    };

    private static string Ereignistext(AnmeldeEreignis ereignis) => ereignis switch
    {
        AnmeldeEreignis.Angemeldet => "Angemeldet",
        AnmeldeEreignis.Abgelehnt => "Abgelehnt",
        AnmeldeEreignis.Gesperrt => "PIN gesperrt",
        AnmeldeEreignis.Abgemeldet => "Abgemeldet",
        AnmeldeEreignis.Deaktiviert => "Zugang deaktiviert",
        AnmeldeEreignis.NeuerCode => "Neuer Code",
        AnmeldeEreignis.Anonymisiert => "Anonymisiert",
        _ => ereignis.ToString()
    };

    private static string? Wegtext(AnmeldeWeg? weg) => weg switch
    {
        AnmeldeWeg.Pin => "PIN",
        AnmeldeWeg.QrCode => "QR-Code",
        AnmeldeWeg.AdministratorLink => "Administrator-Link",
        _ => null
    };
}
