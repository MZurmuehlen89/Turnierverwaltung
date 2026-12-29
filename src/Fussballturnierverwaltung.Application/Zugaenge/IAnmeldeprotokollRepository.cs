using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;

namespace Fussballturnierverwaltung.Application.Zugaenge;

public interface IAnmeldeprotokollRepository
{
    Task HinzufuegenAsync(Anmeldeeintrag eintrag, CancellationToken ct = default);

    /// <summary>Die neuesten zuerst, höchstens <paramref name="anzahl"/>.</summary>
    /// <param name="vorId">Nur ältere als dieser Eintrag; null = von vorn.</param>
    Task<IReadOnlyList<Anmeldeeintrag>> NeuesteAsync(int? vorId, int anzahl, CancellationToken ct = default);

    Task AelterLoeschenAsync(DateTime grenzeUtc, CancellationToken ct = default);
}
