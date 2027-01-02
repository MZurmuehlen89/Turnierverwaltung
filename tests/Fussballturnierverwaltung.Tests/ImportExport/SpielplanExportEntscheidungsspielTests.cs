using System.Text.Json;
using FluentAssertions;
using Fussballturnierverwaltung.Application.ImportExport;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Fussballturnierverwaltung.Tests.Spielplan;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fussballturnierverwaltung.Tests.ImportExport;

/// <summary>Der Spielplan-Export (CSV und JSON) kennzeichnet Entscheidungsspiele mit ihrem Platz und nennt den neutralen
/// Platz (#484, K14). Einen Turnier-Import gibt es nicht.</summary>
public sealed class SpielplanExportEntscheidungsspielTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task CsvUndJson_NennenPlatzUndNeutralenPlatz()
    {
        using var ctx = EntscheidungsspielLiga.Aufbauen(EntscheidungsspielFormat.Einzelspiel);
        await new SpielplanDienste(ctx).Entscheidungsspiele.AbgleichenAsync(EntscheidungsspielLiga.INSTANZ, Ct);
        var export = new TurnierExportService(
            new SpielRepository(ctx), new TurnierInstanzRepository(ctx), new HostBenutzer(), NullLogger<TurnierExportService>.Instance);
        using var csv = new MemoryStream();
        using var json = new MemoryStream();

        await export.SpielplanExportierenCsvAsync(EntscheidungsspielLiga.INSTANZ, csv, Ct);
        await export.TurnierExportierenJsonAsync(EntscheidungsspielLiga.INSTANZ, json, Ct);

        string[] zeilen = Datenstrom.Text(csv).TrimEnd().ReplaceLineEndings("\n").Split('\n');
        zeilen[0].Should().EndWith(";EntscheidungsspielUmPlatz;NeutralerPlatz");
        zeilen.Skip(1).Count(z => z.EndsWith(";;nein", StringComparison.Ordinal)).Should().Be(6);
        zeilen.Skip(1).Should().ContainSingle(z => z.EndsWith(";1;ja", StringComparison.Ordinal));

        using var dokument = JsonDocument.Parse(Datenstrom.Text(json));
        var spiel = dokument.RootElement.GetProperty("runden")[0].GetProperty("spiele").EnumerateArray()
            .Single(s => s.GetProperty("entscheidungsspielUmPlatz").ValueKind == JsonValueKind.Number);
        spiel.GetProperty("entscheidungsspielUmPlatz").GetInt32().Should().Be(1);
        spiel.GetProperty("neutralerPlatz").GetBoolean().Should().BeTrue();
    }
}
