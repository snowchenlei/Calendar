using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Snow.Calendar.Desktop.Services;

namespace Snow.Calendar.Desktop;

public static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        using SingleInstanceService singleInstance = SingleInstanceService.AcquireOrWakeExisting();
        if (!singleInstance.IsPrimaryInstance)
        {
            return;
        }

        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(_ =>
        {
            DispatcherQueueSynchronizationContext context = new(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            new App();
        });
    }
}
