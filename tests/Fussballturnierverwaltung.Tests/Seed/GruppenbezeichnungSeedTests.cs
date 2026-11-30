using FluentAssertions;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Seed.Daten;

namespace Fussballturnierverwaltung.Tests.Seed;

/// <summary>#710: Nach der Turnierregel haben nur WM 1974–1978 und WM 1982 zwei Gruppenphasen – deren erste Runde
/// bekommt Nummern, alle anderen Gruppenphasen im Seed Buchstaben.</summary>
public class GruppenbezeichnungSeedTests
{
    [Fact]
    public void NurDieErstenRundenVonWm1974Und1982HabenNummern()
    {
        var mitNummern = new List<string>();
        foreach (var vorlage in TurnierVorlagenSeedDaten.Erstellen())
        {
            var runden = vorlage.Runden.OrderBy(r => r.Reihenfolge).ToList();
            var arten  = runden.Select(r => r.Rundenart).ToList();
            for (int i = 0; i < runden.Count; i++)
                if (runden[i].Rundenart == Rundenart.Gruppenphase
                    && Gruppenbezeichnungen.Bestimmen(arten, i) == Gruppenbezeichnung.Nummern)
                    mitNummern.Add($"{vorlage.Name} · {vorlage.Variante} · {runden[i].Name}");
        }

        mitNummern.Should().BeEquivalentTo(
            "FIFA WM · 16 Teams · 1974–1978 · Gruppenphase",
            "FIFA WM · 24 Teams · 1982 · Gruppenphase");
    }
}
