using Fussballturnierverwaltung.Application.Validierung;
using Serilog;

namespace Fussballturnierverwaltung.Praesentation.Helpers;

/// <summary>Der einzige Weg von einer Ausnahme zu einem Text der Oberfläche (#843 K10), in WinUI und Web gleich.
/// <c>FehlertextWaechterTests</c> schlägt an, wenn ein ViewModel den Ausnahmetext selbst liest.</summary>
public static class Fehlertext
{
    /// <summary>Für ein <c>catch</c>, das nicht selbst protokolliert: Ein technischer Fehler geht hier ins Log, sonst
    /// stünde die Ursache nirgends.</summary>
    /// <param name="protokoll">Nur für Tests; sonst Serilogs statischer Logger, je Aufruf geholt (er steht erst nach dem
    /// Host-Aufbau).</param>
    public static string Fuer(Exception ausnahme, ILogger? protokoll = null)
    {
        // Eine Regelmeldung mit innerer Ausnahme verkürzt sie nur: Die Ursache gehört trotzdem ins Log
        if (Nutzermeldung.Aus(ausnahme) is null || ausnahme.InnerException is not null)
            (protokoll ?? Log.ForContext(typeof(Fehlertext))).Error(ausnahme, "Fehler an der Oberfläche");
        return Nutzermeldung.Anzeige(ausnahme);
    }

    /// <summary>Für ein <c>catch</c>, das die Ausnahme schon mit eigenem Zusammenhang protokolliert hat.</summary>
    public static string BereitsProtokolliert(Exception ausnahme) => Nutzermeldung.Anzeige(ausnahme);
}
