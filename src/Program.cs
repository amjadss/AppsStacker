using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;

[assembly: AssemblyTitle("Taskbar Stack")]
[assembly: AssemblyDescription("One taskbar icon that opens the apps you choose")]
[assembly: AssemblyProduct("Taskbar Stack")]
[assembly: AssemblyCompany("Amjad")]
[assembly: AssemblyCopyright("Developed by Amjad - github.com/amjadss/TaskbarStack")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]

namespace TaskbarStack
{
    static class Program
    {
        static Config cfg;

        [STAThread]
        static void Main(string[] args)
        {
            string exe = Assembly.GetExecutingAssembly().Location;

            // Helper mode used by the setup window (see Installer.TryPin).
            if (args.Length >= 2 && args[0] == "--pin")
            {
                Installer.PinFromHelper(args[1]);
                return;
            }

            L.Load();
            bool wantNew = Array.IndexOf(args, "--new") >= 0;
            bool openPicker = Array.IndexOf(args, "--setup") >= 0;

            // The exe's file name is the group: every shortcut is a copy of this program under its own name.
            cfg = Config.Load(Path.GetFileNameWithoutExtension(exe));

            // A copy that is neither installed nor already set up is the installer itself.
            bool isGroup = File.Exists(cfg.ConfigPath) || Installer.IsInstalledCopy(exe);
            if (wantNew || !isGroup)
            {
                Run(new SetupWindow(exe));
                return;
            }

            // Clicking the taskbar icon while the popup is open closes the popup (it loses focus)
            // and then starts us again. Treat that second start as "toggle off".
            if (!openPicker && ClosedJustBeforeStart()) return;

            bool created;
            Mutex mutex = new Mutex(true, "TaskbarStack_" + cfg.Group, out created);
            if (!created) return;

            Native.POINT p;
            Native.GetCursorPos(out p);
            Run(new StackWindow(cfg, p.X, p.Y, exe, openPicker));
            GC.KeepAlive(mutex);
        }

        static void Run(Window window)
        {
            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
            app.DispatcherUnhandledException += delegate(object s, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
            {
                e.Handled = true;
                MessageBox.Show(e.Exception.ToString(), AppInfo.Name);
            };
            app.Run(window);
        }

        public static void MarkClosedByFocusLoss()
        {
            try
            {
                Directory.CreateDirectory(cfg.Dir);
                File.WriteAllText(cfg.LastClosePath, DateTime.UtcNow.Ticks.ToString());
            }
            catch { }
        }

        static bool ClosedJustBeforeStart()
        {
            try
            {
                if (!File.Exists(cfg.LastClosePath)) return false;
                long ticks = long.Parse(File.ReadAllText(cfg.LastClosePath).Trim());
                File.Delete(cfg.LastClosePath);
                DateTime closed = new DateTime(ticks, DateTimeKind.Utc);
                DateTime started = Process.GetCurrentProcess().StartTime.ToUniversalTime();
                double ms = (started - closed).TotalMilliseconds;
                return ms > -200 && ms < 700;
            }
            catch { return false; }
        }
    }
}
