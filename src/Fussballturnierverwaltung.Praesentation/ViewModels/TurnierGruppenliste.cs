using CommunityToolkit.Mvvm.ComponentModel;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Praesentation.Helpers;
using System.Collections.ObjectModel;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Die gruppierte Turnierliste eines <see cref="TurnierTabKoordinator"/> (#551): sichtbare Zeilen und markierte
/// Zeile. Markiert sein kann auch ein Gruppenkopf; das gezeigte Turnier wechselt nur mit einer Turnierzeile.</summary>
public sealed class TurnierGruppenliste(TurnierTabKoordinator koordinator, TurnierGruppenzustand zustand) : ObservableObject
{
    private bool _abgleichLaeuft;
    private TurnierListenzeile? _markiert;

    public ObservableCollection<TurnierListenzeile> Zeilen { get; } = [];

    public TurnierListenzeile? MarkierteZeile
    {
        get => _markiert;
        set => Markieren(value);
    }

    private bool SucheAktiv => !string.IsNullOrWhiteSpace(koordinator.Suchbegriff);

    /// <summary>Gleicht die Zeilen nach Änderungen an Turnieren, Suche, Ansicht oder Aufklappzustand ab.</summary>
    public void Aktualisieren()
    {
        var bisher = _markiert;
        var soll = TurnierGruppierung.Zeilen(koordinator.InstanzenGefiltert, koordinator.NurVorlagenAnzeigen, SucheAktiv, zustand);
        _abgleichLaeuft = true;
        try
        {
            SammlungsAbgleich.Abgleichen(Zeilen, soll, z => z.Schluessel);
            for (var i = 0; i < soll.Count; i++) Zeilen[i].Uebernehmen(soll[i]);
        }
        finally { _abgleichLaeuft = false; }

        // Ein markierter Gruppenkopf bleibt markiert, solange er zu sehen ist
        MarkierungSetzen(bisher is { IstGruppe: true } && Zeilen.Contains(bisher) ? bisher : ZeileDerAuswahl());
    }

    /// <summary>Markiert das gewählte Turnier, sofern seine Zeile zu sehen ist.</summary>
    public void AuswahlNachfuehren()
    {
        // Während des Abgleichs erst danach: Eine ListView verträgt keine neue Auswahl, solange sich ihre Liste ändert
        if (!_abgleichLaeuft) MarkierungSetzen(ZeileDerAuswahl());
    }

    public void Umschalten(TurnierListenzeile zeile) => Aufklappen(zeile, !zeile.Aufgeklappt);

    public void Aufklappen(TurnierListenzeile zeile, bool offen)
    {
        // Während einer Suche ist alles offen, ein Zuklappen gälte unsichtbar für später
        if (!zeile.IstGruppe || SucheAktiv || zeile.Aufgeklappt == offen) return;
        zustand.Setzen(zeile.Schluessel, offen);
        Aktualisieren();
    }

    /// <summary>Merkt die Gruppen des Turniers als offen; zu sehen erst nach <see cref="Aktualisieren"/>.</summary>
    public void PfadAufklappen(TurnierInstanz turnier)
    {
        foreach (var schluessel in TurnierGruppierung.Pfad(turnier)) zustand.Setzen(schluessel, true);
    }

    private TurnierListenzeile? ZeileDerAuswahl() =>
        koordinator.AusgewaehlteInstanz is { } gewaehlt ? Zeilen.FirstOrDefault(z => z.Turnier?.Id == gewaehlt.Id) : null;

    private void MarkierungSetzen(TurnierListenzeile? zeile)
    {
        _markiert = zeile;
        // Auch unverändert melden: Eine ListView verliert ihre Auswahl beim Verschieben einer Zeile
        OnPropertyChanged(nameof(MarkierteZeile));
    }

    private void Markieren(TurnierListenzeile? zeile)
    {
        if (ReferenceEquals(zeile, _markiert)) return;
        if (zeile is null)
        {
            _markiert = null;
            // Eine ListView leert die Auswahl auch, wenn die Zeile nur zugeklappt ist. Ausgeblendet durch Suche oder
            // Ansicht gilt das Turnier dagegen als abgewählt (#820).
            if (koordinator.AusgewaehlteInstanz is { } gewaehlt && !koordinator.InstanzenGefiltert.Any(t => t.Id == gewaehlt.Id))
                koordinator.AusgewaehlteInstanz = null;
            return;
        }

        MarkierungSetzen(zeile);
        if (zeile.Turnier is { } turnier) koordinator.AusgewaehlteInstanz = turnier;
    }
}
