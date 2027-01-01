# CLAUDE.md — WinUi

## Aufbau

**ViewModel layer (#610):** ViewModels, `Navigation`, `Ribbon`, `IDialogService`, `ThemeService` live in `Praesentation` (no `Microsoft.UI`/`Windows`/Infrastructure); Views, Converters, `DialogService` and the four host ViewModels stay here. A new ViewModel goes to Praesentation and gets UI things via an interface (`OberflaechenTakt.Einreihen`) or a bool plus Converter, never a WinUI type.

**DI (#512):** `DienstRegistrierung.AddAnwendung` (methods by topic, < 40 lines each), called by `App.HostErstellen`; only host ViewModels and UI services (the others: `AddPraesentation`). Do not change order or duplicate entries (`ISpielplanGenerator` four times) without reason. `Ablaufprotokoll`/`Zufallsquelle` are created once before the host.

**Application display models carry no visibility flags** (#689, Blazor is a second client): derive visibility with converters (`NullToCollapsed`, `TrennerSichtbarkeit`). No pure display flags (`ZeigtAls…`, `Hat…` as `is not null`) in `Application/Simulation`; domain properties like `HatTabelle` are fine.

## Patterns and pitfalls

**New view:** add a `case` in `ViewModelTemplateSelector.SelectTemplateCore` + a `DataTemplate` property, declare the resource in `MainWindow.xaml` and wire it on the selector there. Omitting this compiles and navigates, but the content area stays blank.

**Dialogs** go through `IDialogService` (one method per dialog; `DialogService` builds the `ContentDialog` and sets the `XamlRoot`; `IDialogService` and `DialogService` are the **same** singleton). **Only one `ContentDialog` per `XamlRoot`** – no nested dialogs (#285): use a page tab, a list+form dialog or an inline form.

**Unsaved changes / selection:** on page „Turniere“ (#820) `UngespeicherteReiter` asks for all tabs at once – add every new form tab there (`NavigationService` only saves the active one). A ListView empties its selection on reload and filtering: `TurnierTabKoordinator` (#336, #816), in Stammdaten editors `AuswahlWechsel<T>` (save uses `Gezeigt`, not the selection; #812).

**A `ComboBox` that gets its `SelectedItem` before `Loaded` drops it and writes `null` back** through the TwoWay binding (on every page recreation). Enum properties silently become the default value. Bind enum ComboBoxes to a nullable wrapper that ignores `null` and re-raises `PropertyChanged` on a low-priority `DispatcherQueue` tick; option-record ComboBoxes restore from the backing record (`RundenFormularViewModel.RundenartAuswahl`). A new `ItemsSource` after loading blanks the box: keep one collection (#747).

**`[ObservableProperty]` stays on `_camelCase` fields, not partial properties** (they fail with `CS9248` here); `MVVMTK0045` is off in `.globalconfig` (#498).

**CommandBar** has no `ItemsSource` for commands: `IRibbonAware.RibbonZusatzGruppen` is synced imperatively (`MainWindow.xaml.cs`, `RibbonZusatzGruppenAktualisieren`; delayed only while the commands stay the same, #338/#746). Bind `HatRibbonBereich` only to elements **inside** it, never to the `CommandBar` itself (app-wide actions like Dark-Mode would vanish, #280).

**`MainWindow` root `Grid` needs `Background="{ThemeResource ApplicationPageBackgroundThemeBrush}"`**, otherwise Mica follows the system theme instead of the app theme.

**`ThemeService.AktuellerModus` is loaded in the constructor**, not lazily (`MainViewModel` reads it before `MainWindow` exists, #280).

## AutomationIds for GUI tests (#494, #521)

Elements a test needs get an explicit `AutomationProperties.AutomationId`, schema `View.Element` (German, PascalCase, no umlauts: `Auslosung.Durchfuehren`); never rely on the ID derived from `x:Name`. Only elements with an automation peer appear in the UIA tree (not `Grid`, `StackPanel`, `UserControl` roots), collapsed ones not at all. Data loaded after navigation needs its own `AblaufVorgang`, otherwise tests act on half-loaded pages (#525).

## Weitere Themen (vor Änderungen lesen)

- `AutomationIds.md`: `DataTemplate`s, eigene Peers, Ladezustand der Befehlsleiste, `MeldungsLeiste`, Feldmarkierung (#594, #595), Listen und `ToString()`.
- `Steuerelemente.md`: `Flyout`-Breite, `CheckBox`-Leerraum, gruppierte `ListView`, `SpaltenPanel`.
- `Bereichsbilder.md`: **jede neue Seite/jeder neue Reiter** braucht `IHatBereichsbild`; außerdem Seitenpanel und Menü.
- `src/Fussballturnierverwaltung.Application/Simulation/Wiederholungsspiel-Anzeige.md`: vor Änderungen an `SpielberichtControl`/`EinzelspielSimulationsViewModel`.
