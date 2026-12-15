using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace AppsStacker
{
    [ComImport]
    [Guid("00021401-0000-0000-C000-000000000046")]
    class ShellLinkObject
    {
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("000214F9-0000-0000-C000-000000000046")]
    interface IShellLinkW
    {
        [PreserveSig]
        int GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int max, IntPtr findData, int flags);
        void GetIDList(out IntPtr pidl);
        void SetIDList(IntPtr pidl);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder name, int max);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string name);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder dir, int max);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string dir);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder args, int max);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
        void GetHotkey(out short hotkey);
        void SetHotkey(short hotkey);
        void GetShowCmd(out int showCmd);
        void SetShowCmd(int showCmd);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder iconPath, int max, out int index);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string iconPath, int index);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string relativePath, int reserved);
        void Resolve(IntPtr hwnd, int flags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
    }

    // Reads and writes .lnk files through the Unicode shell interface. The scripting
    // shortcut object is not used because it rejects names outside the system's
    // legacy code page, such as an Arabic group name on an English Windows.
    static class Shortcut
    {
        public static void Create(string lnk, string target, string args, string workingDir, string description)
        {
            IShellLinkW link = (IShellLinkW)new ShellLinkObject();
            try
            {
                link.SetPath(target);
                link.SetArguments(args ?? "");
                link.SetWorkingDirectory(workingDir ?? "");
                link.SetDescription(description ?? "");
                link.SetIconLocation(target, 0);
                ((IPersistFile)link).Save(lnk, true);
            }
            finally { Marshal.ReleaseComObject(link); }
        }

        // The file a shortcut points at, or null when it has none (a Store app) or cannot be read.
        public static string Target(string lnk)
        {
            IShellLinkW link = null;
            try
            {
                link = (IShellLinkW)new ShellLinkObject();
                ((IPersistFile)link).Load(lnk, 0);
                StringBuilder sb = new StringBuilder(1024);
                if (link.GetPath(sb, sb.Capacity, IntPtr.Zero, 0) != 0) return null;
                return sb.Length == 0 ? null : sb.ToString();
            }
            catch { return null; }
            finally { if (link != null) Marshal.ReleaseComObject(link); }
        }

        public static bool SetIcon(string lnk, string iconFile)
        {
            IShellLinkW link = null;
            try
            {
                link = (IShellLinkW)new ShellLinkObject();
                ((IPersistFile)link).Load(lnk, 2 /* read and write */);
                link.SetIconLocation(iconFile, 0);
                ((IPersistFile)link).Save(lnk, true);
                return true;
            }
            catch { return false; }
            finally { if (link != null) Marshal.ReleaseComObject(link); }
        }
    }
}
