using CommunityToolkit.Mvvm.ComponentModel;
using Fussballturnierverwaltung.Application.Auslosungen;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Feste Gruppenköpfe einer Gruppenphase im Rundeneditor (Issue #487): Gruppen der Gastgeber („A, B, D“) und
/// des Titelverteidigers („A“). Eine ungültige Eingabe zeigt sofort den Fehler und wird nicht übernommen.</summary>
public partial class GruppenkoepfeVorgabe : ObservableObject
{
    private bool _ladenAktiv;
    private int? _gruppenAnzahl;
    private Gruppenbezeichnung _bezeichnung = Gruppenbezeichnung.Buchstaben;

    [ObservableProperty] private string _gastgeberText = "";
    [ObservableProperty] private string _titelverteidigerText = "";
    [ObservableProperty] private string? _fehler;

    public IReadOnlyList<int> GastgeberGruppen { get; private set; } = [];
    public int? TitelverteidigerGruppe { get; private set; }

    /// <summary>Der Nutzer hat eine gültige Änderung eingegeben — nicht beim Laden über <see cref="Zeigen"/>.</summary>
    public event Action? Geaendert;

    public void Zeigen(
        IReadOnlyList<int> gastgeberGruppen, int? titelverteidigerGruppe, int? gruppenAnzahl, Gruppenbezeichnung bezeichnung)
    {
        _ladenAktiv = true;
        try
        {
            _gruppenAnzahl       = gruppenAnzahl;
            _bezeichnung         = bezeichnung;
            BeispieleMelden();
            GastgeberText        = Gruppenkoepfe.AlsText(gastgeberGruppen, bezeichnung);
            TitelverteidigerText = titelverteidigerGruppe is { } tv ? GruppenKennung.Kennung(tv, bezeichnung) : "";
            Pruefen();
        }
        finally { _ladenAktiv = false; }
    }

    /// <summary>Eine geänderte Gruppenanzahl kann eine Vorgabe ungültig machen — nur anzeigen, gespeichert prüft
    /// der TurnierValidator.</summary>
    public void GruppenAnzahlSetzen(int? gruppenAnzahl)
    {
        _gruppenAnzahl = gruppenAnzahl;
        Pruefen();
    }

    /// <summary>Die Gruppenbezeichnung der Runde hat sich geändert (#710, z. B. durch eine weitere Gruppenphase): schreibt
    /// den Text aus den letzten gültigen Gruppen um. Gilt nicht als Änderung der Runde.</summary>
    public void BezeichnungSetzen(Gruppenbezeichnung bezeichnung)
    {
        if (bezeichnung == _bezeichnung) return;

        _ladenAktiv = true;
        try
        {
            _bezeichnung         = bezeichnung;
            BeispieleMelden();
            GastgeberText        = Gruppenkoepfe.AlsText(GastgeberGruppen, bezeichnung);
            TitelverteidigerText = TitelverteidigerGruppe is { } tv ? GruppenKennung.Kennung(tv, bezeichnung) : "";
            Pruefen();
        }
        finally { _ladenAktiv = false; }
    }

    /// <summary>Beispieltext für das Eingabefeld, in der Bezeichnung der Runde.</summary>
    public string BeispielGastgeber => _bezeichnung == Gruppenbezeichnung.Nummern ? "z. B. 1 oder 1, 2, 4" : "z. B. A oder A, B, D";

    public string BeispielTitelverteidiger => _bezeichnung == Gruppenbezeichnung.Nummern ? "z. B. 1" : "z. B. A";

    private void BeispieleMelden()
    {
        OnPropertyChanged(nameof(BeispielGastgeber));
        OnPropertyChanged(nameof(BeispielTitelverteidiger));
    }

    partial void OnGastgeberTextChanged(string value)        => Uebernehmen();
    partial void OnTitelverteidigerTextChanged(string value) => Uebernehmen();

    private void Uebernehmen()
    {
        if (_ladenAktiv || !Pruefen()) return;
        Geaendert?.Invoke();
    }

    private bool Pruefen()
    {
        var gastgeber = Gruppenkoepfe.AusText(GastgeberText, _gruppenAnzahl, out var fehler, _bezeichnung);
        var tv        = gastgeber is null ? null : Gruppenkoepfe.AusText(TitelverteidigerText, _gruppenAnzahl, out fehler, _bezeichnung);
        if (tv is { Count: > 1 }) fehler = "Der Titelverteidiger führt nur eine Gruppe an.";
        int? tvGruppe = tv is [var einzige] ? einzige : null;
        if (gastgeber is not null) fehler ??= Gruppenkoepfe.Widerspruch(gastgeber, tvGruppe, _gruppenAnzahl, _bezeichnung);

        Fehler = fehler;
        if (fehler is not null) return false;
        GastgeberGruppen       = gastgeber!;
        TitelverteidigerGruppe = tvGruppe;
        return true;
    }
}
