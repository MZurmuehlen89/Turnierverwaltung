using FluentAssertions;
using Fussballturnierverwaltung.Infrastructure.Seed.Daten;

namespace Fussballturnierverwaltung.Tests.Seed;

/// <summary>Seed-Daten der Ligapyramiden (#393, #575, #580, #582): passen zu den Vereinen und tragen die Landes-Kontingente.</summary>
public class LigapyramidenSeedDatenTests
{
    private static readonly IReadOnlyDictionary<string, int> _landIds =
        LaenderSeedDaten.Erstellen(VerbaendeSeedDaten.Erstellen().Select((v, i) => (v.Kurzname, Id: i + 1))
                .ToDictionary(v => v.Kurzname, v => v.Id))
            .Select((l, i) => (l.FifaCode, Id: i + 100))
            .ToDictionary(l => l.FifaCode, l => l.Id);

    // Land und Name jedes Seed-Vereins.
    private static readonly HashSet<(string Land, string Name)> _vereine =
        VereinsmannschaftenSeedDaten.Erstellen(_landIds)
            .Select(m => (Land: _landIds.Single(l => l.Value == m.LandId).Key, m.Name))
            .ToHashSet();

    // Statische Felder laufen in Textreihenfolge: stand ein Datum hinter `Alle`, blieb es DateOnly.MinValue (in der
    // Datenbank „-infinity“), und die Ranglistenseite scheiterte beim Öffnen am DateTimeOffset.
    [Fact]
    public void JedePyramideHatEinEchtesDatum() =>
        LigapyramidenSeedDaten.Alle.Where(p => p.Datum.Year < 2000).Select(p => p.Name).Should().BeEmpty();

    [Fact]
    public void JedesLandHatHoechstensEinePyramide() =>
        LigapyramidenSeedDaten.Alle.Select(p => p.Land).Should().OnlyHaveUniqueItems();

    // Ein Name, den der Seed nicht kennt, würde still zur Lücke — Tippfehler fallen nur hier auf.
    [Fact]
    public void JederVereinDerPyramidenStehtImSeedSeinesLandesOderEinesGastlands()
    {
        var unbekannt = LigapyramidenSeedDaten.Alle
            .SelectMany(p => p.Abschnitte.SelectMany(a => a.Vereine).OfType<string>().Select(name => (Pyramide: p, Name: name)))
            .Where(v => !v.Pyramide.VereinsLaender.Any(land => _vereine.Contains((land, v.Name))))
            .Select(v => (v.Pyramide.Land, v.Name))
            .ToList();

        unbekannt.Should().BeEmpty();
    }

    // „Platz 1 = Meister“ (#574): jedes Kontingent braucht in seiner Spielklasse einen Verein auf jedem seiner Plätze —
    // und zwar einen des eigenen Landes: Gastvereine (#582) überspringt die Teilnehmerauswahl.
    [Fact]
    public void JedesLandesKontingent_FindetAufJedemSeinerPlaetzeEinenVerein()
    {
        var pyramideJeLand = LigapyramidenSeedDaten.Alle.ToDictionary(p => p.Land);

        var unerfuellt = QuotenSeedDaten.JeVorlage
            .SelectMany(v => v.Value.Laender.Select(k => (Vorlage: $"{v.Key.Name} {v.Key.Variante}", Kontingent: k)))
            .Where(x => !PlaetzeBesetzt(pyramideJeLand.GetValueOrDefault(x.Kontingent.FifaCode), x.Kontingent))
            .Select(x => $"{x.Vorlage}: {x.Kontingent}")
            .ToList();

        unerfuellt.Should().BeEmpty();
    }

    // Pokalsieger (#583): ein Tippfehler im Namen der Pyramide ließe den Eintrag still verfallen, einer im Vereinsnamen
    // ließe die Nachrüstung ihn nicht finden. 26 Pyramiden haben einen (ohne Österreich, Mexiko, Marokko).
    [Fact]
    public void JederPokalsieger_StehtImSeedSeinesLandes()
    {
        var mitPokalsieger = LigapyramidenSeedDaten.Alle.Where(p => p.Pokalsieger is not null).ToList();

        mitPokalsieger.Should().HaveCount(26);
        mitPokalsieger.Where(p => !p.VereinsLaender.Any(land => _vereine.Contains((land, p.Pokalsieger!))))
            .Select(p => (p.Land, p.Pokalsieger)).Should().BeEmpty();
    }

    // Parallele Staffeln einer Klasse zählen ihre Plätze durch, wie in Kontingente.Spielklassen. Ein Pokalsieger-Kontingent
    // braucht den Pokalsieger und „Nachrücken ab“ in der obersten Spielklasse.
    private static bool PlaetzeBesetzt(LigapyramidenSeedDaten.Pyramide? pyramide, QuotenSeedDaten.LandesKontingent kontingent)
    {
        if (pyramide is null) return false;
        if (kontingent.Pokalsieger)
            return pyramide.Pokalsieger is not null
                && kontingent.AbPlatz <= pyramide.Abschnitte.Where(a => a.Spielklasse == 1).Sum(a => a.Vereine.Length);
        var klasse = pyramide.Abschnitte.Where(a => a.Spielklasse == kontingent.Spielklasse).SelectMany(a => a.Vereine).ToList();
        int bis = kontingent.AbPlatz + kontingent.Anzahl - 1;
        return bis <= klasse.Count && klasse.Skip(kontingent.AbPlatz - 1).Take(kontingent.Anzahl)
            .All(v => v is not null && _vereine.Contains((kontingent.FifaCode, v)));
    }
}
