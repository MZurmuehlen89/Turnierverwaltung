using System.Diagnostics;
using System.Runtime.InteropServices;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Capturing;
using FlaUI.Core.Exceptions;
using FlaUI.UIA3;

namespace GuiTest.Framework;

/// <summary>How to start the application under test.</summary>
public sealed record AppLaunchOptions(string ExecutablePath)
{
    /// <summary>Environment variables for the application process only — the test process stays untouched.</summary>
    public IReadOnlyDictionary<string, string> Environment { get; init; } = new Dictionary<string, string>();

    public TimeSpan StartupTimeout { get; init; } = TimeSpan.FromSeconds(60);
    public TimeSpan ShutdownTimeout { get; init; } = TimeSpan.FromSeconds(15);

    /// <summary>Where a full-screen PNG is saved when the start fails — there is no window to photograph yet, and
    /// the screen shows what kept the application from appearing (#741). Null: no screenshot.</summary>
    public string? StartupFailureScreenshotPath { get; init; }
}

/// <summary>A running instance of the application under test, driven through UI Automation (UIA3). Disposing
/// closes the main window and kills the process if it does not exit in time.</summary>
public sealed class AppSession : IDisposable
{
    private readonly AppLaunchOptions _options;
    private readonly Process _process;

    private AppSession(AppLaunchOptions options, Process process, UIA3Automation automation, Window mainWindow)
    {
        _options = options;
        _process = process;
        Automation = automation;
        MainWindow = mainWindow;
    }

    public UIA3Automation Automation { get; }
    public Window MainWindow { get; }
    public int ProcessId => _process.Id;
    public bool HasExited => _process.HasExited;

    public static AppSession Launch(AppLaunchOptions options)
    {
        if (!File.Exists(options.ExecutablePath))
            throw new FileNotFoundException(
                $"Application under test not found: {options.ExecutablePath} — build it before running the GUI tests.",
                options.ExecutablePath);

        // Eigene Ausgabe-Pipes statt geerbter: sonst hält eine hängengebliebene App die Konsole des Testlaufs offen
        var start = new ProcessStartInfo(options.ExecutablePath)
        {
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(options.ExecutablePath),
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var (name, value) in options.Environment)
            start.Environment[name] = value;

        var process = Process.Start(start)
            ?? throw new InvalidOperationException($"Could not start {options.ExecutablePath}.");
        process.OutputDataReceived += (_, _) => { };
        process.ErrorDataReceived += (_, _) => { };
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        int processId = process.Id;
        var automation = new UIA3Automation();
        try
        {
            var mainWindow = WaitForMainWindow(process, automation, options.StartupTimeout);
            return new AppSession(options, process, automation, mainWindow);
        }
        catch
        {
            TryCaptureDesktop(options.StartupFailureScreenshotPath);
            automation.Dispose();
            process.Dispose();
            Kill(processId);
            throw;
        }
    }

    /// <summary>Waits for a top-level window of the application with exactly this title — e.g. the real main window
    /// after a start-up window (such as a connection dialog) has closed.</summary>
    public Window WaitForWindow(string title, TimeSpan timeout)
    {
        var application = FlaUI.Core.Application.Attach(_process.Id);
        return Wait.UntilFound(
            () =>
            {
                if (_process.HasExited)
                    throw new InvalidOperationException($"The application exited (exit code {_process.ExitCode}).");
                return application.GetAllTopLevelWindows(Automation).FirstOrDefault(w => w.Title == title);
            },
            timeout,
            $"window '{title}'");
    }

    /// <summary>Waits until the application has exited on its own.</summary>
    public bool WaitForExit(TimeSpan timeout) => _process.WaitForExit(timeout);

    /// <summary>Saves a PNG of the main window, e.g. as evidence for a failed test.</summary>
    public void CaptureScreenshot(string path) => Capture.Element(CurrentMainWindow()).ToFile(path);

    public void Dispose()
    {
        Close();
        Automation.Dispose();
        _process.Dispose();
    }

    private void Close()
    {
        if (_process.HasExited) return;
        try
        {
            CurrentMainWindow().Close();
        }
        catch (Exception e) when (e is COMException or ElementNotAvailableException or ArgumentException
                                      or MethodNotSupportedException or TimeoutException
                                   || Wait.IsWin32Timeout(e))
        {
            // Window already gone or not responding (TimeoutException: FlaUI turns the COM timeout 0x80131505 into
            // one, #741, or into the Win32Exception of ERROR_TIMEOUT, #788), or the process exited just now (ArgumentException from the
            // attach) — the wait below lets it finish, the kill takes over otherwise. MethodNotSupported: the window is
            // being torn down, e.g. the test closed the main window itself and the app is exiting (StartfensterTests,
            // CI run 43725409496).
        }

        if (!_process.WaitForExit(_options.ShutdownTimeout))
            Kill(_process.Id);
    }

    /// <summary>The application's main window as of now. <see cref="MainWindow"/> is the first window — when that was a
    /// start-up window that has closed meanwhile, its element no longer offers the window pattern (Close threw
    /// MethodNotSupportedException, then the shutdown waited for the timeout and killed the app, #49).</summary>
    private Window CurrentMainWindow()
    {
        // A fresh attach, so the process' main window handle is read anew. Not disposed: FlaUI's Application closes the
        // app on dispose (CloseOnDispose), like in WaitForWindow
        var application = FlaUI.Core.Application.Attach(_process.Id);
        return application.GetMainWindow(Automation, TimeSpan.Zero) ?? MainWindow;
    }

    private static Window WaitForMainWindow(Process process, UIA3Automation automation, TimeSpan timeout)
    {
        // Attach per id, not with our Process object: FlaUI's GetMainWindow leaves a passed-in Process unusable
        // ("No process is associated with this object") while the window does not exist yet (verified #521)
        var application = FlaUI.Core.Application.Attach(process.Id);
        return Wait.UntilFound(
            () =>
            {
                if (process.HasExited)
                    throw new InvalidOperationException(
                        $"The application exited during startup (exit code {process.ExitCode}).");
                var window = application.GetMainWindow(automation, TimeSpan.Zero);
                return window is not null && !string.IsNullOrEmpty(window.Title) ? window : null;
            },
            timeout,
            "main window of the application under test");
    }

    /// <summary>Saves the whole screen. Never throws, so it cannot replace the exception of the failed start.</summary>
    private static void TryCaptureDesktop(string? path)
    {
        if (path is null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            Capture.Screen().ToFile(path);
        }
        catch (Exception)
        {
            // Evidence only — the start failure itself is what gets reported
        }
    }

    /// <summary>Ends the application by process id. Never throws, so it cannot hide the exception that made the
    /// caller clean up.</summary>
    private static void Kill(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            process.Kill(entireProcessTree: true);
            process.WaitForExit();
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            // Already exited (ArgumentException: no such process) or exiting right now
        }
    }
}
