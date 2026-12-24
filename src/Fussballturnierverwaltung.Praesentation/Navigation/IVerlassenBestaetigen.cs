namespace Fussballturnierverwaltung.Praesentation.Navigation;

/// <summary>Für ViewModels, die vor dem Wegnavigieren selbst nachfragen: um einen laufenden Vorgang beenden zu lassen
/// (z.B. die TV-Ziehung der Auslosung, #406) oder um die Änderungen mehrerer Reiter gemeinsam zu speichern (#820,
/// #833). Sonst genügt <see cref="IHatUngespeicherteAenderungen"/>.</summary>
public interface IVerlassenBestaetigen
{
    /// <summary><c>false</c> = der Nutzer will bleiben, die Navigation unterbleibt.</summary>
    Task<bool> VerlassenBestaetigenAsync();
}
