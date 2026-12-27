using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;

namespace Fussballturnierverwaltung.Application.Zugaenge;

public enum BenutzerArt
{
    /// <summary>App-Administrator: wer auf dem Host arbeitet (WinUI immer, der Browser nach einem Einmal-Link, #658) oder
    /// ein Benutzerkonto mit diesem Recht (#847).</summary>
    Administrator,

    /// <summary>Jedes andere Benutzerkonto, gleich welche Gruppen es in seinen Turnieren hat.</summary>
    Helfer,

    /// <summary>Der Web-Server selbst, außerhalb jeder Sitzung: Migration, Anmeldung, Prüfung der Zugänge.</summary>
    Server
}

/// <summary>Wer gerade arbeitet (#658). Verwiesen wird immer auf <paramref name="KontoId"/>, nie auf den Namen: Der lässt
/// sich ändern.</summary>
/// <param name="KontoId">Id des <see cref="Benutzerkonto"/>; null für den Host und den Server.</param>
public sealed record Benutzer(BenutzerArt Art, string Anzeigename, int? KontoId = null)
{
    public static Benutzer Administrator { get; } = new(BenutzerArt.Administrator, "Administrator");
    public static Benutzer Server { get; } = new(BenutzerArt.Server, "Web-Server");

    public static Benutzer Helfer(int kontoId, string name) => new(BenutzerArt.Helfer, name, kontoId);

    public static Benutzer Von(Benutzerkonto konto) =>
        new(konto.IstAppAdministrator ? BenutzerArt.Administrator : BenutzerArt.Helfer, konto.Name, konto.Id);

    public bool IstAdministrator => Art == BenutzerArt.Administrator;

    /// <summary>Bis zu den Rechten je Gruppe (#659) dürfen alle außer dem App-Administrator alles sehen und nichts ändern.</summary>
    public bool NurLesen => Art == BenutzerArt.Helfer;
}
