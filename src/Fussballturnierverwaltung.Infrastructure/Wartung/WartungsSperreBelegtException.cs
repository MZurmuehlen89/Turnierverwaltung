namespace Fussballturnierverwaltung.Infrastructure.Wartung;

/// <summary>Ein anderes Programm hält die <see cref="WartungsSperre"/> länger als erlaubt. Bewusst keine
/// <see cref="TimeoutException"/>: Die würde <c>Verbindungspruefung</c> als Verbindungsfehler lesen und in der App das
/// Verbindungsformular öffnen, obwohl die Verbindung steht.</summary>
public sealed class WartungsSperreBelegtException(string meldung) : Exception(meldung);
