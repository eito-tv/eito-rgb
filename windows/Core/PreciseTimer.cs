using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace EitoRgb.Core;

/// <summary>
/// Esperas de pocos milisegundos con el temporizador de alta resolución de Windows. No acelera el reloj
/// de todo el sistema, que gastaría más batería.
/// </summary>
sealed class PreciseTimer : IDisposable
{
    const uint HighResolution = 2, AllAccess = 0x1F0003;
    readonly EventWaitHandle? _timer;

    public PreciseTimer()
    {
        var handle = CreateWaitableTimerEx(0, null, HighResolution, AllAccess);
        if (handle.IsInvalid) handle.Dispose();
        else _timer = new EventWaitHandle(false, EventResetMode.AutoReset) { SafeWaitHandle = handle };
    }

    public void Wait(TimeSpan time)
    {
        if (time <= TimeSpan.Zero) return;
        var due = -time.Ticks;
        if (_timer is not null && SetWaitableTimer(_timer.SafeWaitHandle, in due, 0, 0, 0, false)) _timer.WaitOne();
        else Thread.Sleep(time);
    }

    public static void Sleep(TimeSpan time)
    {
        using var timer = new PreciseTimer();
        timer.Wait(time);
    }

    public void Dispose() => _timer?.Dispose();

    [DllImport("kernel32.dll", EntryPoint = "CreateWaitableTimerExW", CharSet = CharSet.Unicode)]
    static extern SafeWaitHandle CreateWaitableTimerEx(nint security, string? name, uint flags, uint access);
    [DllImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool SetWaitableTimer(SafeWaitHandle timer, in long due, int period, nint routine, nint argument, [MarshalAs(UnmanagedType.Bool)] bool resume);
}
