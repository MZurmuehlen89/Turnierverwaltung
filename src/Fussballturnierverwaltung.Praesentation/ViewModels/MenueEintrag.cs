using Fussballturnierverwaltung.Praesentation.Ribbon;
using System.Windows.Input;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Ein Eintrag eines Kontextmenüs (#803): WinUI und Web zeichnen dieselben Einträge. Gesperrte stehen mit
/// Begründung da, wie in der Befehlsleiste; ohne Sperrgrund folgt die Freigabe dem Befehl.</summary>
public sealed record MenueEintrag(string Text, Symbol? Symbol = null, ICommand? Befehl = null, string? SperrGrund = null)
{
    public IReadOnlyList<MenueEintrag> Unterpunkte { get; init; } = [];

    public bool IstTrenner { get; private init; }

    public static MenueEintrag Trenner() => new("") { IstTrenner = true };

    public string Beschriftung => SperrGrund is null ? Text : $"{Text} ({SperrGrund})";
}
