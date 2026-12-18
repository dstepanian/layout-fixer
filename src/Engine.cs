// LayoutFixer engine: keyboard hook, layout maps, conversion.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

static class Native
{
    public delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    public struct KBDLLHOOKSTRUCT { public uint vkCode; public uint scanCode; public uint flags; public uint time; public IntPtr dwExtraInfo; }

    [StructLayout(LayoutKind.Sequential)]
    public struct MOUSEINPUT { public int dx; public int dy; public uint mouseData; public uint dwFlags; public uint time; public IntPtr dwExtraInfo; }

    [StructLayout(LayoutKind.Sequential)]
    public struct KEYBDINPUT { public ushort wVk; public ushort wScan; public uint dwFlags; public uint time; public IntPtr dwExtraInfo; }

    [StructLayout(LayoutKind.Explicit)]
    public struct InputUnion { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }

    [StructLayout(LayoutKind.Sequential)]
    public struct INPUT { public uint type; public InputUnion u; }

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    public struct GUITHREADINFO
    {
        public uint cbSize; public uint flags;
        public IntPtr hwndActive, hwndFocus, hwndCapture, hwndMenuOwner, hwndMoveSize, hwndCaret;
        public RECT rcCaret;
    }

    [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint threadId);
    [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr hhk);
    [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
    [DllImport("kernel32.dll")] public static extern IntPtr GetModuleHandle(string name);
    [DllImport("user32.dll")] public static extern int GetKeyboardLayoutList(int nBuff, [Out] IntPtr[] list);
    [DllImport("user32.dll")] public static extern IntPtr GetKeyboardLayout(uint threadId);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll")] public static extern uint MapVirtualKeyEx(uint code, uint mapType, IntPtr hkl);
    [DllImport("user32.dll")]
    public static extern int ToUnicodeEx(uint vk, uint sc, byte[] state, [Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder buf, int cch, uint flags, IntPtr hkl);
    [DllImport("user32.dll", SetLastError = true)] public static extern uint SendInput(uint n, INPUT[] inputs, int size);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")] public static extern short GetKeyState(int vk);
    [DllImport("user32.dll")] public static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")] public static extern bool GetGUIThreadInfo(uint threadId, ref GUITHREADINFO info);
    [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr hWnd, ref POINT p);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
}

class LayoutMap
{
    public IntPtr Hkl;
    public int Lang;
    // key code = scanCode | shift << 8 | caps << 9
    public Dictionary<int, char> KeyToChar = new Dictionary<int, char>();
    public Dictionary<char, int> CharToKey = new Dictionary<char, int>();

    public bool IsEnglish { get { return (Lang & 0x3FF) == 0x09; } }

    public string ShortName
    {
        get
        {
            switch (Lang & 0x3FF)
            {
                case 0x09: return "ENG";
                case 0x2B: return "ՀԱՅ";
                case 0x19: return "РУС";
            }
            try { return new System.Globalization.CultureInfo(Lang).TwoLetterISOLanguageName.ToUpper(); }
            catch { return "?"; }
        }
    }

    public static LayoutMap Build(IntPtr hkl)
    {
        LayoutMap m = new LayoutMap();
        m.Hkl = hkl;
        m.Lang = (int)(hkl.ToInt64() & 0xFFFF);
        StringBuilder sb = new StringBuilder(8);
        for (int caps = 0; caps <= 1; caps++)
        for (int shift = 0; shift <= 1; shift++)
        for (uint sc = 0x02; sc <= 0x58; sc++)
        {
            uint vk = Native.MapVirtualKeyEx(sc, 1 /* VSC_TO_VK */, hkl);
            if (vk == 0 || vk == 0x08 || vk == 0x09 || vk == 0x0D || vk == 0x1B) continue;
            if (vk >= 0x60 && vk <= 0x6F) continue; // numpad handled separately
            byte[] state = new byte[256];
            if (shift == 1) { state[0x10] = 0x80; state[0xA0] = 0x80; }
            if (caps == 1) state[0x14] = 0x01;
            sb.Length = 0;
            int n = Native.ToUnicodeEx(vk, sc, state, sb, 8, 4 /* don't change kbd state */, hkl);
            if (n != 1) continue;
            char c = sb[0];
            if (char.IsControl(c)) continue;
            int key = (int)sc | (shift << 8) | (caps << 9);
            m.KeyToChar[key] = c;
            if (!m.CharToKey.ContainsKey(c)) m.CharToKey[c] = key;
        }
        return m;
    }

    public bool TryGet(int key, out char c)
    {
        if (KeyToChar.TryGetValue(key, out c)) return true;
        if (KeyToChar.TryGetValue(key & ~(1 << 9), out c)) return true; // caps lock not used by this key
        return false;
    }
}

/// <summary>What a fix did, for the hint text.</summary>
enum FixKind
{
    Replaced,       // typed or selected text was replaced in place
    CopiedReadOnly, // selected text couldn't be edited: the fixed text is on the clipboard
    Clipboard       // the copied text on the clipboard was fixed
}

static class Fixer
{
    public const int LANG_EN = 0x0409, LANG_HY = 0x042B, LANG_RU = 0x0419;
    static readonly IntPtr MAGIC = new IntPtr(0x4C46); // marks our own injected keys

    static readonly Dictionary<long, LayoutMap> Maps = new Dictionary<long, LayoutMap>();
    static readonly object Lock = new object();

    // typed-key buffer (negative value = literal char, e.g. numpad)
    static readonly List<int> Buf = new List<int>();
    static IntPtr BufLayout = IntPtr.Zero;
    static IntPtr BufWnd = IntPtr.Zero;

    static bool shiftDown, ctrlDown, tapValid;
    static int tapKind, lastTapKind, lastTapUp;
    static volatile bool busy;

    // options
    public static volatile bool Enabled = true;
    public static volatile bool UseDoubleCtrl = true;
    public static volatile bool UseDoubleShift = false; // off by default: 5 x Shift opens Windows' Sticky Keys prompt
    public static volatile bool UsePauseKey = true;
    public static int EnglishTargetLang = LANG_HY;

    /// <summary>Called on a worker thread after a fix: (from, to, screen point near the caret).</summary>
    public static Action<LayoutMap, LayoutMap, Point, FixKind> Fixed;

    static IntPtr kbHook, mouseHook;
    static Native.HookProc kbProc, mouseProc; // keep delegates alive

    // ---------- layouts ----------
    public static void LoadLayouts()
    {
        IntPtr[] list = new IntPtr[32];
        int n = Native.GetKeyboardLayoutList(list.Length, list);
        for (int i = 0; i < n; i++) GetMap(list[i]);
    }

    static LayoutMap GetMap(IntPtr hkl)
    {
        if (hkl == IntPtr.Zero) return null;
        LayoutMap m;
        lock (Lock)
        {
            if (!Maps.TryGetValue(hkl.ToInt64(), out m)) { m = LayoutMap.Build(hkl); Maps[hkl.ToInt64()] = m; }
        }
        return m;
    }

    public static LayoutMap FindLang(int lang)
    {
        lock (Lock)
        {
            foreach (LayoutMap m in Maps.Values) if (m.Lang == lang) return m;
            foreach (LayoutMap m in Maps.Values) if ((m.Lang & 0x3FF) == (lang & 0x3FF)) return m;
        }
        return null;
    }

    public static bool HasLang(int lang) { return FindLang(lang) != null; }

    static LayoutMap PickTarget(LayoutMap from)
    {
        if (from == null) return null;
        if (from.IsEnglish) return FindLang(EnglishTargetLang) ?? FindLang(LANG_HY) ?? FindLang(LANG_RU);
        return FindLang(LANG_EN);
    }

    static IntPtr ForegroundLayout()
    {
        uint pid;
        uint tid = Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out pid);
        return Native.GetKeyboardLayout(tid);
    }

    // ---------- hooks ----------
    public static void InstallHooks()
    {
        kbProc = KbProc; mouseProc = MouseProc;
        IntPtr mod = Native.GetModuleHandle(null);
        kbHook = Native.SetWindowsHookEx(13 /* WH_KEYBOARD_LL */, kbProc, mod, 0);
        mouseHook = Native.SetWindowsHookEx(14 /* WH_MOUSE_LL */, mouseProc, mod, 0);
    }

    public static void RemoveHooks()
    {
        if (kbHook != IntPtr.Zero) { Native.UnhookWindowsHookEx(kbHook); kbHook = IntPtr.Zero; }
        if (mouseHook != IntPtr.Zero) { Native.UnhookWindowsHookEx(mouseHook); mouseHook = IntPtr.Zero; }
    }

    static bool Pressed(int vk) { return (Native.GetAsyncKeyState(vk) & 0x8000) != 0; }

    static void Reset() { lock (Lock) { Buf.Clear(); } }

    static IntPtr MouseProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int msg = wParam.ToInt32();
            if (msg == 0x201 || msg == 0x204 || msg == 0x207) // L/R/M button down
            {
                Reset(); tapValid = false; lastTapUp = 0;
            }
            else if (msg == 0x20A || msg == 0x20E) // wheel (e.g. Ctrl+scroll to zoom) is not a tap
            {
                tapValid = false; lastTapUp = 0;
            }
        }
        return Native.CallNextHookEx(mouseHook, nCode, wParam, lParam);
    }

    static IntPtr KbProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            Native.KBDLLHOOKSTRUCT k = (Native.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.KBDLLHOOKSTRUCT));
            if (k.dwExtraInfo != MAGIC)
            {
                try { HandleKey(wParam.ToInt32(), k); } catch { }
            }
        }
        return Native.CallNextHookEx(kbHook, nCode, wParam, lParam);
    }

    static void HandleKey(int msg, Native.KBDLLHOOKSTRUCT k)
    {
        bool down = msg == 0x100 || msg == 0x104;
        bool up = msg == 0x101 || msg == 0x105;
        int vk = (int)k.vkCode;

        // ---- double-tap detection for Ctrl and Shift (a tap = press and release with no other key) ----
        int kind = 0; // 1 = Shift, 2 = Ctrl
        if (vk == 0x10 || vk == 0xA0 || vk == 0xA1) kind = 1;
        else if (vk == 0x11 || vk == 0xA2 || vk == 0xA3)
        {
            // AltGr sends a fake left Ctrl (scan code with bit 0x200): never a tap
            if ((k.scanCode & 0x200) != 0) { tapValid = false; lastTapUp = 0; return; }
            kind = 2;
        }

        if (kind != 0)
        {
            if (down)
            {
                bool wasDown = kind == 1 ? shiftDown : ctrlDown;
                if (!wasDown)
                {
                    if (kind == 1) shiftDown = true; else ctrlDown = true;
                    if (lastTapKind != kind) lastTapUp = 0;
                    tapKind = kind;
                    bool others = kind == 1 ? (Pressed(0x11) || Pressed(0x12) || Pressed(0x5B) || Pressed(0x5C))
                                            : (Pressed(0x10) || Pressed(0x12) || Pressed(0x5B) || Pressed(0x5C));
                    tapValid = !others;
                }
            }
            else if (up)
            {
                if (kind == 1) shiftDown = false; else ctrlDown = false;
                bool enabled = kind == 1 ? UseDoubleShift : UseDoubleCtrl;
                if (tapValid && tapKind == kind && enabled)
                {
                    int now = Environment.TickCount;
                    if (lastTapUp != 0 && lastTapKind == kind && now - lastTapUp < 400) { lastTapUp = 0; Trigger(); }
                    else { lastTapUp = now; lastTapKind = kind; }
                }
                else lastTapUp = 0;
                tapValid = false;
            }
            return;
        }

        if (!down) return;
        tapValid = false; lastTapUp = 0;

        if (vk == 0x13) { if (UsePauseKey) Trigger(); return; } // Pause/Break

        // modifiers and lock keys don't affect the buffer
        if (vk == 0x11 || vk == 0x12 || (vk >= 0xA2 && vk <= 0xA5) || vk == 0x5B || vk == 0x5C || vk == 0x14 || vk == 0x90 || vk == 0x91)
            return;

        // shortcuts (Ctrl/Alt/Win + key) end the current typing run
        if (Pressed(0x11) || Pressed(0x12) || Pressed(0x5B) || Pressed(0x5C)) { Reset(); return; }

        IntPtr fg = Native.GetForegroundWindow();
        lock (Lock)
        {
            if (fg != BufWnd) { Buf.Clear(); BufWnd = fg; }

            if (vk == 0x08) { if (Buf.Count > 0) Buf.RemoveAt(Buf.Count - 1); return; }

            char lit = NumpadChar(vk);
            if (lit != '\0') { Buf.Add(-(int)lit); return; }

            if ((k.flags & 1) != 0) { Buf.Clear(); return; } // extended keys: arrows, Home, Delete...

            IntPtr hkl = ForegroundLayout();
            LayoutMap m = GetMap(hkl);
            bool shift = Pressed(0x10);
            bool caps = (Native.GetKeyState(0x14) & 1) != 0;
            int key = (int)(k.scanCode & 0xFF) | (shift ? 1 << 8 : 0) | (caps ? 1 << 9 : 0);
            char c;
            if (m == null || !m.KeyToChar.TryGetValue(key, out c)) { Buf.Clear(); return; }

            bool hasKeys = false;
            foreach (int b in Buf) if (b >= 0) { hasKeys = true; break; }
            if (hasKeys && BufLayout != hkl) Buf.Clear();
            BufLayout = hkl;
            Buf.Add(key);
            if (Buf.Count > 400) Buf.RemoveAt(0);
        }
    }

    static char NumpadChar(int vk)
    {
        if (vk >= 0x60 && vk <= 0x69) return (char)('0' + vk - 0x60);
        switch (vk)
        {
            case 0x6A: return '*';
            case 0x6B: return '+';
            case 0x6D: return '-';
            case 0x6F: return '/';
        }
        return '\0';
    }

    // ---------- conversion ----------
    static void Trigger()
    {
        if (!Enabled || busy) return;
        busy = true;
        List<int> keys; IntPtr fromHkl; IntPtr wnd;
        lock (Lock) { keys = new List<int>(Buf); fromHkl = BufLayout; wnd = Native.GetForegroundWindow(); }

        bool anyKey = false;
        foreach (int b in keys) if (b >= 0) { anyKey = true; break; }

        Thread t = new Thread(delegate ()
        {
            try
            {
                if (anyKey) RetypeBuffer(keys, fromHkl, wnd);
                else ConvertSelection(wnd);
            }
            catch { }
            finally { busy = false; }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.IsBackground = true;
        t.Start();
    }

    static void RetypeBuffer(List<int> keys, IntPtr fromHkl, IntPtr wnd)
    {
        LayoutMap from = GetMap(fromHkl);
        LayoutMap to = PickTarget(from);
        if (from == null || to == null) return;

        StringBuilder sb = new StringBuilder();
        foreach (int key in keys)
        {
            char c;
            if (key < 0) sb.Append((char)(-key));
            else if (to.TryGet(key, out c)) sb.Append(c);
            else if (from.TryGet(key, out c)) sb.Append(c);
        }

        WaitModifiersReleased();
        SendBackspaces(keys.Count);
        SendText(sb.ToString());
        SwitchLayout(wnd, to.Hkl);

        lock (Lock)
        {
            if (Buf.Count == keys.Count) BufLayout = to.Hkl; // next trigger flips it back
        }
        Notify(from, to, wnd, FixKind.Replaced);
    }

    public static string ConvertText(string text)
    {
        LayoutMap f, t;
        return ConvertText(text, out f, out t);
    }

    public static string ConvertText(string text, out LayoutMap from, out LayoutMap to)
    {
        from = null; to = null;
        int hy = 0, ru = 0, la = 0;
        foreach (char ch in text)
        {
            int s = Script(ch);
            if (s == 1) hy++; else if (s == 2) ru++; else if (s == 3) la++;
        }
        int src;
        if (hy >= ru && hy >= la && hy > 0) src = 1;
        else if (ru >= la && ru > 0) src = 2;
        else if (la > 0) src = 3;
        else return text;

        from = FindLang(src == 1 ? LANG_HY : src == 2 ? LANG_RU : LANG_EN);
        to = PickTarget(from);
        if (from == null || to == null) { from = null; to = null; return text; }

        StringBuilder sb = new StringBuilder(text.Length);
        foreach (char ch in text)
        {
            int s = Script(ch);
            int key; char outc;
            if (s != 0 && s != src) sb.Append(ch); // letter of another script - leave it
            else if (from.CharToKey.TryGetValue(ch, out key) && to.TryGet(key, out outc)) sb.Append(outc);
            else sb.Append(ch);
        }
        return sb.ToString();
    }

    // 1 = Armenian, 2 = Cyrillic, 3 = Latin, 0 = not a letter
    static int Script(char c)
    {
        if (!char.IsLetter(c)) return 0;
        if ((c >= 0x0531 && c <= 0x058F) || (c >= 0xFB13 && c <= 0xFB17)) return 1;
        if (c >= 0x0400 && c <= 0x04FF) return 2;
        if (c < 0x0250) return 3;
        return 0;
    }

    /// <summary>
    /// Waits while still answering window messages. Once we have put something on the clipboard,
    /// Windows makes this thread its owner, and another app's Ctrl+C has to wait for us to reply.
    /// </summary>
    static void PumpSleep(int ms)
    {
        int end = Environment.TickCount + ms;
        while (Environment.TickCount - end < 0) { Application.DoEvents(); Thread.Sleep(10); }
    }

    /// <summary>Copies with Ctrl+C and returns the copied text, or null if nothing was copied.</summary>
    static string CopySelection(out bool emptySelectionCopy) { return CopySelection(out emptySelectionCopy, 700); }

    static string CopySelection(out bool emptySelectionCopy, int timeoutMs)
    {
        emptySelectionCopy = false;
        uint seq = Native.GetClipboardSequenceNumber();
        SendCtrl(0x43); // Ctrl+C
        int waited = 0;
        while (Native.GetClipboardSequenceNumber() == seq && waited < timeoutMs) { PumpSleep(20); waited += 20; }
        PumpSleep(30); // let the app finish writing
        if (Native.GetClipboardSequenceNumber() == seq) return null; // nothing selected

        string text = null;
        bool empty = false;
        Retry(delegate
        {
            IDataObject d = Clipboard.GetDataObject();
            if (d == null) return;
            if (d.GetDataPresent(DataFormats.UnicodeText)) text = (string)d.GetData(DataFormats.UnicodeText);
            // VS Code copies the whole line when nothing is selected - that's not a selection
            if (d.GetDataPresent("vscode-editor-data"))
            {
                object o = d.GetData("vscode-editor-data");
                string json = o is MemoryStream ? Encoding.UTF8.GetString(((MemoryStream)o).ToArray()) : Convert.ToString(o);
                if (json != null && json.Replace(" ", "").Contains("\"isFromEmptySelection\":true")) empty = true;
            }
        });
        emptySelectionCopy = empty;
        return text;
    }

    static void ConvertSelection(IntPtr wnd)
    {
        WaitModifiersReleased();
        IDataObject saved = SaveClipboard();
        bool emptySelectionCopy;
        string text = CopySelection(out emptySelectionCopy);
        Log("selection copy: " + (text ?? "<nothing>") + (emptySelectionCopy ? " (empty-selection copy)" : ""));

        if (text == null || emptySelectionCopy)
        {
            // nothing selected: fix the text that was copied earlier instead
            if (emptySelectionCopy) RestoreClipboard(saved);
            ConvertClipboard(wnd);
            return;
        }

        LayoutMap from, to;
        string conv = ConvertText(text, out from, out to);
        if (conv == text || to == null)
        {
            RestoreClipboard(saved);
            return;
        }

        Retry(delegate { Clipboard.SetText(conv); });
        SendCtrl(0x56); // Ctrl+V
        PumpSleep(250);

        // Was it pasted? In an editable box the selection is gone now, so Ctrl+C copies nothing.
        // In read-only text (web page, received message) the same text is still selected.
        bool dummy;
        string after = CopySelection(out dummy, 450);
        Log("after paste, copy again: " + (after ?? "<nothing>") + "  same as before: " + (after == text));
        if (after != null && after == text)
        {
            Retry(delegate { Clipboard.SetText(conv); }); // keep the fixed text to paste elsewhere
            Notify(from, to, wnd, FixKind.CopiedReadOnly);
            return;
        }

        RestoreClipboard(saved);
        SwitchLayout(wnd, to.Hkl);
        Notify(from, to, wnd, FixKind.Replaced);
    }

    /// <summary>Converts the text on the clipboard in place. Returns false if there was nothing to fix.</summary>
    static bool ConvertClipboard(IntPtr wnd)
    {
        string text = null;
        Retry(delegate { if (Clipboard.ContainsText()) text = Clipboard.GetText(); });
        Log("clipboard fix, clipboard has: " + (text ?? "<no text>"));
        if (string.IsNullOrEmpty(text)) return false;
        LayoutMap from, to;
        string conv = ConvertText(text, out from, out to);
        if (to == null || conv == text) return false;
        Retry(delegate { Clipboard.SetText(conv); });
        Notify(from, to, wnd, FixKind.Clipboard);
        return true;
    }

    /// <summary>Developer log (only set for test copies).</summary>
    public static string LogPath;
    static void Log(string s)
    {
        if (LogPath == null) return;
        try { File.AppendAllText(LogPath, DateTime.Now.ToString("HH:mm:ss.fff") + "  " + s + Environment.NewLine, Encoding.UTF8); } catch { }
    }

    /// <summary>For the tray menu: fix the copied text now.</summary>
    public static void FixClipboard()
    {
        Thread t = new Thread(delegate () { try { ConvertClipboard(IntPtr.Zero); } catch { } });
        t.SetApartmentState(ApartmentState.STA);
        t.IsBackground = true;
        t.Start();
    }

    static void Notify(LayoutMap from, LayoutMap to, IntPtr wnd, FixKind kind)
    {
        Action<LayoutMap, LayoutMap, Point, FixKind> h = Fixed;
        if (h == null) return;
        try { h(from, to, CaretPoint(wnd), kind); } catch { }
    }

    /// <summary>Screen point just below the text caret, or the mouse cursor if the app has no caret.</summary>
    static Point CaretPoint(IntPtr wnd)
    {
        uint pid;
        uint tid = Native.GetWindowThreadProcessId(wnd, out pid);
        Native.GUITHREADINFO gi = new Native.GUITHREADINFO();
        gi.cbSize = (uint)Marshal.SizeOf(typeof(Native.GUITHREADINFO));
        if (Native.GetGUIThreadInfo(tid, ref gi) && gi.hwndCaret != IntPtr.Zero)
        {
            Native.POINT p = new Native.POINT();
            p.X = gi.rcCaret.Left; p.Y = gi.rcCaret.Bottom;
            if (Native.ClientToScreen(gi.hwndCaret, ref p) && (p.X != 0 || p.Y != 0))
                return new Point(p.X, p.Y + 6);
        }
        Point c = Cursor.Position;
        return new Point(c.X + 12, c.Y + 20);
    }

    // ---------- input helpers ----------
    static void WaitModifiersReleased()
    {
        int waited = 0;
        while ((Pressed(0x10) || Pressed(0x11) || Pressed(0x12) || Pressed(0x5B) || Pressed(0x5C)) && waited < 2000)
        { Thread.Sleep(15); waited += 15; }
        Thread.Sleep(30);
    }

    static Native.INPUT KeyInput(ushort vk, ushort scan, uint flags)
    {
        Native.INPUT i = new Native.INPUT();
        i.type = 1;
        i.u.ki.wVk = vk;
        i.u.ki.wScan = scan;
        i.u.ki.dwFlags = flags;
        i.u.ki.dwExtraInfo = MAGIC;
        return i;
    }

    static void Send(List<Native.INPUT> inputs)
    {
        int size = Marshal.SizeOf(typeof(Native.INPUT));
        for (int i = 0; i < inputs.Count; i += 40) // small chunks so slow apps don't drop keys
        {
            int n = Math.Min(40, inputs.Count - i);
            Native.SendInput((uint)n, inputs.GetRange(i, n).ToArray(), size);
            Thread.Sleep(10);
        }
    }

    static void SendBackspaces(int count)
    {
        List<Native.INPUT> l = new List<Native.INPUT>();
        for (int i = 0; i < count; i++) { l.Add(KeyInput(0x08, 0, 0)); l.Add(KeyInput(0x08, 0, 2)); }
        Send(l);
    }

    static void SendText(string s)
    {
        List<Native.INPUT> l = new List<Native.INPUT>();
        foreach (char c in s) { l.Add(KeyInput(0, c, 4)); l.Add(KeyInput(0, c, 4 | 2)); } // KEYEVENTF_UNICODE
        Send(l);
    }

    static void SendCtrl(ushort vk)
    {
        List<Native.INPUT> l = new List<Native.INPUT>();
        l.Add(KeyInput(0x11, 0, 0)); l.Add(KeyInput(vk, 0, 0));
        l.Add(KeyInput(vk, 0, 2)); l.Add(KeyInput(0x11, 0, 2));
        Send(l);
    }

    static void SwitchLayout(IntPtr wnd, IntPtr hkl)
    {
        if (hkl == IntPtr.Zero) return;
        if (wnd == IntPtr.Zero) wnd = Native.GetForegroundWindow();
        Native.PostMessage(wnd, 0x0050 /* WM_INPUTLANGCHANGEREQUEST */, IntPtr.Zero, hkl);
    }

    // ---------- clipboard helpers ----------
    static void Retry(Action a)
    {
        for (int i = 0; i < 10; i++)
        {
            try { a(); return; }
            catch (ExternalException) { Thread.Sleep(30); }
        }
    }

    static IDataObject SaveClipboard()
    {
        DataObject copy = null;
        Retry(delegate
        {
            IDataObject d = Clipboard.GetDataObject();
            if (d == null) return;
            copy = new DataObject();
            foreach (string f in d.GetFormats(false))
            {
                try { object o = d.GetData(f, false); if (o != null) copy.SetData(f, false, o); } catch { }
            }
        });
        return copy;
    }

    static void RestoreClipboard(IDataObject saved)
    {
        if (saved == null) { Retry(delegate { Clipboard.Clear(); }); return; }
        bool ok = false;
        Retry(delegate { Clipboard.SetDataObject(saved, true); ok = true; });
        if (!ok && saved.GetDataPresent(DataFormats.UnicodeText))
            Retry(delegate { Clipboard.SetText((string)saved.GetData(DataFormats.UnicodeText)); });
    }

    public static string DumpLayouts()
    {
        StringBuilder sb = new StringBuilder();
        lock (Lock)
        {
            foreach (LayoutMap m in Maps.Values)
            {
                sb.AppendLine("Layout 0x" + m.Hkl.ToInt64().ToString("X8") + " lang 0x" + m.Lang.ToString("X4") + " " + m.ShortName + " keys " + m.KeyToChar.Count);
                StringBuilder lo = new StringBuilder(), hi = new StringBuilder();
                for (int sc = 0x02; sc <= 0x58; sc++)
                {
                    char c;
                    if (m.KeyToChar.TryGetValue(sc, out c)) lo.Append(c);
                    if (m.KeyToChar.TryGetValue(sc | 1 << 8, out c)) hi.Append(c);
                }
                sb.AppendLine("  plain: " + lo);
                sb.AppendLine("  shift: " + hi);
            }
        }
        return sb.ToString();
    }
}
