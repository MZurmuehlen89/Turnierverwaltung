namespace Fussballturnierverwaltung.Testdaten;

/// <summary>Ranglisten, die ein Test an der Oberfläche vorbei anlegt, wenn er Teams und Reihenfolge selbst festlegen
/// will statt sich auf die Ranglisten des Seeds (FIFA-Weltrangliste, Klub-Koeffizient, Ligapyramiden) zu stützen. Gemeinsam
/// für FlaUI- und Playwright-Tests (#798); <c>praefix</c> macht die Herkunft im Namen sichtbar („GuiTest“, „WebTest“).</summary>
public static class TestRanglisten
{
    // Werte von Domain.Enums.Mannschaftsart; das Testprojekt referenziert die Domain nicht
    private const int VEREIN = 0;
    private const int NATIONALMANNSCHAFT = 1;

    /// <summary>Legt eine Rangliste mit <paramref name="nationen"/> in dieser Reihenfolge unter eindeutigem Namen an
    /// und liefert ihren Namen.</summary>
    public static Task<string> NationenAnlegenAsync(TestDatenbank datenbank, IReadOnlyList<string> nationen, string praefix = "GuiTest") =>
        AnlegenAsync(datenbank, praefix, "Nationen", nationen, NATIONALMANNSCHAFT);

    /// <summary>Legt eine Länder-Rangliste (Art 1, #729) mit <paramref name="laender"/> in dieser Reihenfolge an, Punkte
    /// absteigend mit drei Nachkommastellen, und liefert ihren Namen.</summary>
    public static async Task<string> LaenderAnlegenAsync(TestDatenbank datenbank, IReadOnlyList<string> laender, string praefix = "GuiTest")
    {
        string name = $"{praefix} Länder {Guid.NewGuid().ToString("N")[..8]}";
        int id = await datenbank.WertLesenAsync<int>(
            "INSERT INTO \"Ranglisten\" (\"Name\", \"Datum\", \"Quelle\", \"Art\") VALUES (@name, '2026-01-01', 'Test', 1) RETURNING \"Id\"",
            ("@name", name));
        for (int rang = 1; rang <= laender.Count; rang++)
        {
            int eingefuegt = await datenbank.AusfuehrenAsync(
                """
                INSERT INTO "LandRanglistenEintraege" ("RanglisteId", "LandId", "Rang", "Punkte")
                SELECT @id, "Id", @rang, @punkte FROM "Laender" WHERE "Name" = @land
                """,
                ("@id", id), ("@rang", rang), ("@punkte", 100m - rang + 0.125m), ("@land", laender[rang - 1]));
            Genau1(eingefuegt, laender[rang - 1]);
        }
        return name;
    }

    /// <summary>Legt eine Rangliste aus Vereinen an: je Land die ersten <c>Anzahl</c> Vereine des Seeds, die Länder
    /// reihum (1. aus Land 1, 1. aus Land 2 …, dann die 2. aus jedem Land). Liefert den Namen und die Vereine in
    /// Ranglistenreihenfolge mit ihrem Land.</summary>
    public static async Task<(string Name, IReadOnlyList<(string Verein, string Land)> Eintraege)> VereineAnlegenAsync(
        TestDatenbank datenbank, IReadOnlyList<(string Land, int Anzahl)> laender, string praefix = "GuiTest")
    {
        var jeLand = new List<IReadOnlyList<string>>();
        foreach (var (land, anzahl) in laender)
        {
            var vereine = await datenbank.SpalteLesenAsync(
                """
                SELECT m."Name" FROM "Mannschaften" m JOIN "Laender" l ON l."Id" = m."LandId"
                WHERE l."Name" = @land AND m."Mannschaftsart" = @art ORDER BY m."Id" LIMIT @anzahl
                """,
                ("@anzahl", anzahl), ("@land", land), ("@art", VEREIN));
            if (vereine.Count != anzahl) throw new InvalidOperationException($"Der Seed hat nicht {anzahl} Vereine aus {land}, sondern {vereine.Count}.");
            jeLand.Add(vereine);
        }

        var eintraege = Reihum(jeLand, laender);
        string name = await AnlegenAsync(datenbank, praefix, "Vereine", [.. eintraege.Select(e => e.Verein)], VEREIN);
        return (name, eintraege);
    }

    private static List<(string Verein, string Land)> Reihum(
        List<IReadOnlyList<string>> jeLand, IReadOnlyList<(string Land, int Anzahl)> laender)
    {
        var eintraege = new List<(string Verein, string Land)>();
        for (int stelle = 0; stelle < laender.Max(l => l.Anzahl); stelle++)
            for (int land = 0; land < laender.Count; land++)
                if (stelle < jeLand[land].Count)
                    eintraege.Add((jeLand[land][stelle], laender[land].Land));
        return eintraege;
    }

    private static async Task<string> AnlegenAsync(
        TestDatenbank datenbank, string praefix, string art, IReadOnlyList<string> mannschaften, int mannschaftsart)
    {
        string name = $"{praefix} {art} {Guid.NewGuid().ToString("N")[..8]}";
        int id = await datenbank.WertLesenAsync<int>(
            "INSERT INTO \"Ranglisten\" (\"Name\", \"Datum\", \"Quelle\") VALUES (@name, '2026-01-01', 'Test') RETURNING \"Id\"",
            ("@name", name));
        for (int rang = 1; rang <= mannschaften.Count; rang++)
        {
            int eingefuegt = await datenbank.AusfuehrenAsync(
                """
                INSERT INTO "RanglistenEintraege" ("RanglisteId", "MannschaftId", "Rang", "Punkte")
                SELECT @id, "Id", @rang, 0 FROM "Mannschaften" WHERE "Name" = @mannschaft AND "Mannschaftsart" = @art
                """,
                ("@id", id), ("@rang", rang), ("@mannschaft", mannschaften[rang - 1]), ("@art", mannschaftsart));
            Genau1(eingefuegt, mannschaften[rang - 1]);
        }
        return name;
    }

    private static void Genau1(int eingefuegt, string name)
    {
        if (eingefuegt != 1) throw new InvalidOperationException($"'{name}' gibt es im Seed nicht genau einmal.");
    }
}
