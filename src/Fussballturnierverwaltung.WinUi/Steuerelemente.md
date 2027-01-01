# Fallstricke einzelner Steuerelemente (WinUi)

**`Flyout.Content` sizing is fought over by two containers**: the System-provided `FlyoutPresenter` that wraps
whatever you assign to `Flyout.Content` has its own default `MaxWidth` and its own internal scroll handling,
independent of any `ScrollViewer` you put inside `Content` yourself. A `ScrollViewer` with
`HorizontalScrollBarVisibility="Disabled"` inside `Content` does not prevent a horizontal scrollbar if the
outer `FlyoutPresenter` itself is narrower than your content — that scrollbar comes from the `FlyoutPresenter`,
not your own `ScrollViewer`, and widening your own content or clamping a child's `MaxWidth` has no effect on
it. Fix: set `Flyout.FlyoutPresenterStyle` with a `Setter` raising `FrameworkElement.MaxWidthProperty` to at
least your content's width (see `MainWindow.ToggleFlyoutErstellen`, #310).

**`CheckBox`/`ToggleButton`-derived controls reserve significant content space even with no `Content` set** —
their `ButtonBase` ancestry defaults to a `MinWidth` around 120px that applies to the whole control regardless
of column/grid sizing around it. Prefer setting the label/description as the control's own `Content` (a
`StackPanel` with `TextBlock`s works and stays clickable as part of the toggle) over placing it in a sibling
cell next to an empty-`Content` `CheckBox` — the latter reserves the ~120px gap no matter how the grid column
is computed (#310).

**A grouped `ListView` needs its `CollectionViewSource` wired in code-behind** — resources do not inherit the DataContext, so `Source="{Binding …}"` on a `CollectionViewSource` in `UserControl.Resources` stays empty. Set `Source` and the list's `ItemsSource = cvs.View` on `DataContextChanged`; the groups are `ObservableCollection`s with a header property that raises `PropertyChanged` (see `TeilnehmerpoolAnsicht`, `TeilnehmerpoolGruppe`, #576).

**Mehrere Spielbericht-Karten nebeneinander = `SpaltenPanel`** (#247, `Views/SpaltenPanel.cs`): ordnet die sichtbaren Kinder als gleich breite Spalten in voller Höhe an (eigener Bildlauf je Karte) und stellt sie bei weniger als 380 px je Spalte untereinander. Es misst seine Breite selbst (ein `AdaptiveTrigger` kennt nur die Fensterbreite) und schaltet dafür den **umgebenden `ScrollViewer`** um – nebeneinander `Disabled`, damit die Karten die Fensterhöhe bekommen, untereinander `Auto`. Immer in einen `ScrollViewer` stellen. Jede Karte steckt in einem Wrapper-`Grid`, der die `Visibility` trägt: am Element mit eigenem `DataContext` (`SpielBeinAnsicht`) liefe die Bindung gegen die Ansicht statt gegen das ViewModel.
