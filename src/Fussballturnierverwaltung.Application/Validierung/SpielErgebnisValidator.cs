using Fussballturnierverwaltung.Application.Abstraktionen;
using Fussballturnierverwaltung.Application.Spiele.Eingaben;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Application.Validierung;

public class SpielErgebnisValidator
{
    public ValidationErgebnis Validieren(SpielErgebnisEingabe eingabe)
    {
        string[] fehler =
        [
            .. RegulaereTorePruefen(eingabe),
            .. TorObergrenzePruefen(eingabe),
            .. HalbzeitstandPruefen(eingabe),
            .. VerlaengerungPruefen(eingabe),
            .. ElfmeterschiessenPruefen(eingabe),
            .. LosPruefen(eingabe),
            .. WiederholungsspielPruefen(eingabe),
            .. SiegerBeteiligtPruefen(eingabe),
            .. KoHinspielPruefen(eingabe),
            .. SiegerErforderlichPruefen(eingabe),
            .. SiegerZumTorverhaeltnisPruefen(eingabe),
        ];

        return fehler.Length == 0 ? ValidationErgebnis.Ok() : ValidationErgebnis.MitFehlern(fehler);
    }

    private static IEnumerable<string> RegulaereTorePruefen(SpielErgebnisEingabe eingabe)
    {
        if (eingabe.HeimToreRegulaer < 0 || eingabe.AuswaertsToreRegulaer < 0)
            yield return "Tore der regulären Spielzeit dürfen nicht negativ sein.";
    }

    /// <summary>#862: Geprüft wird der Stand, wie er im Formular steht – nach Verlängerung also einschließlich der
    /// regulären Tore. Gerechnet in <c>long</c>, damit die Summe nicht überläuft.</summary>
    private static IEnumerable<string> TorObergrenzePruefen(SpielErgebnisEingabe eingabe)
    {
        var w = eingabe.Wiederholung;
        long[] staende =
        [
            eingabe.HeimToreRegulaer, eingabe.AuswaertsToreRegulaer,
            (long)eingabe.HeimToreRegulaer + (eingabe.HeimToreVerlaengerung ?? 0),
            (long)eingabe.AuswaertsToreRegulaer + (eingabe.AuswaertsToreVerlaengerung ?? 0),
            eingabe.HeimElfmetertore ?? 0, eingabe.AuswaertsElfmetertore ?? 0,
            w?.HeimTore ?? 0, w?.AuswaertsTore ?? 0,
            (long)(w?.HeimTore ?? 0) + (w?.HeimToreVerlaengerung ?? 0),
            (long)(w?.AuswaertsTore ?? 0) + (w?.AuswaertsToreVerlaengerung ?? 0),
        ];

        if (staende.Any(t => t > Obergrenzen.TORE))
            yield return Obergrenzen.ToreMeldung;
    }

    /// <summary>Der Halbzeitstand ist optional (Issue #104), wenn angegeben aber nur für beide Seiten zusammen und
    /// höchstens so hoch wie der Stand nach der regulären Spielzeit.</summary>
    private static IEnumerable<string> HalbzeitstandPruefen(SpielErgebnisEingabe eingabe)
    {
        if (eingabe.HalbzeitHeimTore.HasValue != eingabe.HalbzeitAuswaertsTore.HasValue)
        {
            yield return "Der Halbzeitstand muss für beide Mannschaften zusammen angegeben werden.";
            yield break;
        }

        if (eingabe.HalbzeitHeimTore is not { } heim || eingabe.HalbzeitAuswaertsTore is not { } auswaerts)
            yield break;

        if (heim < 0 || auswaerts < 0)
            yield return "Der Halbzeitstand darf nicht negativ sein.";
        else if (heim > eingabe.HeimToreRegulaer || auswaerts > eingabe.AuswaertsToreRegulaer)
            yield return "Der Halbzeitstand darf den Stand der regulären Spielzeit nicht überschreiten.";
    }

    /// <summary>Verlängerungstore nur bei Verlängerung/Golden/Silver Goal — ein Elfmeterschießen kann direkt auf
    /// die reguläre Spielzeit folgen.</summary>
    private static IEnumerable<string> VerlaengerungPruefen(SpielErgebnisEingabe eingabe)
    {
        if (eingabe.EntscheidungArt is not
            (EntscheidungArt.Verlaengerung or EntscheidungArt.GoldenGoal or EntscheidungArt.SilverGoal))
            yield break;

        if (eingabe.HeimToreVerlaengerung is not { } heim || eingabe.AuswaertsToreVerlaengerung is not { } auswaerts)
            yield return "Bei Verlängerung müssen Verlängerungstore für beide Mannschaften angegeben werden.";
        else if (heim < 0 || auswaerts < 0)
            yield return "Verlängerungstore dürfen nicht negativ sein.";
        else if (heim == auswaerts && !eingabe.RemisNachVerlaengerungErlaubt)
            yield return "Die Verlängerung endete torgleich – das Spiel braucht noch eine Entscheidung (Elfmeterschießen oder Los).";
        else if (eingabe.EntscheidungArt == EntscheidungArt.GoldenGoal && heim + auswaerts > 1)
            yield return "Beim Golden Goal endet die Verlängerung mit dem ersten Tor – in ihr fällt genau ein Tor.";
    }

    /// <summary>#547: Das Wiederholungsspiel gibt es nur vor einem Wiederholungsspiel-Ausgang oder vor Los/Münze (dann
    /// torgleich); bei „Wiederholungsspiel“ als Entscheidung braucht es einen Sieger durch die Tore.</summary>
    private static IEnumerable<string> WiederholungsspielPruefen(SpielErgebnisEingabe eingabe)
    {
        var art = eingabe.EntscheidungArt;
        var w = eingabe.Wiederholung;
        if (w is null)
        {
            if (art == EntscheidungArt.Wiederholungsspiel)
                yield return "Beim Wiederholungsspiel müssen die Tore des Wiederholungsspiels angegeben werden.";
            yield break;
        }

        if (art is not (EntscheidungArt.Wiederholungsspiel or EntscheidungArt.Losentscheid or EntscheidungArt.Muenzwurf))
        {
            yield return "Tore eines Wiederholungsspiels gibt es nur, wenn es die Entscheidung bringt oder danach gelost wird.";
            yield break;
        }

        if (w.HeimTore < 0 || w.AuswaertsTore < 0 || w.HeimToreVerlaengerung < 0 || w.AuswaertsToreVerlaengerung < 0)
            yield return "Tore des Wiederholungsspiels dürfen nicht negativ sein.";
        if (w.HeimToreVerlaengerung.HasValue != w.AuswaertsToreVerlaengerung.HasValue)
            yield return "Die Verlängerung des Wiederholungsspiels muss für beide Mannschaften zusammen angegeben werden.";

        bool torgleich = w.HeimGesamt == w.AuswaertsGesamt;
        if (art == EntscheidungArt.Wiederholungsspiel && torgleich)
            yield return "Das Wiederholungsspiel endete torgleich – das Spiel braucht noch eine Entscheidung (z. B. Los).";
        else if (art != EntscheidungArt.Wiederholungsspiel && !torgleich)
            yield return "Das Wiederholungsspiel hat einen Sieger – ein Los ist dann nicht nötig.";
    }

    /// <summary>#391: Bei Los oder Münze geben die Tore den Sieger nicht her – er muss angegeben sein.</summary>
    private static IEnumerable<string> LosPruefen(SpielErgebnisEingabe eingabe)
    {
        if (eingabe.EntscheidungArt is EntscheidungArt.Losentscheid or EntscheidungArt.Muenzwurf
            && eingabe.SiegerMannschaftId is null)
            yield return "Beim Losentscheid muss feststehen, auf wen das Los fiel.";
    }

    private static IEnumerable<string> ElfmeterschiessenPruefen(SpielErgebnisEingabe eingabe)
    {
        if (eingabe.EntscheidungArt != EntscheidungArt.Elfmeterschiessen)
            yield break;

        if (eingabe.HeimElfmetertore is not { } heim || eingabe.AuswaertsElfmetertore is not { } auswaerts)
        {
            yield return "Bei Elfmeterschießen müssen die Elfmetertore für beide Mannschaften angegeben werden.";
            yield break;
        }

        if (heim < 0 || auswaerts < 0)
            yield return "Elfmetertore dürfen nicht negativ sein.";

        if (heim == auswaerts)
            yield return "Beim Elfmeterschießen muss es einen klaren Sieger geben – Gleichstand ist nicht möglich.";
    }

    private static IEnumerable<string> SiegerBeteiligtPruefen(SpielErgebnisEingabe eingabe)
    {
        if (eingabe.SiegerMannschaftId is { } sieger &&
            sieger != eingabe.HeimMannschaftId && sieger != eingabe.AuswaertsMannschaftId)
            yield return "Der Sieger muss eine der beiden beteiligten Mannschaften sein.";
    }

    /// <summary>Issue #346: ein Hinspiel entscheidet für sich allein nichts — Verlängerung/Elfmeterschießen
    /// gibt es erst im Rückspiel, abhängig vom Gesamtergebnis beider Spiele.</summary>
    private static IEnumerable<string> KoHinspielPruefen(SpielErgebnisEingabe eingabe)
    {
        if (eingabe.IstHinspiel && eingabe.EntscheidungArt != EntscheidungArt.RegulaereSpielzeit)
            yield return "Im Hinspiel gibt es keine Verlängerung und kein Elfmeterschießen – die Entscheidung fällt erst im Rückspiel.";
    }

    /// <summary>#624: Ein K.-o.-Einzel- oder -Rückspiel (und ein Entscheidungsspiel, #484) braucht einen Sieger – sonst bliebe die Folgerunde für immer offen
    /// (Bestand: Regelwerk ohne Entscheidungsverfahren, das die Konfigurationsprüfung nicht mehr nachträglich trifft).</summary>
    private static IEnumerable<string> SiegerErforderlichPruefen(SpielErgebnisEingabe eingabe)
    {
        if (eingabe.SiegerErforderlich && eingabe.SiegerMannschaftId is null)
            yield return "Dieses Spiel braucht einen Sieger. Das Regelwerk hat kein Entscheidungsverfahren, das ein Remis entscheidet – bitte dem Regelwerk eines hinzufügen.";
    }

    /// <summary>Bei regulärer Spielzeit muss ein angegebener Sieger zum Torverhältnis passen — nicht bei einem
    /// K.-o.-Rückspiel (IstGesamtwertung), dort kann der Sieger aus dem Gesamtergebnis beider Spiele auch der
    /// Verlierer bzw. ein Remis-Partner des einzelnen Rückspiels sein (Issue #346).</summary>
    private static IEnumerable<string> SiegerZumTorverhaeltnisPruefen(SpielErgebnisEingabe eingabe)
    {
        if (eingabe.EntscheidungArt != EntscheidungArt.RegulaereSpielzeit || eingabe.IstGesamtwertung ||
            eingabe.SiegerMannschaftId is not { } sieger)
            yield break;

        if (SiegerNachToren(eingabe) is not { } erwarteterSieger)
            yield return "Bei Unentschieden in regulärer Spielzeit kann es keinen Sieger geben.";
        else if (sieger != erwarteterSieger)
            yield return "Der Sieger entspricht nicht dem Torverhältnis der regulären Spielzeit.";
    }

    /// <summary>Sieger nach den Toren der regulären Spielzeit, <c>null</c> bei Unentschieden.</summary>
    private static int? SiegerNachToren(SpielErgebnisEingabe eingabe) =>
        eingabe.HeimToreRegulaer.CompareTo(eingabe.AuswaertsToreRegulaer) switch
        {
            > 0 => eingabe.HeimMannschaftId,
            < 0 => eingabe.AuswaertsMannschaftId,
            _   => null
        };
}
