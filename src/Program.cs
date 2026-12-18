// LayoutFixer entry point.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("LayoutFixer")]
[assembly: AssemblyProduct("LayoutFixer")]
[assembly: AssemblyDescription("Fixes text typed in the wrong keyboard layout (Armenian / English / Russian)")]
[assembly: AssemblyCopyright("Copyright © 2026 David Stepanian. MIT License.")]
[assembly: AssemblyCompany("David Stepanian")]
[assembly: AssemblyVersion("1.1.1.0")]
[assembly: AssemblyFileVersion("1.1.1.0")]
[assembly: AssemblyInformationalVersion("1.1.1")]

static class Program
{
    public const string VersionText = "1.1.1";
    public static TrayApp Tray;

    static Mutex mutex;
    static EventWaitHandle showEvent, quitEvent;

    [STAThread]
    static int Main(string[] args)
    {
        // build / test helpers
        if (args.Length >= 2 && args[0] == "--make-icon") { Ui.WriteIco(args[1]); return 0; }
        if (args.Length >= 2 && args[0] == "--dump")
        {
            Fixer.LoadLayouts();
            File.WriteAllText(args[1], Fixer.DumpLayouts(), Encoding.UTF8);
            return 0;
        }
        if (args.Length >= 2 && args[0] == "--map-json") // EN <-> HY pairs by physical key, for the web demo
        {
            Fixer.LoadLayouts();
            LayoutMap en = Fixer.FindLang(Fixer.LANG_EN), hy = Fixer.FindLang(Fixer.LANG_HY);
            StringBuilder js = new StringBuilder("[");
            foreach (int key in en.KeyToChar.Keys)
            {
                char a = en.KeyToChar[key], b;
                if ((key & (1 << 9)) != 0 || !hy.TryGet(key, out b) || a == b) continue;
                js.Append(js.Length > 1 ? "," : "").Append("[\"").Append(a == '"' || a == '\\' ? "\\" + a : a.ToString())
                  .Append("\",\"").Append(b == '"' || b == '\\' ? "\\" + b : b.ToString()).Append("\"]");
            }
            File.WriteAllText(args[1], js.Append("]").ToString(), new UTF8Encoding(false));
            return 0;
        }
        if (args.Length >= 3 && args[0] == "--test")
        {
            Fixer.LoadLayouts();
            StringBuilder sb = new StringBuilder();
            foreach (string line in File.ReadAllLines(args[1], Encoding.UTF8))
            {
                string once = Fixer.ConvertText(line);
                string twice = Fixer.ConvertText(once);
                sb.AppendLine(line + "  =>  " + once + "  =>  " + twice + (twice == line ? "  [round-trip OK]" : "  [round-trip DIFFERS]"));
            }
            File.WriteAllText(args[2], sb.ToString(), Encoding.UTF8);
            return 0;
        }

        Native.SetProcessDPIAware();
        using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) Ui.Scale = g.DpiX / 96f;

        // --snap <welcome|install|settings> <out.png> [hy|en] : renders a window to an image (for checking the layout)
        if (args.Length >= 3 && args[0] == "--snap")
        {
            Fixer.LoadLayouts();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Length >= 4) Settings.Lang = args[3];
            Form f = args[1] == "settings" ? (Form)new SettingsForm() : new WelcomeForm(args[1] == "install");
            f.StartPosition = FormStartPosition.Manual;
            f.Location = new Point(-10000, -10000);
            f.ShowInTaskbar = false;
            f.Show();
            Application.DoEvents();
            using (Bitmap b = new Bitmap(f.Width, f.Height))
            {
                f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height));
                b.Save(args[2], System.Drawing.Imaging.ImageFormat.Png);
            }
            f.Close();
            return 0;
        }

        bool installMode = !Installer.IsRunningInstalled && !HasArg(args, "--portable");
        bool justInstalled = HasArg(args, "--installed");

        // --side-by-side (developer testing): run next to an installed copy without touching it
        string suffix = HasArg(args, "--side-by-side") ? "_Test" : "";
        if (suffix.Length > 0) installMode = false;

        bool created;
        mutex = new Mutex(true, "LayoutFixer_SingleInstance" + suffix, out created);
        showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "LayoutFixer_Show" + suffix);
        quitEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "LayoutFixer_Quit" + suffix);
        if (!created)
        {
            if (installMode)
            {
                // a new download is being run: close the running copy so it can be replaced
                quitEvent.Set();
                try { created = mutex.WaitOne(5000); }
                catch (AbandonedMutexException) { created = true; }
                if (!created) return 0;
            }
            else
            {
                showEvent.Set(); // already running: just open its settings
                return 0;
            }
        }

        Fixer.LoadLayouts();
        Settings.ApplyToEngine();
        if (suffix.Length > 0)
        {
            // test copy: listen to double Shift only, so it never collides with an installed copy (Ctrl/Pause)
            Fixer.UseDoubleCtrl = false; Fixer.UsePauseKey = false; Fixer.UseDoubleShift = true;
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "--log") Fixer.LogPath = args[i + 1];
        }

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Fixer.InstallHooks();

        Tray = new TrayApp(installMode, justInstalled);
        ThreadPool.RegisterWaitForSingleObject(showEvent, delegate
        {
            try { Ui.Invoker.BeginInvoke((Action)delegate { Tray.ShowSettings(); }); } catch { }
        }, null, -1, false);
        ThreadPool.RegisterWaitForSingleObject(quitEvent, delegate
        {
            try { Ui.Invoker.BeginInvoke((Action)delegate { Tray.Quit(); }); } catch { }
        }, null, -1, false);

        Application.Run(Tray);
        Fixer.RemoveHooks();
        ReleaseMutex();
        return 0;
    }

    static bool HasArg(string[] args, string a)
    {
        foreach (string s in args) if (string.Equals(s, a, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    static void ReleaseMutex()
    {
        if (mutex == null) return;
        try { mutex.ReleaseMutex(); } catch { }
        mutex.Dispose();
        mutex = null;
    }

    public static void LaunchInstalledAndExit()
    {
        Fixer.RemoveHooks();
        ReleaseMutex();
        try { Process.Start(Installer.InstalledExe, "--installed"); } catch { }
        Application.ExitThread();
    }
}
