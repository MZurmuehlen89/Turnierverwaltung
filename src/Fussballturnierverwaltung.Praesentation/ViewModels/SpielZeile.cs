using CommunityToolkit.Mvvm.ComponentModel;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Application.Konflikte;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

// ── Hilfsklasse — 1:1 aus Wpf/ViewModels/SpielplanViewModel.cs portiert ──────────────────────────

public partial class SpielZeile : ObservableObject
{
    public int Id { get; init; }
    public int Spielnummer { get; init; }
    public int? Spieltag { get; init; }
    public string? KoLabel { get; init; }
    /// <summary>Obere Seite der Platzgrenze eines Entscheidungsspiels (#484); <c>null</c> bei regulären Spielen.</summary>
    public int? EntscheidetPlatz { get; init; }
    public bool NeutralerPlatz { get; init; }
    public bool IstEntscheidungsspiel => EntscheidetPlatz is not null;
    /// <summary>Schlüssel der Spieltag-Auswahl: Entscheidungsspiele haben keinen Spieltag und stehen dort als eigener
    /// Eintrag hinter dem letzten (#484).</summary>
    public int? SpieltagSchluessel => IstEntscheidungsspiel ? SpieltagOption.ENTSCHEIDUNGSSPIELE : Spieltag;
    public string SpieltagAnzeige => KoLabel ?? (Spieltag.HasValue ? $"ST {Spieltag}" : "-");
    public string HeimName { get; init; } = "";
    public string AuswaertsName { get; init; } = "";
    public byte[]? HeimWappen { get; init; }
    public byte[]? AuswaertsWappen { get; init; }
    public SpielStatus Status { get; init; }
    public string StatusAnzeige => Status switch
    {
        SpielStatus.Geplant => "Geplant",
        SpielStatus.Laufend => "Läuft",
        SpielStatus.Abgeschlossen => "Fertig",
        SpielStatus.Verschoben => "Verschoben",
        SpielStatus.Abgebrochen => "Abgebrochen",
        _ => Status.ToString()
    };
    public bool HatErgebnis { get; init; }
    /// <summary>Womit die Zeile gefüllt wurde; Aktionen auf dem einen Spiel prüfen dagegen (#656).</summary>
    public Spielstand? Stand { get; init; }
    public string ErgebnisText { get; init; } = "-:-";
    public string ErgebnisDetail { get; init; } = "";
    /// <summary>Gesamtergebnis-Zeile unter einem K.-o.-Rückspiel (Issue #340), z.B. "Gesamt 3:3 · i.E. 2:4".</summary>
    public string GesamtText { get; init; } = "";
    public bool HatGesamtText => !string.IsNullOrEmpty(GesamtText);
    public bool IstRueckspiel { get; init; }
    public int? HinspielId { get; init; }
    public bool IstPlatzhalterSpiel { get; init; }
    public bool HeimIstVorschau { get; init; }
    public bool AuswaertsIstVorschau { get; init; }
    public int? GruppeNummer { get; init; }
    /// <summary>Wie die Gruppen der Runde heißen (#710) – setzt <see cref="SpielZeilenMapper"/>.</summary>
    public Gruppenbezeichnung Gruppenart { get; init; }

    // ── Mannschaftsansicht (#479): Spiele einer Mannschaft über alle Runden ──────────────────────
    public int RundeId { get; init; }
    public int? HeimMannschaftId { get; init; }
    public int? AuswaertsMannschaftId { get; init; }
    /// <summary>Runde samt Gruppe, z.B. „Gruppenphase · Gr.A“ — nur in der Mannschaftsansicht gesetzt.</summary>
    public string RundeAnzeige { get; init; } = "";
    /// <summary>Eine noch offene Seite (Platzhalter) wird blasser gezeigt.</summary>
    public double HeimDeckkraft => HeimMannschaftId is null ? 0.6 : 1.0;
    public double AuswaertsDeckkraft => AuswaertsMannschaftId is null ? 0.6 : 1.0;
    public string MannschaftsStatusAnzeige => IstPlatzhalterSpiel ? "Gegner offen" : StatusAnzeige;
    /// <summary>Erste Zeile einer Hin-/Rückspiel-Paarung nach der ersten (Issue #340) — bekommt Abstand nach oben,
    /// damit Paarungen wie in der kicker-Paarungsansicht als Block erkennbar sind.</summary>
    public bool IstPaarungsStart { get; init; }
    public string GruppeAnzeige => GruppeNummer.HasValue ? $"Gr.{GruppenKennung.Kennung(GruppeNummer.Value, Gruppenart)}" : "";

    /// <summary>Zwischenüberschrift über der ersten Zeile einer Gruppe in der Spieltag-Ansicht der Gruppenphase
    /// (Issue #363) — hängt von der gerade angezeigten Auswahl ab, deshalb veränderlich statt init.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HatGruppenKopf))]
    private string? _gruppenKopf;

    public bool HatGruppenKopf => GruppenKopf is not null;
}
