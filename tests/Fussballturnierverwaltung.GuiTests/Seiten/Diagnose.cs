namespace Fussballturnierverwaltung.GuiTests.Seiten;

/// <summary>Hilfen für aussagekräftige Meldungen fehlgeschlagener Tests.</summary>
internal static class Diagnose
{
    /// <summary>Scheitert das Lesen, etwa weil die Oberfläche gerade neu aufgebaut wird, steht der Grund im Text – eine
    /// Ausnahme würde die eigentliche Abweichung verdecken (#733, #704, #703).</summary>
    public static string LesenOderGrund(Func<string> lesen)
    {
        try
        {
            return lesen() is { Length: > 0 } text ? text : "keine";
        }
        catch (Exception e)
        {
            return $"nicht lesbar ({e.GetType().Name})";
        }
    }
}
