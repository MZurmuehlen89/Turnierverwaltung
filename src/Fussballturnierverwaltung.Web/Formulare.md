# Formularfelder, Eingaben, Barrierefreiheit (Web)

Eingaben über die eigenen `Components/Formular/` (`TextFeld`, `ZahlFeld`, `AuswahlListe`), **nicht** `MudTextField`:
MudBlazor setzt nur `aria-invalid`, verknüpft den Fehlertext aber nicht per `aria-describedby` (bUnit-Probe, #794).
Feldfehler kommen wie in WinUI über den Feld-Schlüssel des Validators (`Feld="@nameof(…)"`, `Fehler=…`). Ein Zahlfeld hält
den getippten Text selbst; zeichnete es den Wert des ViewModels, spränge ein geleertes Feld zurück. Listen mit Auswahl
nach ARIA-Listbox-Muster (`AuswahlListe`: `aria-activedescendant`, Pfeiltasten, Pos1/Ende).

**Tasten rechnen von eigenem Zustand (#855):** Blazor zeichnet nicht, solange 10 Render-Pakete unbestätigt sind (gehaltene
Taste, langsames Netz). Ein Baustein, der von der aktuellen Wahl fortrechnet, führt sie selbst nach (`AuswahlListe._index`,
`MarkierListe._fokus`), nie erst über den zurückkommenden Parameter, sonst gehen Schritte verloren.

**Kurze Eingabesperre (#856):** Solange der Turnierkopf speichert oder lädt, ist das `fieldset` gesperrt (`EingabeGesperrt`),
ebenso beim Speichern auf der Seite „Benutzer“ und im Reiter „Turnierteam“ (`EingabeFrei`, Klasse `Eingabesperre`, #859).

**Datum und Uhrzeit:** nur `DatumFeld`/`ZeitFeld` (MudBlazor-Auswahl mit `de-DE`), nie `type="date"`/`"time"`: Die zeigen
das Format der Browsersprache. Die Auswahl bindet nur `Text`, nie `Date`/`Time`, sonst geht Unlesbares beim nächsten
Zeichnen verloren. Unlesbares meldet das Feld über `UnlesbarChanged`, nicht als leeren Wert.

**Eingaben binden (#805):** Text während des Tippens nur mit `@bind:get` / `@bind:set` / `@bind:event="oninput"`, nie mit
`value=` + `@oninput`: Antwortet der Server verzögert, überschreibt sonst der ältere Stand das Getippte (nachgestellt in
`EingabeVerzoegertTests`, je Feldbaustein ein Fall: ein neuer Baustein bekommt dort seinen eigenen). `@bind` allein genügt nicht:
Ein Feldbaustein bindet an **eigenen** Zustand, den schon der Setzer nachführt, nie an den Parameter: Kommt der Wert über eine
Zwischenkomponente (`TorZeile`), wird das Feld dazwischen mit dem alten gezeichnet. In langen Listen zusätzlich den Handler
stabil halten (`PunkteFeld`: `ShouldRender` nur bei neuem Wert). Ändert das
Feld den Text selbst (Großbuchstaben), erst beim Verlassen zurückschreiben.

**Rollbare Aufklappliste (#830):** `tabindex="-1"` setzen, sonst nimmt der Browser sie in die Tab-Reihenfolge auf: Der Tab
spränge hinein, die Liste schlösse sich und nähme den Fokus mit. `@onmousedown:preventDefault` an der Liste hält sie offen.
