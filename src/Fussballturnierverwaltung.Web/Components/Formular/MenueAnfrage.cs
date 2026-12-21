namespace Fussballturnierverwaltung.Web.Components.Formular;

/// <summary>Anforderung eines Kontextmenüs aus der <c>MarkierListe</c> (#803): die angeklickte Zeile, die Markierung
/// samt ihr und der Ort. Ohne Mauszeiger sind <paramref name="X"/> und <paramref name="Y"/> 0, dann zählt
/// <paramref name="AnkerId"/>.</summary>
public sealed record MenueAnfrage<T>(T Zeile, IReadOnlyList<T> Auswahl, double X, double Y, string AnkerId);
