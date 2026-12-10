using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Application.Tabelle;
using Fussballturnierverwaltung.Application.Spielplan.Eingaben;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Übergangsregeln der Runden-Seite (#725): hält die Blöcke, lädt und verdrahtet sie und leitet daraus ab, was
/// Formular, Prüfung und Speichern brauchen. Die Rundenliste wird nie gespeichert: das Laden weist eine neue Sammlung zu,
/// deshalb übergibt der Aufrufer sie bei Bedarf.</summary>
public sealed class RundenUebergaenge
{
    private readonly List<UebergangsregelBlock> _bloecke = [];

    public IReadOnlyList<UebergangsregelBlock> Bloecke => _bloecke;

    /// <summary>Ein Block kam hinzu, fiel weg oder wurde geändert – auch ein schon entfernter, dessen Formular noch offen ist.
    /// Leeren, Laden und <see cref="RundeEntfernt"/> melden nichts; was daraus folgt, entscheidet das RundenViewModel.</summary>
    public event Action? Geaendert;

    /// <summary>Hinweis, wenn die ausgehenden Regeln der Runde nicht ihren Ausgang abdecken.</summary>
    public string? Unstimmigkeit(RundeZeile runde) => UebergangsAbdeckung.Unstimmigkeit(
        runde.AusgangsMannschaftsanzahl,
        _bloecke
            .Where(b => b.QuellRunde == runde)
            .Select(b => b.Zeilen.Sum(z => UebergangsAbdeckung.Plaetze(z.PlatzierungVon, z.PlatzierungBis, z.AnzahlBeste)))
            .ToList());

    /// <summary>Ob die Runde Punkte aus einer Quellrunde übernehmen kann (#355 K9) – dieselbe Regel wie der Validator
    /// (<see cref="PunkteuebernahmeVoraussetzung"/>), aber schon im Formular, damit widersprüchliche Angaben gar nicht erst
    /// angeboten werden. Als Quelle zählt hier schon ein Block ohne Zeilen.</summary>
    public bool PunkteuebernahmeMoeglich(RundeZeile? zeile)
    {
        if (zeile is null) return false;

        var quellArten = _bloecke
            .Where(b => b.ZielRunde == zeile && b.QuellRunde is not null && b.QuellRunde != zeile)
            .Select(b => b.QuellRunde!)
            .Distinct()
            .Select(q => q.Rundenart)
            .ToList();
        return PunkteuebernahmeVoraussetzung.Pruefen(zeile.Rundenart, quellArten) is null;
    }

    /// <summary>Hat die Runde eine eingehende Regel? Dann kommt ihr Eingang über Übergangsregeln.</summary>
    public bool HatEingehende(RundeZeile? runde) => _bloecke.Any(b => b.ZielRunde == runde);

    /// <summary>Jede Regelzeile zeigt Gruppen in der Bezeichnung ihrer Quellrunde (#710).</summary>
    public void BezeichnungenNachziehen()
    {
        foreach (var block in _bloecke)
            foreach (var zeile in block.Zeilen)
                zeile.Bezeichnung = block.QuellRunde?.Bezeichnung ?? Gruppenbezeichnung.Buchstaben;
    }

    /// <summary>Baut je Quelle/Ziel-Paar einen Übergangsregel-Block auf; Regeln, deren Runde es nicht (mehr)
    /// gibt, bleiben weg.</summary>
    public void Laden(IEnumerable<Uebergangsregel> alleRegeln, Dictionary<int, RundeZeile> zeileNachId)
    {
        var regelnGueltig = alleRegeln.Where(r => zeileNachId.ContainsKey(r.QuellRundeId) && zeileNachId.ContainsKey(r.ZielRundeId));

        foreach (var gruppe in regelnGueltig.GroupBy(r => (r.QuellRundeId, r.ZielRundeId)))
        {
            var quellZeile = zeileNachId[gruppe.Key.QuellRundeId];
            var zielZeile = zeileNachId[gruppe.Key.ZielRundeId];
            var blockZeilen = gruppe.OrderBy(r => r.GruppeIndex ?? 0).Select(r => new UebergangsregelZeile
            {
                GruppeIndex = r.GruppeIndex,
                PlatzierungVon = r.PlatzierungVon,
                PlatzierungBis = r.PlatzierungBis,
                AnzahlBeste = r.AnzahlBeste
            });
            var block = UebergangsregelBlock.AusBestehendenZeilenErstellen(quellZeile, zielZeile, blockZeilen);
            Verdrahten(block);
            _bloecke.Add(block);
        }
    }

    public void Leeren() => _bloecke.Clear();

    /// <summary>Entfernt die Regeln der Runde, sie wären sonst verwaist.</summary>
    public void RundeEntfernt(RundeZeile entfernt) =>
        _bloecke.RemoveAll(b => b.QuellRunde == entfernt || b.ZielRunde == entfernt);

    public void Hinzufuegen(UebergangsregelBlock block)
    {
        Verdrahten(block);
        _bloecke.Add(block);
        Geaendert?.Invoke();
    }

    public void Entfernen(UebergangsregelBlock block)
    {
        _bloecke.Remove(block);
        Geaendert?.Invoke();
    }

    private void Verdrahten(UebergangsregelBlock block) => block.Geaendert += () => Geaendert?.Invoke();

    /// <summary>Regeln als Eingaben mit 1-basierter Rundenposition, in der Reihenfolge der übergebenen Zeilen.</summary>
    public static List<UebergangsregelPositionsEingabe> RegelEingaben(
        IList<RundeZeile> runden, IEnumerable<(UebergangsregelBlock Block, UebergangsregelZeile Zeile)> regelZeilen) =>
        [.. regelZeilen.Select(x => new UebergangsregelPositionsEingabe(
            runden.IndexOf(x.Block.QuellRunde!) + 1, runden.IndexOf(x.Block.ZielRunde!) + 1,
            x.Zeile.GruppeIndex, x.Zeile.PlatzierungVon, x.Zeile.PlatzierungBis, x.Zeile.AnzahlBeste))];

    /// <summary>Zeilen der Regeln mit Quelle und Ziel – nur sie werden gespeichert und geprüft; ihre Reihenfolge ist die
    /// Unterzeile der Prüffehler (#601).</summary>
    public List<(UebergangsregelBlock Block, UebergangsregelZeile Zeile)> VollstaendigeRegelZeilen() =>
        [.. _bloecke
            .Where(b => b.QuellRunde is not null && b.ZielRunde is not null && b.QuellRunde != b.ZielRunde)
            .SelectMany(b => b.Zeilen.Select(z => (b, z)))];
}
