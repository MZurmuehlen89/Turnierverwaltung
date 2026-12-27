using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;

namespace Fussballturnierverwaltung.Application.Zugaenge;

/// <summary>QR-Schlüssel und PIN eines Benutzers im Klartext, nur zur Anzeige beim Administrator.</summary>
public sealed record ZugangCode(string Schluessel, string Pin)
{
    /// <summary>Kein Geheimnis in Meldungen und Logs (#658 K11).</summary>
    public override string ToString() => nameof(ZugangCode);
}

/// <summary>Erzeugt, schützt und vergleicht QR-Schlüssel und PIN (#658).</summary>
public sealed class ZugangsGeheimnisse(IGeheimnisSchutz schutz)
{
    public const int PIN_LAENGE = 8;
    private const int SCHLUESSEL_BYTES = 32;
    // Die Zwecke heißen weiter wie der Zugang aus #658: Mit anderen wären die bisherigen Codes nicht mehr lesbar
    private const string ZWECK_SCHLUESSEL = "TurnierZugang.Schluessel";
    private const string ZWECK_PIN = "TurnierZugang.Pin";

    // Bewusst nicht die Zufallsquelle: Sie ist für wiederholbare Auslosungen da, ein Geheimnis darf nicht vorhersagbar sein.
    public static string NeuerZufallstext() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(SCHLUESSEL_BYTES));

    /// <summary>Neuer Schlüssel und neue PIN. Die PIN ist unter <paramref name="vorhandene"/> eindeutig, sonst wäre bei der
    /// Anmeldung offen, wer gemeint ist.</summary>
    public void NeuVergeben(Benutzerkonto konto, IReadOnlyCollection<Benutzerkonto> vorhandene)
    {
        var vergeben = vorhandene.Select(z => Oeffnen(ZWECK_PIN, z.PinGeschuetzt)).ToHashSet();
        string pin;
        do pin = RandomNumberGenerator.GetString("0123456789", PIN_LAENGE);
        while (vergeben.Contains(pin));

        konto.PinGeschuetzt = schutz.Schuetzen(ZWECK_PIN, pin);
        konto.SchluesselGeschuetzt = schutz.Schuetzen(ZWECK_SCHLUESSEL, NeuerZufallstext());
    }

    /// <summary>null, wenn der Code auf diesem Rechner nicht lesbar ist; dann hilft nur ein neuer.</summary>
    public ZugangCode? Oeffnen(Benutzerkonto konto) =>
        Oeffnen(ZWECK_SCHLUESSEL, konto.SchluesselGeschuetzt) is { } schluessel
        && Oeffnen(ZWECK_PIN, konto.PinGeschuetzt) is { } pin
            ? new ZugangCode(schluessel, pin)
            : null;

    public bool SchluesselPasst(Benutzerkonto konto, string schluessel) =>
        Gleich(Oeffnen(ZWECK_SCHLUESSEL, konto.SchluesselGeschuetzt), schluessel);

    public bool PinPasst(Benutzerkonto konto, string pin) =>
        Gleich(Oeffnen(ZWECK_PIN, konto.PinGeschuetzt), pin);

    /// <summary>null auch nach dem Anonymisieren: Dann gibt es keinen Code mehr.</summary>
    private string? Oeffnen(string zweck, string? geschuetzt) =>
        geschuetzt is null ? null : schutz.Oeffnen(zweck, geschuetzt);

    /// <summary>Vergleicht in gleichbleibender Zeit, damit die Antwortdauer nichts über das Geheimnis verrät.</summary>
    private static bool Gleich(string? erwartet, string eingegeben) =>
        erwartet is not null
        && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(erwartet), Encoding.UTF8.GetBytes(eingegeben));
}
