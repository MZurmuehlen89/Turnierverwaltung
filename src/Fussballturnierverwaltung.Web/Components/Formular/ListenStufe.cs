namespace Fussballturnierverwaltung.Web.Components.Formular;

/// <summary>Stellung eines Eintrags im Baum der <c>AuswahlListe</c> (#551).</summary>
/// <param name="Ebene">0 = oberste Ebene.</param>
/// <param name="Aufgeklappt">Nur Gruppenköpfe; <c>null</c> = gewöhnlicher Eintrag.</param>
public readonly record struct ListenStufe(int Ebene, bool? Aufgeklappt);
