using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Option der „Topfregel“-ComboBox im Rundenformular (#577). Feste Liste (Referenzabgleich der ComboBox).</summary>
public record TopfregelOption(string Anzeige, Topfregel Wert)
{
    public static IReadOnlyList<TopfregelOption> Alle { get; } = (TopfregelOption[])
    [
        new("Nach Rangliste", Topfregel.NachRangliste),
        new("Titelverteidiger + Rangliste", Topfregel.TitelverteidigerUndRangliste),
        new("Titelverteidiger und Meister der Top-Länder", Topfregel.TitelverteidigerUndMeisterTopLaender)
    ];

    /// <summary>Die Option zum Wert; ein unbekannter Wert zeigt „Nach Rangliste“.</summary>
    public static TopfregelOption Fuer(Topfregel wert) => Alle.FirstOrDefault(o => o.Wert == wert) ?? Alle[0];
}

/// <summary>Option der „Länder-Rangliste“-ComboBox (#577), <see cref="Wert"/> = Id der Rangliste oder null. Wie
/// <see cref="StandardRanglisteOption"/> nur über <c>RundenFormularViewModel.LaenderRanglisteOptionFuer</c> beziehen.</summary>
public record LaenderRanglisteOption(string Anzeige, int? Wert);
