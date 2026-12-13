using System.Runtime.InteropServices;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Exceptions;

namespace GuiTest.Framework;

/// <summary>Choosing entries in combo boxes, tabs, menus and lists. Items bound to data objects report the
/// object's <c>ToString()</c> as their UIA name — for many types just the type name, so entries are matched by the
/// texts they display. Types whose <c>ToString()</c> is the displayed text (joined by a space, #778) are found by
/// name, without realizing the entries before them.</summary>
public static class Selection
{
    /// <summary>Selects the combo box entry that displays all <paramref name="texts"/> (exact match each), e.g. a
    /// template shown as "Mini-Turnier" and "8 Teams". A long drop-down virtualizes its entries: one far down the
    /// list is not among the realized items until it has been realized through the ItemContainer pattern — and it
    /// must be selected before any further item is realized, or the list recycles it (#572).</summary>
    public static void SelectItem(this ComboBox comboBox, params string[] texts)
    {
        bool Matches(AutomationElement item) => ItemMatcher.Matches(item.NameOrEmpty(), DisplayedTexts(item), texts);

        comboBox.Expand();
        try
        {
            // Find and select in one attempt: a just realized entry may not be selectable for a moment ("not
            // available"), and the next attempt finds it again.
            Wait.Until(
                () =>
                {
                    var item = comboBox.Items.FirstOrDefault(Matches)
                               ?? comboBox.FindItemByName(texts)
                               ?? comboBox.FindItem(Matches);
                    if (item is null) return false;
                    item.Patterns.SelectionItem.Pattern.Select();
                    return true;
                },
                Wait.DefaultTimeout,
                $"combo box entry '{string.Join(" | ", texts)}'");
        }
        finally
        {
            comboBox.Collapse();
        }
    }

    /// <summary>Selects a tab (e.g. a WinUI <c>PivotItem</c>) by its header.</summary>
    public static void SelectTab(this AutomationElement root, string header) =>
        root.FindByName(header, ControlType.TabItem).Activate();

    /// <summary>Opens the flyout of <paramref name="openerId"/> (a button with a menu) and invokes the menu item
    /// <paramref name="itemId"/>. Menu flyouts live in a popup directly below the window, so the item is searched
    /// from the window, not from the button. A flyout that is still closing swallows the next opening, so this
    /// waits until no menu is open and opens again as long as the item does not show up.</summary>
    public static void InvokeMenuItem(this Window window, string openerId, string itemId)
    {
        Wait.Until(() => !IsMenuOpen(window), Wait.DefaultTimeout, "previous menu flyout closed");
        Wait.UntilFound(
            () =>
            {
                var found = window.TryFindById(itemId);
                if (found is null && !IsMenuOpen(window))
                    window.ActivateById(openerId);
                return found;
            },
            Wait.DefaultTimeout,
            $"menu item '{itemId}' of '{openerId}'");
        window.ActivateById(itemId);
    }

    private static bool IsMenuOpen(Window window) =>
        window.FindFirstDescendant(cf => cf.ByClassName("MenuFlyout")) is not null;

    /// <summary>Reads every entry of a list, including those a virtualizing list has not created yet: the
    /// ItemContainer pattern enumerates every item, each one is realized and read right away — realizing later
    /// items lets the list recycle earlier ones, whose elements then become invalid. Entries for which
    /// <paramref name="read"/> returns null are skipped.</summary>
    public static IReadOnlyList<T> ReadAllItems<T>(this AutomationElement list, Func<AutomationElement, T?> read)
        where T : class =>
        [.. RealizedItems(list).Select(read).OfType<T>()];

    /// <summary>Reads the first <paramref name="count"/> entries of a list (fewer if it is shorter) and stops there —
    /// for long lists where only the top matters: every further entry costs a pause before it is realized.</summary>
    public static IReadOnlyList<T> ReadFirstItems<T>(this AutomationElement list, int count, Func<AutomationElement, T> read) =>
        [.. RealizedItems(list).Take(count).Select(read)];

    /// <summary>The first entry of a list for which <paramref name="matches"/> holds, realized if necessary; null if
    /// there is none. Stops at the match: realizing further items lets a virtualizing list recycle the found one,
    /// whose element then reports "not available" when it is used (#572).</summary>
    public static AutomationElement? FindItem(this AutomationElement list, Func<AutomationElement, bool> matches) =>
        RealizedItems(list).FirstOrDefault(matches);

    /// <summary>The entry that displays all <paramref name="texts"/>, found through its UIA name and realized alone
    /// (#778): the ItemContainer pattern searches virtualized entries by name without realizing the ones before it.
    /// This only works for entries whose name is their displayed texts joined by a space
    /// (<see cref="ItemMatcher.NameKey"/>); null if there is none — then the caller reads the list
    /// (<see cref="FindItem"/>). The hit is checked against the texts it really displays.</summary>
    public static AutomationElement? FindItemByName(this AutomationElement list, IReadOnlyList<string> texts)
    {
        if (!list.Patterns.ItemContainer.TryGetPattern(out var container)) return null;

        var item = container.FindItemByProperty(null, list.Automation.PropertyLibrary.Element.Name, ItemMatcher.NameKey(texts));
        if (item is null) return null;

        bool realizedBefore = false;
        Realize(item, ref realizedBefore);
        // A just realized entry that is not scrolled into view yet cannot be selected: Select fails with "not available".
        if (item.Patterns.ScrollItem.TryGetPattern(out var scroll)) scroll.ScrollIntoView();
        return ItemMatcher.Matches(item.NameOrEmpty(), DisplayedTexts(item), texts) ? item : null;
    }

    /// <summary>Whether a list offers an entry that displays <paramref name="text"/> (#778). A hit by name says yes.
    /// No hit says no only if the first entry proves that names are the displayed texts here
    /// (<see cref="ItemMatcher.NameReflectsDisplay"/>) — otherwise the names say nothing and the whole list is read.</summary>
    public static bool Offers(this AutomationElement list, string text)
    {
        // The entry just realized may be recycled before it is read: look again before giving up on the names.
        if (Wait.Within(() => FindItemByName(list, [text]) is not null, TimeSpan.FromSeconds(1))) return true;
        if (!list.Patterns.ItemContainer.TryGetPattern(out var container)) return OffersByReading(list, text);

        var first = container.FindItemByProperty(null, null, null);
        if (first is null) return false;

        string nameBeforeRealize = first.NameOrEmpty();
        bool realizedBefore = false;
        Realize(first, ref realizedBefore);
        if (ItemMatcher.NameReflectsDisplay(nameBeforeRealize, DisplayedTexts(first), first.NameOrEmpty())) return false;

        return OffersByReading(list, text);
    }

    private static bool OffersByReading(AutomationElement list, string text) =>
        FindItem(list, item => ItemMatcher.Matches(item.NameOrEmpty(), DisplayedTexts(item), [text])) is not null;

    // Realizing list items in quick succession makes a virtualizing list hand out rows that still show an earlier item, in
    // whole or field by field. Measured on the CI runner with 306 rows (#569): without a pause 90–100 of 306 pairs
    // missing, 10 ms still 21, 30/60 ms none (as did reading each row again after 20/50 ms, which only lengthened the
    // gap to the next Realize). A row read right after Realize never changed when read again, so the error cannot be
    // caught by reading until stable — only the pause before the next Realize avoids it.
    private static readonly TimeSpan _pauseBeforeRealize = TimeSpan.FromMilliseconds(50);

    /// <summary>Every entry of a list, each realized just before it is handed out — lazily, so a caller that stops
    /// early realizes nothing beyond.</summary>
    private static IEnumerable<AutomationElement> RealizedItems(AutomationElement list)
    {
        if (!list.Patterns.ItemContainer.TryGetPattern(out var container))
        {
            foreach (var child in list.FindAllChildren(cf => cf.ByControlType(ControlType.ListItem)))
                yield return child;
            yield break;
        }

        bool realizedBefore = false;
        for (var item = container.FindItemByProperty(null, null, null);
             item is not null;
             item = container.FindItemByProperty(item, null, null))
        {
            Realize(item, ref realizedBefore);
            yield return item;
        }
    }

    private static void Realize(AutomationElement item, ref bool realizedBefore)
    {
        if (!item.Patterns.VirtualizedItem.TryGetPattern(out var virtualized)) return;
        if (realizedBefore)
            Thread.Sleep(_pauseBeforeRealize);
        virtualized.Realize();
        realizedBefore = true;
    }

    /// <summary>The texts an element displays, in tree order.</summary>
    public static IReadOnlyList<string> DisplayedTexts(this AutomationElement element) =>
        [.. element.FindAllDescendants(cf => cf.ByControlType(ControlType.Text)).Select(t => t.NameOrEmpty())];

    /// <summary>The name of the first descendant with <paramref name="automationId"/>, empty if there is none.</summary>
    public static string TextOf(this AutomationElement element, string automationId) =>
        element.TryFindById(automationId)?.NameOrEmpty() ?? string.Empty;

    /// <summary>All descendants with <paramref name="automationId"/>, in tree order — e.g. the rows of a table. Each
    /// element appears once: right after a combo box selection, UIA briefly returned the same combo box twice, so a row
    /// count was one too high (#786).</summary>
    public static IReadOnlyList<AutomationElement> FindAllById(this AutomationElement root, string automationId) =>
        WithoutDuplicates(root.FindAllDescendants(cf => cf.ByAutomationId(automationId)), RuntimeIdOrNull);

    // An element that disappeared after the search cannot report its RuntimeId; it is kept, as before the
    // de-duplication, so a search during a rebuild does not throw.
    private static int[]? RuntimeIdOrNull(AutomationElement element)
    {
        try
        {
            return element.Properties.RuntimeId.ValueOrDefault;
        }
        catch (Exception e) when (e is ElementNotAvailableException or COMException)
        {
            return null;
        }
    }

    /// <summary>Drops later hits with the same UIA RuntimeId, which identifies an element uniquely. Hits without a
    /// readable RuntimeId are kept.</summary>
    internal static IReadOnlyList<T> WithoutDuplicates<T>(IEnumerable<T> elements, Func<T, int[]?> runtimeId)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        return [.. elements.Where(e => runtimeId(e) is not { Length: > 0 } id || seen.Add(string.Join(".", id)))];
    }
}

/// <summary>Decides whether a list or combo box entry is the wanted one: either its UIA name equals the single
/// wanted text, or every wanted text is displayed by the entry (exact match, so "8 Teams" does not hit "48 Teams").</summary>
public static class ItemMatcher
{
    public static bool Matches(string itemName, IReadOnlyCollection<string> displayedTexts, IReadOnlyList<string> wanted)
    {
        if (wanted.Count == 0) return false;
        if (wanted.Count == 1 && itemName == wanted[0]) return true;
        var displayed = displayedTexts.Select(t => t.Trim()).ToHashSet(StringComparer.Ordinal);
        return wanted.All(displayed.Contains);
    }

    /// <summary>The UIA name an entry has when its data object's <c>ToString()</c> is the displayed text (#778): the
    /// wanted texts joined by a space — a template shown as "Mini-Turnier" and "8 Teams" is named "Mini-Turnier 8 Teams".</summary>
    public static string NameKey(IReadOnlyList<string> wanted) => string.Join(' ', wanted);

    /// <summary>Whether an unrealized entry was named like the text it displays — the premise for concluding "not
    /// offered" from a failed search by name. The displayed text is what the entry's text elements show, joined by a
    /// space (<see cref="NameKey"/>); an entry without text elements (a list item showing a bound member as its
    /// content) shows its name after realizing. False for an entry that shows nothing or was named after its type.</summary>
    public static bool NameReflectsDisplay(string nameBeforeRealize, IReadOnlyList<string> displayedTexts, string nameAfterRealize)
    {
        var texts = displayedTexts.Select(t => t.Trim()).Where(t => t.Length > 0).ToList();
        string shown = texts.Count > 0 ? NameKey(texts) : nameAfterRealize;
        return shown.Length > 0 && nameBeforeRealize == shown;
    }
}
