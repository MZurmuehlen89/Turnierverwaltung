namespace Fussballturnierverwaltung.Domain.Enums;

/// <summary>Wer beim automatischen Befüllen der Lostöpfe einer Runde vorab in Topf 1 kommt (#577). Die Regel hängt am
/// Format, nicht am Datum: alte Formate lassen sich mit modernen Ranglisten mischen. Gastgeber mit fester Gruppe
/// (#487) kommen immer vorab in Topf 1. Ohne Standard-Rangliste der Runde gilt immer <see cref="NachRangliste"/>.</summary>
public enum Topfregel
{
    /// <summary>Alle Teams nach ihrem Platz in der Standard-Rangliste.</summary>
    NachRangliste = 0,
    /// <summary>Die Titelverteidiger vorab in Topf 1, der Rest nach Rangliste (CL-Ligaphase ab 2024/25, #349).</summary>
    TitelverteidigerUndRangliste = 1,
    /// <summary>Die Titelverteidiger und die Meister der bestplatzierten Länder vorab in Topf 1 (CL 2015/16–2023/24).</summary>
    TitelverteidigerUndMeisterTopLaender = 2
}
