using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Application.Ranglisten;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Zufall;
using Fussballturnierverwaltung.Tests.Zufall;
using Fussballturnierverwaltung.Tests.Zugaenge;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fussballturnierverwaltung.Tests.Auslosungen;

/// <summary>Baut den <see cref="AuslosungService"/> mit seinen Bausteinen wie in der App — nicht angegebene
/// Abhängigkeiten sind leere Attrappen, der Zufall ist eine feste Seed-Folge.</summary>
internal static class AuslosungDienste
{
    #pragma warning disable S107 // Testdaten-Helfer: Aufrufer setzen nur einzelne der benannten optionalen Parameter (#517)
    public static AuslosungService Service(
        IAuslosungRepository repository,
        ITurnierRundeRepository? runden = null,
        IPlatzhalterKaskadeService? kaskade = null,
        IRanglisteRepository? ranglisten = null,
        IVerbandsQuoteRepository? verbandsQuoten = null,
        Zufallsquelle? zufallsquelle = null)
    #pragma warning restore S107
    {
        runden ??= new FakeTurnierRundeRepository();
        var pruefung = new AuslosungsPruefung(
            verbandsQuoten ?? new FakeVerbandsQuoteRepository(), new FakeLandesQuoteRepository(), new AuslosungsValidator());
        var vorbereitung = new AuslosungsVorbereitung(
            repository, runden, pruefung, ranglisten ?? new FakeRanglisteRepository());
        return new AuslosungService(
            repository, runden, vorbereitung, kaskade ?? new FakePlatzhalterKaskadeService(),
            zufallsquelle ?? TestZufall.Folge(), TestRechte.Host(), NullLogger<AuslosungService>.Instance);
    }
}
