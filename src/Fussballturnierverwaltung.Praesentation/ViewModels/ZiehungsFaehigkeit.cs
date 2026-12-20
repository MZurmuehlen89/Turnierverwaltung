namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Hat die Oberfläche eine Ziehungsanzeige (TV-Modus, Ziehung von Hand)? Jeder Host registriert seine Angabe
/// (WinUI ja, Web bis #802 nein, #801).</summary>
public sealed record ZiehungsFaehigkeit(bool Vorhanden);
