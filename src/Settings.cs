// Settings (HKCU\Software\LayoutFixer) and install / uninstall.
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

static class Settings
{
    const string KeyPath = @"Software\LayoutFixer";
    const string RunPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string RunName = "LayoutFixer";

    static object Get(string name, object def)
    {
        try
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(KeyPath))
                return k == null ? def : (k.GetValue(name) ?? def);
        }
        catch { return def; }
    }

    static void Set(string name, object value)
    {
        try { using (RegistryKey k = Registry.CurrentUser.CreateSubKey(KeyPath)) k.SetValue(name, value); }
        catch { }
    }

    public static event Action Changed;
    static void Raise() { Action h = Changed; if (h != null) h(); }

    public static string Lang
    {
        get { return (string)Get("Lang", "hy"); }
        set { Set("Lang", value); Raise(); }
    }

    public static bool DoubleCtrl
    {
        get { return (int)Get("DoubleCtrl", 1) != 0; }
        set { Set("DoubleCtrl", value ? 1 : 0); Fixer.UseDoubleCtrl = value; Raise(); }
    }

    // Off by default: pressing Shift 5 times opens Windows' Sticky Keys prompt.
    // Stored under a new name so 1.0.0 installs (where it was on) also switch to Ctrl.
    public static bool DoubleShift
    {
        get { return (int)Get("DoubleShift2", 0) != 0; }
        set { Set("DoubleShift2", value ? 1 : 0); Fixer.UseDoubleShift = value; Raise(); }
    }

    /// <summary>The key people should press, as shown in texts: "Ctrl", "Shift" or "Pause".</summary>
    public static string TriggerKey
    {
        get { return DoubleCtrl ? "Ctrl" : DoubleShift ? "Shift" : "Pause"; }
    }

    public static bool PauseKey
    {
        get { return (int)Get("PauseKey", 1) != 0; }
        set { Set("PauseKey", value ? 1 : 0); Fixer.UsePauseKey = value; }
    }

    public static bool ShowHint
    {
        get { return (int)Get("ShowHint", 1) != 0; }
        set { Set("ShowHint", value ? 1 : 0); }
    }

    public static int EnglishTarget
    {
        get { return (int)Get("EnglishTarget", Fixer.LANG_HY); }
        set { Set("EnglishTarget", value); Fixer.EnglishTargetLang = value; }
    }

    public static bool FirstRunDone
    {
        get { return (int)Get("FirstRunDone", 0) != 0; }
        set { Set("FirstRunDone", value ? 1 : 0); }
    }

    public static void ApplyToEngine()
    {
        Fixer.UseDoubleCtrl = DoubleCtrl;
        Fixer.UseDoubleShift = DoubleShift;
        Fixer.UsePauseKey = PauseKey;
        Fixer.EnglishTargetLang = EnglishTarget;
    }

    public static bool StartWithWindows
    {
        get
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunPath))
                    return k != null && k.GetValue(RunName) != null;
            }
            catch { return false; }
        }
        set
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunPath))
                {
                    if (value) k.SetValue(RunName, "\"" + Installer.InstalledExe + "\"");
                    else k.DeleteValue(RunName, false);
                }
            }
            catch { }
        }
    }

    public static void DeleteAll()
    {
        StartWithWindows = false;
        try { Registry.CurrentUser.DeleteSubKeyTree(KeyPath, false); } catch { }
    }
}

static class Installer
{
    public static string InstallDir
    {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "LayoutFixer"); }
    }

    public static string InstalledExe { get { return Path.Combine(InstallDir, "LayoutFixer.exe"); } }

    static string StartMenuShortcut
    {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "LayoutFixer.lnk"); }
    }

    public static bool IsRunningInstalled
    {
        get
        {
            try { return string.Equals(Path.GetFullPath(Application.ExecutablePath), Path.GetFullPath(InstalledExe), StringComparison.OrdinalIgnoreCase); }
            catch { return false; }
        }
    }

    public static void Install(bool startWithWindows)
    {
        Directory.CreateDirectory(InstallDir);
        Exception last = null;
        for (int i = 0; i < 20; i++) // the old copy may still be closing
        {
            try { File.Copy(Application.ExecutablePath, InstalledExe, true); last = null; break; }
            catch (Exception e) { last = e; Thread.Sleep(250); }
        }
        if (last != null) throw last;

        CreateShortcut(StartMenuShortcut, InstalledExe);
        Settings.StartWithWindows = startWithWindows;
        Settings.FirstRunDone = true;

        // remove the shortcut used by the very first test version, if any
        try
        {
            string old = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "LayoutFixer.lnk");
            if (File.Exists(old)) File.Delete(old);
        }
        catch { }
    }

    public static void Uninstall()
    {
        Settings.DeleteAll();
        try { if (File.Exists(StartMenuShortcut)) File.Delete(StartMenuShortcut); } catch { }
        if (IsRunningInstalled)
        {
            // delete the program folder a moment after we exit
            ProcessStartInfo psi = new ProcessStartInfo("cmd.exe",
                "/c ping 127.0.0.1 -n 3 >nul & rmdir /s /q \"" + InstallDir + "\"");
            psi.WindowStyle = ProcessWindowStyle.Hidden;
            psi.CreateNoWindow = true;
            Process.Start(psi);
        }
    }

    static void CreateShortcut(string lnk, string target)
    {
        try
        {
            Type t = Type.GetTypeFromProgID("WScript.Shell");
            dynamic shell = Activator.CreateInstance(t);
            dynamic s = shell.CreateShortcut(lnk);
            s.TargetPath = target;
            s.WorkingDirectory = Path.GetDirectoryName(target);
            s.Description = "LayoutFixer - fix text typed in the wrong keyboard layout";
            s.Save();
        }
        catch { }
    }
}
