namespace Fussballturnierverwaltung.Application.Ranglisten;

/// <summary>Wann die Art einer Rangliste noch gewählt werden darf (#729): nur beim Anlegen und solange die Liste leer
/// ist. Nach dem Speichern ist sie fest, auch bei leerer Liste.</summary>
public static class RanglistenArtRegel
{
    public static bool Waehlbar(bool istNeuModus, int anzahlEintraege) => istNeuModus && anzahlEintraege == 0;
}
