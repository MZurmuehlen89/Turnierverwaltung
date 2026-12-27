using CommunityToolkit.Mvvm.Input;
using Fussballturnierverwaltung.Praesentation.Ribbon;
using System.Windows.Input;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Kontextmenüs an Spielen und Mannschaften (#62, #803): an einer Zeile der Spielliste, an einer Karte des
/// Turnierbaums und an einer Mannschaft. Beide Oberflächen zeichnen nur, was hier entsteht.</summary>
public static class SpielMenue
{
    public const string ALLE_SPIELE_TEXT = "Alle Spiele des Teams anzeigen";
    public const string STATISTIK_TEXT = "Statistik anzeigen";

    private const string GRUND_GEGNER_OFFEN = "Gegner stehen noch nicht fest";
    private const string GRUND_KEIN_ERGEBNIS = "noch kein Ergebnis";

    // ── Spielliste ────────────────────────────────────────────────────────────

    /// <summary>Menü der Spielliste für <paramref name="auswahl"/> (die gewählten Zeilen, darunter die angeklickte
    /// <paramref name="zeile"/>). Die Einträge führen die Befehle des Spielplans aus, die auf der Auswahl arbeiten — sie
    /// werden aktiv, sobald das Formular des Spiels geladen ist. Die Mannschaftseinträge führt
    /// <paramref name="mannschaftsZiel"/> aus.</summary>
    public static IReadOnlyList<MenueEintrag> Zeile(SpielplanViewModel vm, IMannschaftsAnzeige? mannschaftsZiel,
        SpielZeile zeile, IReadOnlyList<SpielZeile> auswahl)
    {
        if (auswahl.Count > 1) return Mehrfach(vm, auswahl);

        string? grundOffen = zeile.IstPlatzhalterSpiel ? GRUND_GEGNER_OFFEN : null;
        string? grundOhneErgebnis = zeile.HatErgebnis ? null : GRUND_KEIN_ERGEBNIS;

        List<MenueEintrag> menue = [];
        if (vm.DarfErgebnisseEintragen)
            menue.Add(new(zeile.HatErgebnis ? "Ergebnis ändern" : "Ergebnis eingeben", Symbol.Bearbeiten,
                new RelayCommand(() => _ = vm.SpielZeigenAsync(zeile.RundeId, zeile.Id)), grundOffen));
        if (vm.DarfSimulieren)
        {
            menue.Add(new("Simulieren", Symbol.Starten, vm.Mengen.SpielSimulierenBefehl,
                grundOffen ?? (zeile.HatErgebnis ? "hat schon ein Ergebnis" : null)));
            menue.Add(new("Ausführlich simulieren …", Symbol.Ausfuehrlich, vm.AusfuehrlichSimulierenBefehl, grundOffen));
        }
        menue.Add(new("Spielverlauf ansehen", Symbol.Verlauf, vm.SpielverlaufAnsehenBefehl, grundOhneErgebnis));
        if (vm.LoeschenBefehl is { } loeschen)
            menue.Add(new("Ergebnis löschen", Symbol.Loeschen, loeschen, grundOhneErgebnis));

        // „Alle Spiele“ in der Mannschaftsansicht nur für den Gegner — die der gewählten Mannschaft stehen schon da.
        int? gezeigt = vm.Mannschaftsfilter.Gewaehlt?.Id;
        menue.AddRange(Mannschaften(mannschaftsZiel,
            (zeile.HeimMannschaftId, zeile.HeimName, zeile.HeimMannschaftId != gezeigt),
            (zeile.AuswaertsMannschaftId, zeile.AuswaertsName, zeile.AuswaertsMannschaftId != gezeigt)));
        return menue;
    }

    private static List<MenueEintrag> Mehrfach(SpielplanViewModel vm, IReadOnlyList<SpielZeile> auswahl)
    {
        int mitErgebnis = auswahl.Count(s => s.HatErgebnis);
        List<MenueEintrag> menue = [];
        if (vm.DarfSimulieren)
            menue.Add(new(vm.AuswahlSimulierenMenuText, Symbol.Starten, vm.Mengen.AuswahlSimulierenBefehl,
                vm.AnzahlMehrfachSimulierbar == 0 ? "keine offenen Spiele" : null));
        if (vm.LoeschenBefehl is { } loeschen)
            menue.Add(new($"Ergebnisse löschen ({mitErgebnis})", Symbol.Loeschen, loeschen,
                mitErgebnis == 0 ? "keine Ergebnisse" : null));
        return menue;
    }

    // ── Turnierbaum ───────────────────────────────────────────────────────────

    /// <summary>Menü einer Turnierbaum-Karte, bei Hin- und Rückspiel mit je einem Untermenü. Ein Freilos hat keins.
    /// <paramref name="spielZiel"/> wird erst beim Ausführen gefragt.</summary>
    public static IReadOnlyList<MenueEintrag> Karte(BracketKnotenAnzeige karte, Func<ISpielAnzeige?> spielZiel,
        IMannschaftsAnzeige? mannschaftsZiel)
    {
        if (karte.SpielId is not { } spielId || karte.TurnierRundeId is null) return [];

        // Noch ohne Ziel (WinUI baut das Menü vor dem Einhängen, dort ist immer der Administrator) gilt: erlaubt
        bool darfSimulieren = spielZiel()?.DarfSimulieren ?? true;
        IReadOnlyList<MenueEintrag> Spiel(int id, bool hatErgebnis) =>
            KartenSpiel(spielZiel, karte, id, hatErgebnis, darfSimulieren);

        List<MenueEintrag> menue = karte.RueckspielId is { } rueckspielId
            ?
            [
                new("Hinspiel") { Unterpunkte = Spiel(spielId, karte.SpielHatErgebnis) },
                new("Rückspiel") { Unterpunkte = Spiel(rueckspielId, karte.RueckspielHatErgebnis) },
            ]
            : [.. Spiel(spielId, karte.SpielHatErgebnis)];

        menue.AddRange(Mannschaften(mannschaftsZiel,
            (karte.HeimMannschaftId, karte.HeimName, true), (karte.AuswaertsMannschaftId, karte.AuswaertsName, true)));
        return menue;
    }

    private static List<MenueEintrag> KartenSpiel(Func<ISpielAnzeige?> ziel, BracketKnotenAnzeige karte, int spielId,
        bool hatErgebnis, bool darfSimulieren)
    {
        int rundeId = karte.TurnierRundeId!.Value;
        List<MenueEintrag> menue =
        [
            new("Im Spielplan zeigen", Symbol.Bearbeiten, new RelayCommand(() => _ = ziel()?.SpielZeigenAsync(rundeId, spielId))),
        ];
        if (darfSimulieren)
            menue.Add(new("Ausführlich simulieren …", Symbol.Ausfuehrlich,
                new RelayCommand(() => ziel()?.SimulationOeffnen(rundeId, spielId, nurAnzeigen: false)),
                karte.IstPlatzhalterSpiel ? GRUND_GEGNER_OFFEN : null));
        menue.Add(new("Spielverlauf ansehen", Symbol.Verlauf,
            new RelayCommand(() => ziel()?.SimulationOeffnen(rundeId, spielId, nurAnzeigen: true)),
            hatErgebnis ? null : GRUND_KEIN_ERGEBNIS));
        return menue;
    }

    // ── Mannschaften ──────────────────────────────────────────────────────────

    /// <summary>Menü an einer Mannschaft außerhalb der Spiellisten und Karten (Tabellen). Mannschaft und Ziel werden
    /// erst beim Ausführen gefragt.</summary>
    public static IReadOnlyList<MenueEintrag> Mannschaft(Func<int?> mannschaftId, Func<IMannschaftsAnzeige?> ziel)
    {
        ICommand Befehl(Action<IMannschaftsAnzeige, int> aktion) => new RelayCommand(() =>
        {
            if (mannschaftId() is { } id && ziel() is { } anzeige) aktion(anzeige, id);
        });

        return
        [
            new(ALLE_SPIELE_TEXT, Symbol.Liste, Befehl((anzeige, id) => _ = anzeige.MannschaftsSpieleAnzeigenAsync(id))),
            new(STATISTIK_TEXT, Symbol.Statistik, Befehl((anzeige, id) => anzeige.MannschaftsStatistikAnzeigen(id))),
        ];
    }

    /// <summary>Trennstrich, dann je feststehender Mannschaft „Alle Spiele von …“ (wo <c>AlleSpiele</c>) und
    /// „Statistik von …“ (#324).</summary>
    private static List<MenueEintrag> Mannschaften(IMannschaftsAnzeige? ziel,
        params (int? Id, string Name, bool AlleSpiele)[] mannschaften)
    {
        List<MenueEintrag> eintraege = [];
        if (ziel is null) return eintraege;

        foreach (var (id, name, alleSpiele) in mannschaften)
        {
            if (id is not { } mannschaftId) continue;
            if (alleSpiele)
                eintraege.Add(new($"Alle Spiele von {name}", Symbol.Liste,
                    new RelayCommand(() => _ = ziel.MannschaftsSpieleAnzeigenAsync(mannschaftId))));
            eintraege.Add(new($"Statistik von {name}", Symbol.Statistik,
                new RelayCommand(() => ziel.MannschaftsStatistikAnzeigen(mannschaftId))));
        }
        if (eintraege.Count > 0) eintraege.Insert(0, MenueEintrag.Trenner());
        return eintraege;
    }
}
