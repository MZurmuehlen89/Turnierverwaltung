using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;

namespace Fussballturnierverwaltung.Infrastructure.Webzugang;

/// <summary>Ein Windows-Auftragsobjekt (Job Object, #52): Schließt sich sein Handle – beim Verwerfen oder weil die App
/// endet, auch durch Absturz oder Task-Manager –, beendet Windows alle zugeordneten Prozesse.</summary>
[SupportedOSPlatform("windows")]
internal sealed class ProzessBindung : IDisposable
{
    private const uint BEENDEN_BEIM_SCHLIESSEN = 0x2000; // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
    private const int ERWEITERTE_GRENZEN = 9;            // JobObjectExtendedLimitInformation

    private readonly SafeFileHandle _auftrag;

    public ProzessBindung()
    {
        _auftrag = CreateJobObjectW(IntPtr.Zero, null);
        var grenzen = new ErweiterteGrenzen { Grund = new Grundgrenzen { LimitFlags = BEENDEN_BEIM_SCHLIESSEN } };
        if (_auftrag.IsInvalid || !SetInformationJobObject(
                _auftrag, ERWEITERTE_GRENZEN, ref grenzen, Marshal.SizeOf<ErweiterteGrenzen>()))
            throw new Win32Exception(Marshal.GetLastPInvokeError());
    }

    public void Binden(Process prozess)
    {
        if (!AssignProcessToJobObject(_auftrag, prozess.SafeHandle))
            throw new Win32Exception(Marshal.GetLastPInvokeError());
    }

    public void Dispose() => _auftrag.Dispose();

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateJobObjectW(IntPtr sicherheit, string? name);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetInformationJobObject(
        SafeFileHandle auftrag, int klasse, ref ErweiterteGrenzen grenzen, int laenge);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AssignProcessToJobObject(SafeFileHandle auftrag, SafeProcessHandle prozess);

    // Der Aufbau folgt der Windows-API; gesetzt wird nur LimitFlags, die übrigen Felder müssen aber mit.
#pragma warning disable CS0649, S1144, S3459 // Felder der Windows-Struktur, die nicht belegt werden
    [StructLayout(LayoutKind.Sequential)]
    private struct Grundgrenzen
    {
        public long PerProcessUserTimeLimit;
        public long PerJobUserTimeLimit;
        public uint LimitFlags;
        public UIntPtr MinimumWorkingSetSize;
        public UIntPtr MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public UIntPtr Affinity;
        public uint PriorityClass;
        public uint SchedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ErweiterteGrenzen
    {
        public Grundgrenzen Grund;
        public ulong ReadOperationCount;
        public ulong WriteOperationCount;
        public ulong OtherOperationCount;
        public ulong ReadTransferCount;
        public ulong WriteTransferCount;
        public ulong OtherTransferCount;
        public UIntPtr ProcessMemoryLimit;
        public UIntPtr JobMemoryLimit;
        public UIntPtr PeakProcessMemoryUsed;
        public UIntPtr PeakJobMemoryUsed;
    }
#pragma warning restore CS0649, S1144, S3459
}
