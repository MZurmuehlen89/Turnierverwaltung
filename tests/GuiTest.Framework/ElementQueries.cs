using System.ComponentModel;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Exceptions;

namespace GuiTest.Framework;

/// <summary>Finding and operating elements. Lookups wait (see <see cref="Wait"/>) instead of failing on the
/// first miss, because UI Automation trees are built asynchronously.</summary>
public static class ElementQueries
{
    public static AutomationElement FindById(this AutomationElement root, string automationId, TimeSpan? timeout = null) =>
        Wait.UntilFound(
            () => root.TryFindById(automationId),
            timeout ?? Wait.DefaultTimeout,
            $"element with AutomationId '{automationId}'");

    public static AutomationElement? TryFindById(this AutomationElement root, string automationId) =>
        root.FindFirstDescendant(cf => cf.ByAutomationId(automationId));

    /// <summary>Finds by visible name. The control type is required because names collide easily (a section
    /// heading and a button may both read "Turniere").</summary>
    public static AutomationElement FindByName(
        this AutomationElement root, string name, ControlType controlType, TimeSpan? timeout = null) =>
        Wait.UntilFound(
            () => root.FindFirstDescendant(cf => cf.ByName(name).And(cf.ByControlType(controlType))),
            timeout ?? Wait.DefaultTimeout,
            $"{controlType} named '{name}'");

    /// <summary>Triggers the element's primary action through its UIA pattern (no mouse movement): invoke,
    /// select or toggle, in this order. Falls back to a mouse click for elements without such a pattern. Waits until
    /// the element is enabled first: buttons bound to commands are briefly disabled while their CanExecute is being
    /// re-evaluated, and invoking a disabled element fails (ElementNotEnabledException, seen in #522).</summary>
    public static void Activate(this AutomationElement element)
    {
        Wait.Until(() => element.IsEnabled, Wait.DefaultTimeout, $"'{element.NameOrEmpty()}' enabled");
        PrimaryAction(element);
    }

    /// <summary>Scrolls the element into view so mouse actions find a clickable point — also when the list it lives in is
    /// itself scrolled out of a page: the ScrollItem pattern only scrolls the list, focusing the element lets the UI
    /// framework bring it into view through all scrollable ancestors.</summary>
    public static void ScrollIntoView(this AutomationElement element)
    {
        if (element.Patterns.ScrollItem.TryGetPattern(out var scrollItem))
            scrollItem.ScrollIntoView();
        if (element.TryGetClickablePoint(out _)) return;
        element.Focus();
        Wait.Until(() => element.TryGetClickablePoint(out _), Wait.DefaultTimeout, $"'{element.NameOrEmpty()}' scrolled into view");
    }

    /// <summary>Like <see cref="Activate"/>, but looks the element up afresh on every attempt. Applications replace
    /// elements at any time — a toolbar may rebuild all its buttons shortly after its actions changed (#522) — so an
    /// element found a moment ago can be gone when it is invoked. That surfaces as an unsupported property, a COM
    /// error, a Win32Exception or, for an element without a UIA pattern that falls back to a mouse click, a missing
    /// click point (#675: the toolbar was rebuilt right after loading a draw, #522); such an attempt is repeated with a fresh lookup. Prefer this for anything that
    /// has an AutomationId.</summary>
    public static void ActivateById(this AutomationElement root, string automationId, TimeSpan? timeout = null) =>
        Wait.Until(() => TryActivate(root.TryFindById(automationId)), timeout ?? Wait.DefaultTimeout,
            $"'{automationId}' activated");

    private static bool TryActivate(AutomationElement? element)
    {
        if (element is null) return false;
        return AttemptActivation(() =>
        {
            if (!element.IsEnabled) return false;
            TriggerOnce(() => PrimaryAction(element));
            return true;
        });
    }

    /// <summary>One activation attempt. Exceptions that mean "the element was replaced or disabled in the meantime"
    /// end the attempt with <c>false</c>, so the next one looks it up again; anything else passes through.
    /// NoClickablePointException (#675) is raised while FlaUI looks for the click point, before any click, so another
    /// attempt is safe. It is reported as <see cref="ElementNotAvailableException"/>, which <see cref="Wait"/> keeps as
    /// the last error — otherwise a permanently unclickable element would time out without a reason.</summary>
    internal static bool AttemptActivation(Func<bool> attempt)
    {
        try
        {
            return attempt();
        }
        catch (Exception e) when (e is PropertyNotSupportedException or Win32Exception or ElementNotEnabledException)
        {
            return false;
        }
        catch (NoClickablePointException e)
        {
            throw new ElementNotAvailableException("No clickable point — the element is probably being rebuilt.", e);
        }
    }

    /// <summary>Runs a triggering action exactly once. A UIA timeout here does not mean the action failed: the
    /// application may have executed it and only answered late, so repeating it could click twice (#741). The
    /// <see cref="InvalidOperationException"/> passes <see cref="Wait"/> straight through.</summary>
    internal static void TriggerOnce(Action action)
    {
        try
        {
            action();
        }
        catch (Exception e) when (e is TimeoutException || Wait.IsWin32Timeout(e))
        {
            throw new InvalidOperationException(
                "UIA timeout while triggering the element; not repeated because the action may already have taken effect.", e);
        }
    }

    private static void PrimaryAction(AutomationElement element)
    {
        var patterns = element.Patterns;
        if (patterns.Invoke.TryGetPattern(out var invoke)) invoke.Invoke();
        else if (patterns.SelectionItem.TryGetPattern(out var selection)) selection.Select();
        else if (patterns.Toggle.TryGetPattern(out var toggle)) toggle.Toggle();
        else element.Click();
    }

    /// <summary>The element's UIA name, empty if it has none. Prefer this over <c>Name</c>: an element showing an
    /// empty text (a WinUI <c>TextBlock</c> with <c>Text=""</c>) reports its name as not supported, and <c>Name</c>
    /// throws (verified #522).</summary>
    public static string NameOrEmpty(this AutomationElement element) =>
        element.Properties.Name.ValueOrDefault ?? string.Empty;

    /// <summary>The UIA ItemStatus property, which applications can use to publish state for tests and screen
    /// readers (e.g. busy/ready).</summary>
    public static string ItemStatus(this AutomationElement element) =>
        element.Properties.ItemStatus.ValueOrDefault ?? string.Empty;
}
