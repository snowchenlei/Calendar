using Snow.Calendar.Desktop.Interop;

namespace Snow.Calendar.Desktop.Services;

/// <summary>
/// 单实例进程互斥与二次启动唤醒服务。
/// </summary>
public sealed class SingleInstanceService : IDisposable
{
    private const string MutexName = @"Local\Snow.Calendar.Desktop.SingleInstance";

    private readonly Mutex _mutex;
    private readonly bool _ownsMutex;
    private bool _disposed;

    private SingleInstanceService(Mutex mutex, bool ownsMutex)
    {
        _mutex = mutex;
        _ownsMutex = ownsMutex;
    }

    public bool IsPrimaryInstance => _ownsMutex;

    public static SingleInstanceService AcquireOrWakeExisting()
    {
        Mutex mutex = new(initiallyOwned: false, MutexName);
        bool ownsMutex;
        try
        {
            ownsMutex = mutex.WaitOne(0, exitContext: false);
        }
        catch (AbandonedMutexException)
        {
            ownsMutex = true;
        }

        if (!ownsMutex)
        {
            SignalExistingInstance();
        }

        return new SingleInstanceService(mutex, ownsMutex);
    }

    private static void SignalExistingInstance()
    {
        uint wakeMessage = NativeMethods.RegisterWindowMessageW(TrayIconService.WakeUpMessageName);
        if (wakeMessage == 0)
        {
            return;
        }

        NativeMethods.AllowSetForegroundWindow(NativeMethods.ASFW_ANY);

        for (int attempt = 0; attempt < 15; attempt++)
        {
            IntPtr existingHwnd = NativeMethods.FindWindowW(TrayIconService.TrayWindowClassName, null);
            if (existingHwnd != IntPtr.Zero)
            {
                _ = NativeMethods.GetWindowThreadProcessId(existingHwnd, out uint existingPid);
                if (existingPid != 0)
                {
                    NativeMethods.AllowSetForegroundWindow(existingPid);
                }

                NativeMethods.PostMessageW(existingHwnd, wakeMessage, IntPtr.Zero, IntPtr.Zero);
                return;
            }

            Thread.Sleep(40);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_ownsMutex)
        {
            try
            {
                _mutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
            }
        }

        _mutex.Dispose();
    }
}
