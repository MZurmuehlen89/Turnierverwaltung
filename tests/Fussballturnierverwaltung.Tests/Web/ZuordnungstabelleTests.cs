using System.Reflection;
using System.Text.RegularExpressions;
using FluentAssertions;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>Die Zuordnungstabelle FlaUI-Szenario → Web (E3, #796 K6) stimmt mit den Dateien überein:
/// <c>tests/Fussballturnierverwaltung.WebTests/ZUORDNUNG.md</c> führt jede FlaUI-Testklasse (<c>*Tests.cs</c> unter
/// <c>tests/Fussballturnierverwaltung.GuiTests</c>) genau einmal, jede Zeile zeigt auf eine vorhandene Klasse, ein genanntes
/// Web-Gegenstück ist eine vorhandene Testklasse, und jede Zeile hat eine gültige Art und eine Begründung. So bleibt die
/// Tabelle richtig, wenn ein GUI-Test dazukommt oder wegfällt.</summary>
public sealed partial class ZuordnungstabelleTests
{
    private static readonly string _repoWurzel =
        typeof(ZuordnungstabelleTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(a => a.Key == "RepoWurzel").Value!;

    [Fact]
    public void TabelleStimmtMitDenFlaUiKlassenUndDenTestklassenUeberein()
    {
        var markdown = File.ReadAllText(Path.Combine(_repoWurzel, "tests", "Fussballturnierverwaltung.WebTests", "ZUORDNUNG.md"));

        Zuordnung.Pruefen(markdown, KlassenUnter("Fussballturnierverwaltung.GuiTests", nurTests: true),
            KlassenUnter("Fussballturnierverwaltung.WebTests").Union(KlassenUnter("Fussballturnierverwaltung.Tests")).ToHashSet())
            .Should().BeEmpty();
    }

    [Fact]
    public void FehlendeZeile_WirdGemeldet()
    {
        var markdown = Tabelle(("A", "—", "Bereich #797", "x"));

        Zuordnung.Pruefen(markdown, Menge("A", "B"), Menge()).Should().ContainSingle().Which.Should().Contain("B").And.Contain("fehlt");
    }

    [Fact]
    public void ZeileFuerNichtVorhandeneFlaUiKlasse_WirdGemeldet()
    {
        var markdown = Tabelle(("A", "—", "Bereich #797", "x"), ("Weg", "—", "Bereich #797", "x"));

        Zuordnung.Pruefen(markdown, Menge("A"), Menge()).Should().ContainSingle().Which.Should().Contain("Weg").And.Contain("keine FlaUI-Klasse");
    }

    [Fact]
    public void DoppelteZeile_WirdGemeldet()
    {
        var markdown = Tabelle(("A", "—", "Bereich #797", "x"), ("A", "—", "Bereich #797", "x"));

        Zuordnung.Pruefen(markdown, Menge("A"), Menge()).Should().ContainSingle().Which.Should().Contain("doppelt");
    }

    [Theory]
    [InlineData("`Fehlt`", "Playwright")]
    [InlineData("—", "Playwright")]
    [InlineData("`Fehlt.Methode`", "Unit")]
    public void WebGegenstueckOhneVorhandeneTestklasse_WirdGemeldet(string gegenstueck, string art)
    {
        var markdown = Tabelle(("A", gegenstueck, art, "x"));

        Zuordnung.Pruefen(markdown, Menge("A"), Menge("Vorhanden")).Should().ContainSingle().Which.Should().Contain("Web-Gegenstück");
    }

    [Fact]
    public void WebGegenstueckMitMethode_WirdAnDerKlasseGeprueft()
    {
        var markdown = Tabelle(("A", "`Vorhanden.Methode`", "Playwright", "x"));

        Zuordnung.Pruefen(markdown, Menge("A"), Menge("Vorhanden")).Should().BeEmpty();
    }

    [Theory]
    [InlineData("Unbekannt")]
    [InlineData("Bereich")]
    [InlineData("Bereich #")]
    public void UngueltigeArt_WirdGemeldet(string art)
    {
        var markdown = Tabelle(("A", "—", art, "x"));

        Zuordnung.Pruefen(markdown, Menge("A"), Menge()).Should().ContainSingle().Which.Should().Contain("Art");
    }

    [Theory]
    [InlineData("WinUI-only")]
    [InlineData("Lücke")]
    [InlineData("Bereich #797")]
    public void FehlendeBegruendung_WirdGemeldet(string art)
    {
        var markdown = Tabelle(("A", "—", art, ""));

        Zuordnung.Pruefen(markdown, Menge("A"), Menge()).Should().ContainSingle().Which.Should().Contain("Begründung");
    }

    [Fact]
    public void OhneAbschnittMitDerTabelle_WirdGemeldet()
    {
        Zuordnung.Pruefen("# Nichts", Menge("A"), Menge()).Should().Contain(f => f.Contains("Abschnitt"));
    }

    // ── Hilfen ─────────────────────────────────────────────

    private static HashSet<string> Menge(params string[] namen) => [.. namen];

    private static string Tabelle(params (string Klasse, string Gegenstueck, string Art, string Begruendung)[] zeilen) =>
        "## FlaUI-Klassen\n\n| FlaUI-Klasse | Web-Gegenstück | Art | Begründung |\n|---|---|---|---|\n"
        + string.Concat(zeilen.Select(z => $"| `{z.Klasse}` | {z.Gegenstueck} | {z.Art} | {z.Begruendung} |\n"))
        + "\n## Weiteres\n";

    /// <summary>Namen der <c>.cs</c>-Dateien (ohne Endung) unter einem Testprojekt, ohne <c>obj</c> und <c>bin</c>;
    /// mit <paramref name="nurTests"/> nur die <c>*Tests.cs</c>.</summary>
    private static HashSet<string> KlassenUnter(string projekt, bool nurTests = false) =>
        Directory.EnumerateFiles(Path.Combine(_repoWurzel, "tests", projekt), nurTests ? "*Tests.cs" : "*.cs", SearchOption.AllDirectories)
            .Where(pfad => !pfad.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                           && !pfad.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .Select(pfad => Path.GetFileNameWithoutExtension(pfad))
            .ToHashSet();

    /// <summary>Liest und prüft die Tabelle; liefert eine Meldung je Verstoß.</summary>
    private static partial class Zuordnung
    {
        private static readonly string[] _festeArten = ["Playwright", "Unit", "WinUI-only", "Lücke"];

        public static IReadOnlyList<string> Pruefen(string markdown, ISet<string> flaUiKlassen, ISet<string> testklassen)
        {
            var fehler = new List<string>();
            var zeilen = Tabellenzeilen(markdown).ToList();
            if (zeilen.Count == 0) return ["Im Abschnitt „FlaUI-Klassen“ steht keine Tabelle (Abschnitt fehlt oder ist leer)."];

            var gesehen = new HashSet<string>();
            foreach (var z in zeilen)
            {
                if (!gesehen.Add(z.Klasse)) fehler.Add($"{z.Klasse}: Zeile doppelt.");
                if (!flaUiKlassen.Contains(z.Klasse)) fehler.Add($"{z.Klasse}: Zeile zeigt auf keine FlaUI-Klasse.");
                fehler.AddRange(ZeileEinzelnPruefen(z, testklassen));
            }
            fehler.AddRange(flaUiKlassen.Except(gesehen).Order().Select(k => $"{k}: Zeile fehlt in der Zuordnungstabelle."));
            return fehler;
        }

        private static IEnumerable<string> ZeileEinzelnPruefen(Zeile z, ISet<string> testklassen)
        {
            var istPlaywrightOderUnit = z.Art is "Playwright" or "Unit";
            if (!_festeArten.Contains(z.Art) && !BereichsNummer().IsMatch(z.Art))
                yield return $"{z.Klasse}: Art „{z.Art}“ ist ungültig (Playwright, Unit, Bereich #nnn, WinUI-only oder Lücke).";
            if (istPlaywrightOderUnit && !testklassen.Contains(KlasseAus(z.Gegenstueck)))
                yield return $"{z.Klasse}: Web-Gegenstück „{z.Gegenstueck}“ ist keine vorhandene Testklasse.";
            if (string.IsNullOrWhiteSpace(z.Begruendung))
                yield return $"{z.Klasse}: Begründung fehlt.";
        }

        /// <summary><c>`Klasse.Methode`</c> → <c>Klasse</c>.</summary>
        private static string KlasseAus(string gegenstueck) =>
            gegenstueck.Trim().Trim('`').Split('.')[0];

        private static IEnumerable<Zeile> Tabellenzeilen(string markdown)
        {
            var imAbschnitt = false;
            foreach (var zeile in markdown.ReplaceLineEndings("\n").Split('\n'))
            {
                if (zeile.StartsWith("## ", StringComparison.Ordinal)) imAbschnitt = zeile.Trim() == "## FlaUI-Klassen";
                if (!imAbschnitt || !zeile.StartsWith("| `", StringComparison.Ordinal)) continue;

                var zellen = zeile.Trim().Trim('|').Split('|').Select(z => z.Trim()).ToArray();
                if (zellen.Length >= 4) yield return new Zeile(zellen[0].Trim('`'), zellen[1], zellen[2], zellen[3]);
            }
        }

        [GeneratedRegex(@"^Bereich #\d+$")]
        private static partial Regex BereichsNummer();

        private sealed record Zeile(string Klasse, string Gegenstueck, string Art, string Begruendung);
    }
}
