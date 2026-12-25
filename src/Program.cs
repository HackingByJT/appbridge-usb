using System;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Windows.Forms;

// csc.exe does not add this. Without it .NET applies its 4.0 compatibility defaults,
// including TLS 1.0 only, and GitHub refuses the component download.
[assembly: TargetFramework(".NETFramework,Version=v4.8")]

namespace AppBridgeUsb
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            try { SetProcessDpiAwarenessContext(new IntPtr(-4)); }
            catch (EntryPointNotFoundException) { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new AppBridgeForm());
        }

        [DllImport("user32.dll")]
        private static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    }
}
