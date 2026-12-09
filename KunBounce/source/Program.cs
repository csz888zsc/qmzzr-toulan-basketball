using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace KunBounce
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] arguments)
        {
            try { Native.SetProcessDpiAwarenessContext(new IntPtr(-4)); }
            catch (EntryPointNotFoundException) { Native.SetProcessDPIAware(); }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (arguments.Length > 0 && arguments[0] == "--self-test")
                return Tests.Run(arguments.Length > 1 ? arguments[1] : "test-results.txt");
            bool smoke = arguments.Length > 0 && arguments[0] == "--smoke-test";
            bool first;
            using (Mutex mutex = new Mutex(true, smoke ? "Local\\KunBounce.SmokeTest.1" : "Local\\KunBounce.DesktopToy.1", out first))
            {
                if (!first)
                {
                    Native.PostMessage(Native.FindWindow(null, "KunBounce.Controller.1"), 0x8001, IntPtr.Zero, IntPtr.Zero);
                    return 0;
                }
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                try
                {
                    using (ToyApplication application = new ToyApplication(smoke))
                    {
                        if (smoke) SmokeTests.Attach(application, arguments.Length > 1 ? arguments[1] : AppDomain.CurrentDomain.BaseDirectory);
                        Application.Run(application);
                    }
                    return SmokeTests.Failed ? 1 : 0;
                }
                catch (Exception error)
                {
                    string file = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "error.log");
                    try { File.WriteAllText(file, error.ToString()); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                    if (!smoke) MessageBox.Show("启动遇到问题。详细信息已记录到程序旁的 error.log。\n\n" + error.Message, "坤式弹弹球", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return 1;
                }
                finally { mutex.ReleaseMutex(); }
            }
        }
    }
}
