namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Anpassungen an einem frisch aus einer Vorlage erstellten Turnier, an der Oberfläche vorbei – zwischen
/// <c>Hauptfenster.TurnierAusVorlageErstellen</c> und <c>TurnierdurchfuehrungOeffnen(name)</c>.</summary>
internal static class TestTurniere
{
    /// <summary>Entfernt Verbands- und Landesquoten des Turniers: Szenarien mit eigener Rangliste losen sonst nicht
    /// aus ihr, weil die Quoten ihre Plätze aus den Ranglisten von Verband und Land füllen (#573).</summary>
    public static Task<int> QuotenEntfernenAsync(TestDatenbank datenbank, string turnier) =>
        datenbank.AusfuehrenAsync(
            """
            DELETE FROM "LandesQuoten" q USING "TurnierInstanzen" t WHERE t."Id" = q."TurnierInstanzId" AND t."Name" = @turnier;
            DELETE FROM "VerbandsQuoten" q USING "TurnierInstanzen" t WHERE t."Id" = q."TurnierInstanzId" AND t."Name" = @turnier;
            """,
            ("@turnier", turnier));

    /// <summary>Entfernt die Standard-Rangliste aller Runden des Turniers: Mit ihr befüllt die App die Töpfe schon beim
    /// Anlegen der Auslosung (#349), eine danach gewählte eigene Rangliste käme nicht mehr zum Zug.</summary>
    public static Task<int> StandardRanglisteEntfernenAsync(TestDatenbank datenbank, string turnier) =>
        datenbank.AusfuehrenAsync(
            """
            UPDATE "TurnierRunden" r SET "StandardRanglisteId" = NULL
            FROM "TurnierInstanzen" t WHERE t."Id" = r."TurnierInstanzId" AND t."Name" = @turnier;
            """,
            ("@turnier", turnier));

    /// <summary>Alle Spiele des Turniers mit Paarung und Ergebnis, Runde für Runde in Spielreihenfolge – eine Zeile je
    /// Spiel, zum Vergleich zweier Turniere (#780, K4). Mannschaften stehen mit ihrer Id, die in allen Turnieren
    /// derselben Datenbank gleich ist.</summary>
    public static Task<IReadOnlyList<string>> SpielstaendeLesenAsync(TestDatenbank datenbank, string turnier) =>
        datenbank.SpalteLesenAsync(
            """
            SELECT r."Name" || ' #' || s."Spielnummer" || ': ' || COALESCE(s."HeimMannschaftId"::text, '?') || '-' || COALESCE(s."AuswaertsMannschaftId"::text, '?')
                || ' ' || COALESCE(e."HeimToreRegulaer"::text || ':' || e."AuswaertsToreRegulaer"::text, 'offen')
                || ' vl ' || COALESCE(e."HeimToreVerlaengerung"::text, '-') || ':' || COALESCE(e."AuswaertsToreVerlaengerung"::text, '-')
                || ' el ' || COALESCE(e."HeimElfmetertore"::text, '-') || ':' || COALESCE(e."AuswaertsElfmetertore"::text, '-')
                || ' sieger ' || COALESCE(e."SiegerMannschaftId"::text, '-')
            FROM "Spiele" s
            JOIN "TurnierRunden" r ON r."Id" = s."TurnierRundeId"
            JOIN "TurnierInstanzen" t ON t."Id" = s."TurnierInstanzId"
            LEFT JOIN "SpielErgebnisse" e ON e."SpielId" = s."Id"
            WHERE t."Name" = @turnier
            ORDER BY r."Reihenfolge", s."Spielnummer"
            """,
            ("@turnier", turnier));
}
