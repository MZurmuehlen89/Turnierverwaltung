using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Application.Tabelle;

/// <summary>Grenze zwischen <see cref="Platz"/> und dem Platz darunter, um die bei Gleichstand ein
/// Entscheidungsspiel stattfindet (#484).</summary>
public sealed record Platzgrenze(int Platz, Entscheidungsspielregel Regel);

/// <summary>Wofür in einer Runde Entscheidungsspiele stattfinden: die Zonen der Runde, ob sie eine Liga ohne
/// Folgerunde ist (dann ist die Grenze 1|2 die Titelgrenze) und die Regeln je Anlass aus dem Regelset.</summary>
public sealed record Entscheidungsspielrahmen(
    IReadOnlyList<TabellenZone> Zonen, bool LigaOhneUebergang, IReadOnlyList<Entscheidungsspielregel> Regeln)
{
    /// <summary>Die Grenzen einer Tabelle (Liga oder Gruppe) von oben nach unten: wo sich die Zone ändert und das
    /// Regelset für diesen Anlass ein Spiel vorsieht. Zonen „die n besten Dritten“ zählen nicht (K9).</summary>
    public IReadOnlyList<Platzgrenze> Grenzen(int? gruppenNummer, int anzahlPlaetze)
    {
        IReadOnlyList<TabellenZone> zonen = [.. Zonen.Where(z => z.AnzahlBeste is null)];
        var grenzen = new List<Platzgrenze>();
        for (int platz = 1; platz < anzahlPlaetze; platz++)
        {
            var oben = TabellenZonen.ZoneFuer(zonen, gruppenNummer, platz);
            var unten = TabellenZonen.ZoneFuer(zonen, gruppenNummer, platz + 1);
            if (Anlass(platz, oben, unten) is { } anlass && Regeln.FirstOrDefault(r => r.Anlass == anlass) is { } regel)
                grenzen.Add(new Platzgrenze(platz, regel));
        }
        return grenzen;
    }

    private EntscheidungsspielAnlass? Anlass(int platz, TabellenZone? oben, TabellenZone? unten)
    {
        if (LigaOhneUebergang && platz == 1) return EntscheidungsspielAnlass.Titel;
        if (oben?.ZielRundeId == unten?.ZielRundeId && oben?.Bezeichnung == unten?.Bezeichnung) return null;
        return IstAbstiegszone(oben) || IstAbstiegszone(unten)
            ? EntscheidungsspielAnlass.Abstieg
            : EntscheidungsspielAnlass.Qualifikation;
    }

    private static bool IstAbstiegszone(TabellenZone? zone) =>
        zone?.BereichArt is TabellenBereichArt.Abstieg or TabellenBereichArt.Relegation;
}
