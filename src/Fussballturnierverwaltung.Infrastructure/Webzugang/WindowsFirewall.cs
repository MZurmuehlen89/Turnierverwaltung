using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Fussballturnierverwaltung.Application.Webzugang;
using Microsoft.Extensions.Logging;

namespace Fussballturnierverwaltung.Infrastructure.Webzugang;

/// <summary>Die Windows-Firewall (#843): lesen ohne, anlegen mit Adminrechten.</summary>
/// <param name="programm">Pfad des Web-Programms oder <c>null</c>, wenn es fehlt.</param>
public sealed class WindowsFirewall(Func<string?> programm, ILogger<WindowsFirewall> logger) : IFirewall
{
    public const string REGELNAME = "Turnierverwaltung Web-Zugang";
    private const int EINGEHEND = 1;
    private const int ERLAUBEN = 1;
    private const int RUECKFRAGE_ABGEBROCHEN = 1223;

    public Task<bool> LaesstDurchAsync(int port) => Task.Run(() =>
    {
        try
        {
            return OperatingSystem.IsWindows() && programm() is { } pfad
                && Firewallpruefung.LaesstDurch(Regeln(), pfad, port);
        }
        catch (COMException ex)
        {
            logger.LogWarning(ex, "Die Firewall-Regeln ließen sich nicht lesen.");
            return false;
        }
    });

    public async Task<bool> FreigebenAsync(int port)
    {
        if (!OperatingSystem.IsWindows() || programm() is not { } pfad) return false;
        if (Befehl(Path.Combine(Environment.SystemDirectory, "netsh.exe"), pfad, port) is not { } befehl)
        {
            logger.LogWarning("Keine Firewall-Regel: Der Programmpfad enthält Zeichen, die cmd.exe auslegt ({Pfad}).", pfad);
            return false;
        }
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"))
        {
            Arguments = befehl,
            WorkingDirectory = Environment.SystemDirectory,
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden,
        };
        try
        {
            using var prozess = Process.Start(start)!;
            await prozess.WaitForExitAsync();
            if (prozess.ExitCode == 0) return true;
            logger.LogWarning("Die Firewall-Regel ließ sich nicht anlegen (Exit-Code {Code}).", prozess.ExitCode);
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == RUECKFRAGE_ABGEBROCHEN)
        {
            logger.LogInformation(ex, "Die Rückfrage nach Adminrechten wurde abgebrochen.");
        }
        return false;
    }

    /// <summary>Ein Aufruf und damit eine Rückfrage: erst alle eingehenden Regeln des Programms weg (auch eine
    /// Sperrregel aus der Rückfrage von Windows), dann die eine Erlaubnis.</summary>
    /// <returns>Die Befehlszeile für <c>cmd.exe</c> oder <c>null</c>, wenn der Pfad darin nicht wörtlich bliebe: Sie läuft
    /// mit Adminrechten. Zwischen Anführungszeichen legt <c>cmd.exe</c> nur noch <c>%…%</c> aus.</returns>
    public static string? Befehl(string netsh, string programm, int port)
    {
        if (programm.AsSpan().IndexOfAny('%', '"') >= 0) return null;
        var regel = $"\"{netsh}\" advfirewall firewall";
        var loeschen = $"{regel} delete rule name=all dir=in program=\"{programm}\"";
        var anlegen = string.Create(CultureInfo.InvariantCulture,
            $"{regel} add rule name=\"{REGELNAME}\" dir=in action=allow program=\"{programm}\" protocol=TCP localport={port} profile=private remoteip=localsubnet");
        // /d: keine AutoRun-Befehle mit Adminrechten; /v:off: „!“ bleibt wörtlich; /s: nur die äußeren
        // Anführungszeichen fallen weg
        return $"/d /v:off /s /c \"{loeschen} & {anlegen}\"";
    }

    [SupportedOSPlatform("windows")]
    private static List<Firewallregel> Regeln()
    {
        dynamic politik = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2")!)!;
        var regeln = new List<Firewallregel>();
        try
        {
            foreach (dynamic regel in politik.Rules)
            {
                if ((string?)regel.ApplicationName is not { Length: > 0 } pfad) continue;
                regeln.Add(new Firewallregel(Environment.ExpandEnvironmentVariables(pfad), (bool)regel.Enabled,
                    (int)regel.Direction == EINGEHEND, (int)regel.Action == ERLAUBEN, (int)regel.Protocol,
                    (string?)regel.LocalPorts ?? "*", (int)regel.Profiles));
            }
        }
        finally
        {
            Marshal.FinalReleaseComObject(politik);
        }
        return regeln;
    }
}
