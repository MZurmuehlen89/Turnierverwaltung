namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Die Testdatenbank der GUI-Tests (Assembly-Fixture, #521): gibt der gemeinsamen Klasse aus
/// <c>Fussballturnierverwaltung.Testdaten</c> (#796) Präfix und Grundverbindung vor und legt den Lauf-Ordner an.
/// <b>Bewusste Ausnahme von „Composition over Inheritance“:</b> Eine xunit-Assembly-Fixture braucht einen
/// parameterlosen Konstruktor, und rund 50 Testklassen bekommen diese Klasse injiziert. Eine Hülle, die alle Methoden
/// weiterleitet, wäre Masse ohne Nutzen, und eine Umbenennung in allen Dateien gehört nicht zu #796.</summary>
public sealed class TestDatenbank : Testdaten.TestDatenbank
{
    public TestDatenbank()
        : base("turnierverwaltung_guitest_", GuiTestUmgebung.Grundverbindung)
    {
        LaufOrdner = Path.Combine(GuiTestUmgebung.ArtefaktOrdner, "laeufe", Name);
        Directory.CreateDirectory(LaufOrdner);
    }

    /// <summary>Ablage dieses Laufs: Datenpfad der App (Einstellungen, Logs) und Belege fehlgeschlagener Tests.</summary>
    public string LaufOrdner { get; }
}
