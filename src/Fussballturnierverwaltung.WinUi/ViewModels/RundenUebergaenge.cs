using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Application.Tabelle;
using Fussballturnierverwaltung.Application.Spielplan.Eingaben;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.WinUi.ViewModels;

internal sealed class RundenUebergaenge
{
    private readonly List<UebergangsregelBlock> _alleUebergaenge = [];

    public IReadOnlyList<UebergangsregelBlock> Bloecke => _alleUebergaenge;

    public event Action? Geaendert;

    public string? UnstimmigkeitErmitteln(RundeZeile runde) => UebergangsAbdeckung.Unstimmigkeit(
        runde.AusgangsMannschaftsanzahl,
        _alleUebergaenge
            .Where(b => b.QuellRunde == runde)
            .Select(b => b.Zeilen.Sum(z => UebergangsAbdeckung.Plaetze(z.PlatzierungVon, z.PlatzierungBis, z.AnzahlBeste)))
            .ToList());

    /// <summary>Ob die Runde Punkte aus einer Quellrunde übernehmen kann (#355 K9): sie hat eine Tabelle und wird über
    /// Übergangsregeln aus genau einer Runde mit Tabelle gespeist. Wie der Validator, aber schon im Formular – widersprüchliche
    /// Angaben werden gar nicht erst angeboten.</summary>
    public bool PunkteuebernahmeMoeglich(RundeZeile? zeile)
    {
        if (zeile is null || !TabellenZonen.HatTabelle(zeile.Rundenart)) return false;

        var quellen = _alleUebergaenge
            .Where(b => b.ZielRunde == zeile && b.QuellRunde is not null && b.QuellRunde != zeile)
            .Select(b => b.QuellRunde!)
            .Distinct()
            .ToList();
        return quellen.Count == 1 && TabellenZonen.HatTabelle(quellen[0].Rundenart);
    }

    public bool HatEingehende(RundeZeile? runde) => _alleUebergaenge.Any(b => b.ZielRunde == runde);

    public void BezeichnungenNachziehen()
    {
        foreach (var block in _alleUebergaenge)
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
            VerdrahteBlock(block);
            _alleUebergaenge.Add(block);
        }
    }

    public void Leeren() => _alleUebergaenge.Clear();

    // Regeln, die auf die entfernte Runde verweisen, sind sonst verwaist.
    public void RundeEntfernt(RundeZeile entfernt) =>
        _alleUebergaenge.RemoveAll(b => b.QuellRunde == entfernt || b.ZielRunde == entfernt);

    public void UebergangHinzufuegen(UebergangsregelBlock block)
    {
        VerdrahteBlock(block);
        _alleUebergaenge.Add(block);
        Geaendert?.Invoke();
    }

    public void UebergangEntfernen(UebergangsregelBlock block)
    {
        _alleUebergaenge.Remove(block);
        Geaendert?.Invoke();
    }

    private void VerdrahteBlock(UebergangsregelBlock block)
    {
        block.Geaendert += () => Geaendert?.Invoke();
    }

    public static List<UebergangsregelPositionsEingabe> RegelEingaben(
        IList<RundeZeile> runden, IEnumerable<(UebergangsregelBlock Block, UebergangsregelZeile Zeile)> regelZeilen) =>
        [.. regelZeilen.Select(x => new UebergangsregelPositionsEingabe(
            runden.IndexOf(x.Block.QuellRunde!) + 1, runden.IndexOf(x.Block.ZielRunde!) + 1,
            x.Zeile.GruppeIndex, x.Zeile.PlatzierungVon, x.Zeile.PlatzierungBis, x.Zeile.AnzahlBeste))];

    /// <summary>Zeilen der Regeln mit Quelle und Ziel – nur sie werden gespeichert und geprüft; ihre Reihenfolge ist die
    /// Unterzeile der Prüffehler (#601).</summary>
    public List<(UebergangsregelBlock Block, UebergangsregelZeile Zeile)> VollstaendigeRegelZeilen() =>
        [.. _alleUebergaenge
            .Where(b => b.QuellRunde is not null && b.ZielRunde is not null && b.QuellRunde != b.ZielRunde)
            .SelectMany(b => b.Zeilen.Select(z => (b, z)))];
}
