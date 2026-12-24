using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using FlaUI.Core.Exceptions;

namespace GuiTest.Framework;

/// <summary>Polls a condition instead of sleeping for a fixed time. UI Automation calls against elements that are
/// being rebuilt may throw; such exceptions count as "not yet" and are reported if the wait times out.</summary>
public static class Wait
{
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(10);
    public static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(100);

    private static readonly object _fulfilled = new();

    private const string WIN32_TIMEOUT_CODE = "0x800705B4";

    /// <summary>Returns the first non-null result of <paramref name="probe"/>.</summary>
    /// <exception cref="WaitTimeoutException">No result within <paramref name="timeout"/>.</exception>
    public static T UntilFound<T>(Func<T?> probe, TimeSpan timeout, string description) where T : class
    {
        var elapsed = Stopwatch.StartNew();
        Exception? lastError = null;
        while (true)
        {
            var result = Probe(probe, ref lastError);
            if (result is not null) return result;
            if (elapsed.Elapsed >= timeout) throw new WaitTimeoutException(description, timeout, lastError);
            Thread.Sleep(PollInterval);
        }
    }

    /// <summary>Like <see cref="UntilFound{T}"/> for value types: returns the first result that has a value.</summary>
    public static T UntilHasValue<T>(Func<T?> probe, TimeSpan timeout, string description) where T : struct =>
        UntilFound(() => probe() is { } value ? new Box<T>(value) : null, timeout, description).Value;

    private sealed record Box<T>(T Value);

    /// <summary>Waits until <paramref name="condition"/> is true.</summary>
    public static void Until(Func<bool> condition, TimeSpan timeout, string description) =>
        UntilFound(() => condition() ? _fulfilled : null, timeout, description);

    /// <summary>Like <see cref="Until"/>, but reports a timeout as <c>false</c> — for checks where "nothing
    /// happened" is a normal outcome, e.g. a click the application ignores.</summary>
    public static bool Within(Func<bool> condition, TimeSpan timeout)
    {
        try
        {
            Until(condition, timeout, "condition");
            return true;
        }
        catch (WaitTimeoutException)
        {
            return false;
        }
    }

    /// <summary>Reads until <paramref name="expected"/> accepts the value and returns that very value; on a timeout the
    /// last one read, so a failing assertion shows what was there. Reading again after the wait instead could return
    /// something else than what ended it (#834).</summary>
    public static T UntilExpected<T>(Func<T> read, Func<T, bool> expected, TimeSpan timeout)
    {
        T last = default!;
        bool hasRead = false;
        Within(() =>
        {
            last = read();
            hasRead = true;
            return expected(last);
        }, timeout);
        return hasRead ? last : read();
    }

    /// <summary>Waits until <paramref name="condition"/> has been true without interruption for
    /// <paramref name="stableFor"/> — for states that flicker, e.g. a busy flag between two loading steps.</summary>
    public static void UntilStable(Func<bool> condition, TimeSpan stableFor, TimeSpan timeout, string description)
    {
        var elapsed = Stopwatch.StartNew();
        Stopwatch? stable = null;
        Exception? lastError = null;
        while (true)
        {
            if (Probe(() => condition() ? _fulfilled : null, ref lastError) is not null)
            {
                stable ??= Stopwatch.StartNew();
                if (stable.Elapsed >= stableFor) return;
            }
            else
            {
                stable = null;
            }

            if (elapsed.Elapsed >= timeout) throw new WaitTimeoutException(description, timeout, lastError);
            Thread.Sleep(PollInterval);
        }
    }

    private static T? Probe<T>(Func<T?> probe, ref Exception? lastError) where T : class
    {
        try
        {
            return probe();
        }
        // FlaUI.Core.Tools.Com.Call turns a COM timeout (0x80131505) into a TimeoutException (#741). A nested Wait that
        // has run out (WaitTimeoutException derives from TimeoutException) must still pass straight through.
        catch (Exception e) when (e is COMException or ElementNotAvailableException
                                      or (TimeoutException and not WaitTimeoutException)
                                   || IsWin32Timeout(e))
        {
            lastError = e;
            return null;
        }
    }

    // The other UIA timeout, ERROR_TIMEOUT, arrives from Com.Call as a Win32Exception that has the code only in its
    // message: HResult is E_FAIL and NativeErrorCode whatever the thread's last Windows error happened to be (#788).
    internal static bool IsWin32Timeout(Exception e) =>
        e is Win32Exception && e.Message.Contains(WIN32_TIMEOUT_CODE, StringComparison.OrdinalIgnoreCase);
}

/// <summary>A <see cref="Wait"/> ran out of time; the message names what was awaited.</summary>
public sealed class WaitTimeoutException(string description, TimeSpan timeout, Exception? lastError)
    : TimeoutException($"Timed out after {timeout.TotalSeconds:0.#} s waiting for: {description}", lastError);
