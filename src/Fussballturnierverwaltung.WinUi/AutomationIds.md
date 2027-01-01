# AutomationIds: Einzelheiten (WinUi)

- In `DataTemplate`s bind the ID (`AutomationProperties.AutomationId="{x:Bind AutomationId}"`, see
  `NavigationsEintrag`).
- Only elements with an automation peer appear in the UIA tree: controls and `TextBlock` yes, `Grid`,
  `StackPanel`, `UserControl` roots no — an ID on those is invisible to tests. A `UserControl` that is used several
  times on one page and must be read as a unit gets its own peer
  (`OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this)`, see `SpielKopfControl`, #536); the ID then
  goes on the usage site and the inner IDs are searched inside it.
- `Hauptfenster.Befehlsleiste` carries the current page title as its UIA name (`MainViewModel.RibbonTabTitel` — the
  visible title is collapsed on pages without ribbon area and then missing from the tree) and the load state as
  `AutomationProperties.ItemStatus` (`Bereit` / `Beschaeftigt`, `LadeanzeigeViewModel.Ladezustand`) without the
  300 ms delay of the visible bar; tests wait on both. The state only sees open `AblaufVorgang`s — data loaded
  without one counts as `Bereit`. `NavigationService` therefore wraps every `AktivierenAsync` in a vorgang
  („Seite öffnen: …“); without it, tests on the slower CI runner acted on half-loaded pages (#525). Data loaded
  later (after a click, a selection) needs its own vorgang for the same reason.
- Collapsed elements (`Visibility="Collapsed"`) are not in the UIA tree at all — never hang a test signal on them.
- Form messages live in the shared `Views/MeldungsLeiste` (#594: edge with counter on the right, list folds out over
  the form). Folded, the messages are collapsed — the GUI tests read them through the page object `MeldungsLeiste`,
  which unfolds the edge `<Präfix>.Meldungen` first. A save error unfolds the list by itself, live-check errors don't.
- Faulty fields (#595): `views:Feldmarkierung.Meldungen` (the form's or row's `IReadOnlyList<Feldfehler>`) plus
  `views:Feldmarkierung.Feld` (the validator's field key, `nameof` of the input property) give a field a red frame, a
  red tooltip and the error as `AutomationProperties.HelpText` — tests read the HelpText (page object
  `Feldmarkierung`). Errors with a field key are buttons in the `MeldungsLeiste` that jump into the field; the jump
  finds the field by reference to the `Feldfehler`, so form and Leiste must get the same instances.
- `ListView` items report their data object's `ToString()` as UIA name, `ItemsControl` rows are flat text — both
  need explicit names/containers once a test addresses them (findings in #520).
  A type bound as a combo box entry returns its displayed text from `ToString()` (`Land`, `MannschaftAuswahl`,
  `TurnierInstanz` = name + space + variant; #778): `Selection.SelectItem`/`Offers` then find the entry by its UIA name
  without realizing the entries before it — without it they fall back to reading the whole list (seconds per search).
