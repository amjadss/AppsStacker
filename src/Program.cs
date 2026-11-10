using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;

[assembly: AssemblyTitle("Taskbar Stack")]
[assembly: AssemblyProduct("Taskbar Stack")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace TaskbarStack
{
    static class Program
    {
        static Config cfg;

        [STAThread]
        static void Main()
        {
            string exe = Assembly.GetExecutingAssembly().Location;
            // The exe's file name is the group: copy the exe under another name to get a second group.
            cfg = Config.Load(Path.GetFileNameWithoutExtension(exe));

            // Clicking the taskbar icon while the popup is open closes the popup (it loses focus)
            // and then starts us again. Treat that second start as "toggle off".
            if (ClosedJustBeforeStart()) return;

            bool created;
            Mutex mutex = new Mutex(true, "TaskbarStack_" + cfg.Group, out created);
            if (!created) return;

            Native.POINT p;
            Native.GetCursorPos(out p);

            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
            app.DispatcherUnhandledException += delegate(object s, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
            {
                e.Handled = true;
                MessageBox.Show(e.Exception.ToString(), "Taskbar Stack");
            };
            app.Run(new StackWindow(cfg, p.X, p.Y, exe));
            GC.KeepAlive(mutex);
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
