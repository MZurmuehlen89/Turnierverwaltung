namespace Fussballturnierverwaltung.Application.Zugaenge;

/// <summary>Die Adresse im QR-Code eines Helfers (#658).</summary>
public static class Zugangslink
{
    public const string PFAD = "zugang";

    /// <summary>Der Schlüssel steht hinter <c>#</c>: Diesen Teil sendet der Browser nicht mit, er gelangt in kein Log.</summary>
    public static Uri Fuer(Uri server, ZugangCode code) => new(server, $"/{PFAD}#{code.Schluessel}");
}
