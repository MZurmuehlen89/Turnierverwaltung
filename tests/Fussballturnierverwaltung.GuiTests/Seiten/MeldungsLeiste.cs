using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using GuiTest.Framework;

namespace Fussballturnierverwaltung.GuiTests.Seiten;

/// <summary>Die Meldungsleiste eines Formulars (#594): eine Kante <c>&lt;Präfix&gt;.Meldungen</c> mit Zähler, die die
/// Meldungen <c>.Fehlermeldung</c>, <c>.Fehler</c> und <c>.Hinweis</c> aufklappt. Eingeklappt stehen die Meldungen
/// nicht im UIA-Baum – jede Abfrage klappt die Leiste darum erst auf, sofern sie da ist (ohne Meldung fehlt sie).
/// Gelesen wird erst, wenn die Liste alle Meldungen zeigt, die die Kante zählt: Direkt nach dem ersten Aufklappen fehlen
/// sie im UIA-Baum noch, die Leiste läse sich dann als fehlerfrei (#834).
/// Die Abfragen eignen sich für Warteschleifen: Aufklappen ist wiederholbar.</summary>
public sealed class MeldungsLeiste(Window fenster, string praefix)
{
    private static readonly string[] _meldungsarten = ["Fehler", "Fehlermeldung", "Hinweis"];

    /// <summary>Die Speicher-/Statusmeldung; leer, solange keine angezeigt wird.</summary>
    public string Fehlermeldung => Aufgeklappt(() => fenster.TryFindById($"{praefix}.Fehlermeldung")?.NameOrEmpty() ?? string.Empty);

    /// <summary>Die Fehler der Live-Prüfung.</summary>
    public IReadOnlyList<string> Fehler =>
        Aufgeklappt<IReadOnlyList<string>>(() => [.. fenster.FindAllById($"{praefix}.Fehler").Select(f => f.NameOrEmpty())]);

    /// <summary>Der Hinweis, der das Speichern nicht verhindert; leer, solange keiner angezeigt wird.</summary>
    public string Hinweis => Aufgeklappt(() => fenster.TryFindById($"{praefix}.Hinweis")?.NameOrEmpty() ?? string.Empty);

    /// <summary>Wie <see cref="Fehlermeldung"/>, aber ohne Aufklappen: Ein Speicherfehler klappt die Leiste selbst auf,
    /// ein bloßer Hinweis soll das Formular nicht verdecken (#703).</summary>
    public string Speicherfehler => fenster.TryFindById($"{praefix}.Fehlermeldung")?.NameOrEmpty() ?? string.Empty;

    /// <summary>Wirft, wenn nach dem Speichern eine Fehlermeldung offen steht (#703: Ein abgelehntes Land fiel erst
    /// Schritte später auf). Erst nach dem Ladezustand „Bereit“ aufrufen. Das Warten wiederholt nur das Lesen, falls die
    /// Oberfläche gerade neu aufgebaut wird; auch die leere Meldung ist ein Ergebnis.</summary>
    public void SpeicherfehlerMelden()
    {
        string meldung = Wait.UntilFound(() => Speicherfehler, Wait.DefaultTimeout, $"Meldungsleiste '{praefix}' lesbar");
        if (meldung.Length > 0)
            throw new InvalidOperationException($"{praefix}: Speichern meldete einen Fehler: {meldung}");
    }

    /// <summary>Klickt den Fehler <paramref name="fehler"/> an (#595): mit Feldbezug ein Knopf, der ins Feld springt;
    /// die Leiste klappt danach zu.</summary>
    public void Anspringen(string fehler) => Aufgeklappt(() =>
    {
        Wait.UntilFound(() => fenster.FindAllById($"{praefix}.Fehler").FirstOrDefault(f => f.NameOrEmpty() == fehler),
            Wait.DefaultTimeout, $"Fehler '{fehler}' in der Meldungsleiste").AsButton().Invoke();
        return true;
    });

    private T Aufgeklappt<T>(Func<T> lesen)
    {
        Wait.Until(AufgeklapptUndVollstaendig, Wait.DefaultTimeout, $"alle gezählten Meldungen in der Leiste '{praefix}'");
        return lesen();
    }

    // Aufgeklappt wird bei jedem Versuch: Verschwinden die Meldungen kurz und kommen wieder, klappt die App die Leiste zu
    private bool AufgeklapptUndVollstaendig()
    {
        if (fenster.TryFindById($"{praefix}.Meldungen") is not { } kante) return true; // ohne Meldung keine Kante
        var umschalter = kante.Patterns.Toggle.PatternOrDefault;
        if (umschalter?.ToggleState.Value == ToggleState.Off) umschalter.Toggle();
        return _meldungsarten.Sum(art => fenster.FindAllById($"{praefix}.{art}").Count) >= Gezaehlt(kante);
    }

    // Der Name der Kante zählt alle Meldungen: „2 Fehler“, „1 Hinweis“ oder „2 Fehler · 1 Hinweis“
    private static int Gezaehlt(AutomationElement kante) =>
        kante.NameOrEmpty().Split(' ').Sum(teil => int.TryParse(teil, out int anzahl) ? anzahl : 0);
}
