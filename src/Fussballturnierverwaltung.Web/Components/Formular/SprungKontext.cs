using Fussballturnierverwaltung.Application.Abstraktionen;

namespace Fussballturnierverwaltung.Web.Components.Formular;

/// <summary>Die Felder eines Formulars, per CascadingValue an <see cref="FeldRahmen"/> und <see cref="MeldungsLeiste"/>
/// (#799): Ein Sprung aus der Leiste sucht darin das Feld, das die Meldung hält – das Gegenstück zur Suche im
/// Elementbaum der WinUI (<c>Feldmarkierung.Anspringen</c>).</summary>
public sealed class SprungKontext
{
    private readonly List<FeldRahmen> _felder = [];

    internal void Anmelden(FeldRahmen feld) => _felder.Add(feld);

    internal void Abmelden(FeldRahmen feld) => _felder.Remove(feld);

    internal FeldRahmen? Finden(Feldfehler meldung) => _felder.FirstOrDefault(f => f.Haelt(meldung));
}
