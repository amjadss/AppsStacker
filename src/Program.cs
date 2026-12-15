using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;

[assembly: AssemblyTitle("Taskbar Stack")]
[assembly: AssemblyDescription("One taskbar icon that opens the apps you choose")]
[assembly: AssemblyProduct("Taskbar Stack")]
[assembly: AssemblyCompany("Amjad Alsulaimani")]
[assembly: AssemblyCopyright("Developed by Amjad Alsulaimani - github.com/amjadss/TaskbarStack")]
[assembly: AssemblyVersion("1.2.0.0")]
[assembly: AssemblyFileVersion("1.2.0.0")]

namespace TaskbarStack
{
    static class Program
    {
        static Config cfg;

        // Set when a group deletes itself, so that closing does not write its settings back.
        public static bool GroupDeleted;

        [STAThread]
        static int Main(string[] args)
        {
            string exe = Assembly.GetExecutingAssembly().Location;

            // Helper modes, started by this program itself.
            if (args.Length >= 2 && args[0] == "--pin")
            {
                Installer.PinFromHelper(args[1]);
                return 0;
            }
            if (args.Length >= 1 && args[0] == "--install-files") return Installer.InstallFiles(exe);
            if (args.Length >= 2 && args[0] == "--remove-files")
            {
                int pid;
                int.TryParse(args[1], out pid);
                L.Load();
                string done = L.T("uninstall_done");
                Installer.RemoveProgramFiles(pid);
                MessageBox.Show(done, AppInfo.Name);
                Installer.DeleteLater(exe);   // the temporary copy removes itself last
                return 0;
            }

            L.Load();
            if (Array.IndexOf(args, "--uninstall") >= 0) return Uninstall();

            bool wantNew = Array.IndexOf(args, "--new") >= 0;
            bool openPicker = Array.IndexOf(args, "--setup") >= 0;

            // The exe's file name is the group: every group is a copy of this program under its own name.
            string name = Path.GetFileNameWithoutExtension(exe);
            cfg = Config.Load(name);

            if (wantNew)
            {
                Run(new SetupWindow(Installer.SourceExe(exe)));
                return 0;
            }
            if (Installer.IsMainExe(exe))
            {
                // The installed program: the place to see, create and delete groups.
                Run(new ManagerWindow(exe));
                return 0;
            }
            bool isGroup = Installer.IsGroupCopy(exe) || (name != "TaskbarStack" && File.Exists(cfg.ConfigPath));
            if (!isGroup)
            {
                // A fresh download: offer to install it.
                Run(new InstallWindow(exe));
                return 0;
            }

            // Clicking the taskbar icon while the popup is open closes the popup (it loses focus)
            // and then starts us again. Treat that second start as "toggle off".
            if (!openPicker && ClosedJustBeforeStart()) return 0;

            bool created;
            Mutex mutex = new Mutex(true, "TaskbarStack_" + cfg.Group, out created);
            if (!created) return 0;

            Native.POINT p;
            Native.GetCursorPos(out p);
            Run(new StackWindow(cfg, p.X, p.Y, exe, openPicker));
            GC.KeepAlive(mutex);
            return 0;
        }

        static int Uninstall()
        {
            if (MessageBox.Show(L.T("uninstall_confirm"), AppInfo.Name, MessageBoxButton.YesNo, MessageBoxImage.Warning)
                != MessageBoxResult.Yes) return 0;

            if (File.Exists(Installer.MainExe))
            {
                // Program Files needs administrator rights, and a running program cannot delete
                // itself: a temporary copy does it once this process has exited. Ask first, so
                // that declining the prompt leaves everything untouched.
                string temp = Path.Combine(Path.GetTempPath(), "TaskbarStack-uninstall.exe");
                bool started = false;
                try
                {
                    File.Copy(Installer.MainExe, temp, true);
                    started = Installer.RunElevated(temp, "--remove-files " + Process.GetCurrentProcess().Id, false);
                }
                catch { }
                if (!started)
                {
                    MessageBox.Show(L.T("uninstall_cancelled"), AppInfo.Name);
                    return 1;
                }
                Installer.RemoveUserData();
                return 0;
            }

            Installer.RemoveUserData();
            MessageBox.Show(L.T("uninstall_done"), AppInfo.Name);
            return 0;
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
            if (GroupDeleted) return;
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
