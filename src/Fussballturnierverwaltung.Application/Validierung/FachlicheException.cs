namespace Fussballturnierverwaltung.Application.Validierung;

/// <summary>Eine verletzte Regel, deren Text für den Nutzer geschrieben ist. Nur solche Meldungen zeigt die Oberfläche
/// (<see cref="Nutzermeldung"/>, #843 K10): <see cref="InvalidOperationException"/> werfen auch EF Core und .NET, mit
/// technischem Text. Erbt davon, damit bestehende Behandlungen weiter greifen.</summary>
public class FachlicheException : InvalidOperationException
{
    public FachlicheException(string meldung) : base(meldung) { }

    public FachlicheException(string meldung, Exception ursache) : base(meldung, ursache) { }
}
