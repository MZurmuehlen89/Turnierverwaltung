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

    /// <summary>Zählt nur bei <see cref="BenutzerArt.Helfer"/>: Der App-Administrator darf ohne Zuordnung alles.</summary>
    public Turnierzugang Turniere { get; init; } = Turnierzugang.Keiner;

    public bool IstAdministrator => Art == BenutzerArt.Administrator;

    /// <summary>Darf in keinem Turnier etwas ändern: Ergebnisse eintragen ist das kleinste Recht dazu. Diese Benutzer
    /// bekommen eine Verbindung, auf der schon die Datenbank jede Änderung ablehnt.</summary>
    public bool NurLesen => Art == BenutzerArt.Helfer && !DarfIrgendwo(Berechtigung.ErgebnisseEintragen);

    public bool Darf(Berechtigung berechtigung, int turnierId) =>
        IstAdministrator || (Art == BenutzerArt.Helfer && Turniere.Darf(Rechtetabelle.Zu(berechtigung), turnierId));

    /// <summary>In mindestens einem Turnier, z. B. für Menüpunkte und das Einzelspiel. Rechte, die keine Gruppe hat, hat
    /// damit nur der App-Administrator.</summary>
    public bool DarfIrgendwo(Berechtigung berechtigung) =>
        IstAdministrator || (Art == BenutzerArt.Helfer && Turniere.DarfIrgendwo(Rechtetabelle.Zu(berechtigung)));

    /// <summary>Offene Seiten halten Menü, Befehle und Datenbankverbindung mit den Rechten, mit denen sie entstanden. Sie
    /// passen weiter, solange höchstens Turniere dazugekommen sind, die ihm keine neue Art von Recht bringen: Daran hängen
    /// Menüpunkte und Verbindung.</summary>
    public bool PasstZuSeitenVon(Benutzer frueher) =>
        Art == frueher.Art && Turniere.Enthaelt(frueher.Turniere)
        && Rechtetabelle.Alle.All(r => DarfIrgendwo(r.Berechtigung) == frueher.DarfIrgendwo(r.Berechtigung));
}
