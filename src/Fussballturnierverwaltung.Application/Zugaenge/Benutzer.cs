namespace Fussballturnierverwaltung.Application.Zugaenge;

public enum BenutzerArt
{
    /// <summary>Wer auf dem Host arbeitet (#658): WinUI immer, der Browser nach einem Einmal-Link.</summary>
    Administrator,

    /// <summary>Ein Helfer mit eigenem Zugang (QR-Code oder PIN).</summary>
    Helfer,

    /// <summary>Der Web-Server selbst, außerhalb jeder Sitzung: Migration, Anmeldung, Prüfung der Zugänge.</summary>
    Server
}

/// <summary>Wer gerade arbeitet (#658). Verwiesen wird immer auf <paramref name="ZugangId"/>, nie auf den Namen: Die
/// Bezeichnung eines Zugangs lässt sich ändern.</summary>
/// <param name="ZugangId">Id des <c>TurnierZugang</c>, nur bei einem Helfer.</param>
public sealed record Benutzer(BenutzerArt Art, string Anzeigename, int? ZugangId = null)
{
    public static Benutzer Administrator { get; } = new(BenutzerArt.Administrator, "Administrator");
    public static Benutzer Server { get; } = new(BenutzerArt.Server, "Web-Server");

    public static Benutzer Helfer(int zugangId, string bezeichnung) => new(BenutzerArt.Helfer, bezeichnung, zugangId);

    public bool IstAdministrator => Art == BenutzerArt.Administrator;

    /// <summary>Bis zu den Rechten je Rolle (#659) dürfen Helfer alles sehen und nichts ändern.</summary>
    public bool NurLesen => Art == BenutzerArt.Helfer;
}
