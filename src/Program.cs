namespace Templator;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        // Only one copy runs. A second launch asks the running one to show its window.
        using var mutex = new Mutex(true, @"Local\Templator.SingleInstance", out bool isFirst);
        if (!isFirst)
        {
            Native.PostMessage(Native.HWND_BROADCAST, Native.WM_SHOWME, IntPtr.Zero, IntPtr.Zero);
            return;
        }

        ApplicationConfiguration.Initialize();
        bool startHidden = args.Contains("--tray", StringComparer.OrdinalIgnoreCase);
        Application.Run(new TrayApp(startHidden));
    }
}
