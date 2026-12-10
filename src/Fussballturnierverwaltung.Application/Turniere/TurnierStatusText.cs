using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Application.Turniere;

/// <summary>Anzeigenamen für <see cref="TurnierStatus"/> (#297, #610): in Application, damit ViewModels ohne
/// WinUi-Converter auskommen.</summary>
public static class TurnierStatusText
{
    public static string StatusAnzeigeName(TurnierStatus s) => s switch
    {
        TurnierStatus.Geplant       => "Geplant",
        TurnierStatus.Auslosung     => "Auslosung",
        TurnierStatus.Laufend       => "Laufend",
        TurnierStatus.Abgeschlossen => "Abgeschlossen",
        TurnierStatus.Abgebrochen   => "Abgebrochen",
        TurnierStatus.Vorlage       => "Vorlage",
        _                           => s.ToString()
    };
}
