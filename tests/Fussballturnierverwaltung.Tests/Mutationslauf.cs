namespace Fussballturnierverwaltung.Tests;

/// <summary>
/// Erkennt einen Lauf von build/Mutation-Ausfuehren.ps1 (#541). Tests, die unter Strykers Instrumentierung so langsam
/// werden, dass sie die Abdeckungsmessung sprengen, setzen dort mit
/// <c>[Fact(Skip = …, SkipWhen = nameof(Mutationslauf.Aktiv), SkipType = typeof(Mutationslauf))]</c> aus.
/// </summary>
public static class Mutationslauf
{
    public const string UMGEBUNGSVARIABLE = "TURNIERVERWALTUNG_MUTATIONSLAUF";

    /// <summary>Skip-Grund der <c>Explicit</c>-Messwerkzeuge: Stryker führt sie bei der Abdeckungsmessung trotzdem aus, sie
    /// überschreiten den Timeout, werden <c>Dubious</c> und hängen dann an jedem Mutanten (#753, Stryker #3871).</summary>
    public const string MESSWERKZEUG = "Messwerkzeug, im Mutationslauf aus (#753)";

    public static bool Aktiv => Environment.GetEnvironmentVariable(UMGEBUNGSVARIABLE) == "1";
}
