// sercomd - tray app that notifies on COM port arrival/removal.
// Built with the in-box .NET Framework compiler (C# 5): see build.cmd.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

[assembly: AssemblyTitle("sercomd")]
[assembly: AssemblyProduct("sercomd")]
[assembly: AssemblyVersion("0.1.0")]
[assembly: AssemblyInformationalVersion("0.1.0")] // installer version comes from here

static class Program
{
    [STAThread]
    static void Main()
    {
        bool first;
        using (new Mutex(true, @"Local\sercomd", out first))
        {
            if (!first) return;
            SetProcessDPIAware(); // crisp popup text on scaled displays
            Application.EnableVisualStyles();
            Application.Run(new TrayApp());
        }
    }

    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
}

class TrayApp : ApplicationContext
{
    const int WM_HOTKEY = 0x0312, WM_DEVICECHANGE = 0x0219, HOTKEY_ID = 1;
    const int MaxToastLines = 2; // longer messages go to a Popup
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    readonly NotifyIcon tray = new NotifyIcon();
    readonly MsgWindow win = new MsgWindow();
    readonly System.Windows.Forms.Timer debounce = new System.Windows.Forms.Timer();
    readonly ToolStripMenuItem startup;
    Dictionary<string, string> ports;
    Config cfg;
    Popup popup;

    public TrayApp()
    {
        ports = Ports.Scan();

        // WM_DEVICECHANGE arrives in bursts; rescan once things settle.
        debounce.Interval = 500;
        debounce.Tick += delegate { debounce.Stop(); Rescan(); };
        win.Received += OnMessage;

        startup = new ToolStripMenuItem("Start at login", null, delegate { SetStartup(!IsStartup()); });
        var menu = new ContextMenuStrip();
        menu.Items.Add("Show ports", null, delegate { ShowList(); });
        menu.Items.Add("Edit config", null, delegate { Process.Start("notepad.exe", "\"" + Config.FilePath + "\""); });
        menu.Items.Add("Reload config", null, delegate { Reload(); });
        menu.Items.Add(startup);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, delegate { ExitThread(); });
        menu.Opening += delegate { startup.Checked = IsStartup(); };

        tray.Icon = PortsIcon();
        tray.ContextMenuStrip = menu;
        tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowList(); };
        tray.Visible = true;

        Reload();
        UpdateTooltip();
    }

    void Log(string s)
    {
        if (!cfg.Log) return;
        try { File.AppendAllText(Path.ChangeExtension(Config.FilePath, ".log"), DateTime.Now.ToString("HH:mm:ss.fff ") + s + "\r\n"); }
        catch (Exception) { }
    }

    void OnMessage(Message m)
    {
        if (m.Msg == WM_DEVICECHANGE) { Log("WM_DEVICECHANGE 0x" + m.WParam.ToString("x")); debounce.Stop(); debounce.Start(); }
        else if (m.Msg == WM_HOTKEY) ShowList();
    }

    void Reload()
    {
        cfg = Config.Load();
        UnregisterHotKey(win.Handle, HOTKEY_ID);
        if (cfg.Hotkey.Length == 0) return;
        int mods, vk;
        if (!Config.ParseHotkey(cfg.Hotkey, out mods, out vk) ||
            !RegisterHotKey(win.Handle, HOTKEY_ID, mods | 0x4000 /* MOD_NOREPEAT */, vk))
            Notify("sercomd", new[] { "Hotkey '" + cfg.Hotkey + "' is invalid or in use" });
    }

    void Rescan()
    {
        var now = Ports.Scan();
        var added = Ports.Sorted(now.Where(p => !ports.ContainsKey(p.Key) && cfg.Allows(p))).ToList();
        var removed = Ports.Sorted(ports.Where(p => !now.ContainsKey(p.Key) && cfg.Allows(p))).ToList();
        Log("scan: " + string.Join(", ", Ports.Sorted(now).Select(p => p.Key)) +
            " | +" + added.Count + " -" + removed.Count);
        ports = now;
        UpdateTooltip();
        if (added.Count + removed.Count == 0) return;

        bool mixed = added.Count > 0 && removed.Count > 0;
        string title = mixed ? "COM ports changed" : added.Count > 0 ? "Connected" : "Disconnected";
        var lines = added.Select(p => Ports.Label(p) + (mixed ? " connected" : ""))
            .Concat(removed.Select(p => Ports.Label(p) + (mixed ? " disconnected" : "")));
        Notify(title, lines.ToList());
    }

    void ShowList()
    {
        var shown = Ports.Sorted(ports.Where(cfg.Allows)).Select(Ports.Label).ToList();
        Notify("COM ports (" + shown.Count + ")", shown.Count == 0 ? new List<string> { "None" } : shown);
    }

    void Notify(string title, IList<string> lines)
    {
        if (popup != null && !popup.IsDisposed) popup.Close();
        popup = null;
        if (lines.Count > MaxToastLines)
        {
            popup = new Popup(title, string.Join("\n", lines));
            popup.Show();
            return;
        }
        // Balloon tips render as toasts on Win10/11.
        tray.ShowBalloonTip(5000, title, string.Join("\n", lines), ToolTipIcon.None);
    }

    void UpdateTooltip()
    {
        tray.Text = "sercomd: " + ports.Count(cfg.Allows) + " COM port(s)";
    }

    // Device Manager's "Ports (COM & LPT)" icon, loaded from Windows at tray size.
    static Icon PortsIcon()
    {
        var small = new IntPtr[1];
        if (ExtractIconEx(Environment.ExpandEnvironmentVariables(@"%SystemRoot%\System32\setupapi.dll"), -23, null, small, 1) > 0
            && small[0] != IntPtr.Zero)
            return Icon.FromHandle(small[0]);
        return SystemIcons.Application;
    }

    static bool IsStartup()
    {
        using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
            return k != null && k.GetValue("sercomd") != null;
    }

    static void SetStartup(bool on)
    {
        using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
        {
            if (on) k.SetValue("sercomd", "\"" + Application.ExecutablePath + "\"");
            else k.DeleteValue("sercomd", false);
        }
    }

    protected override void ExitThreadCore()
    {
        UnregisterHotKey(win.Handle, HOTKEY_ID);
        tray.Visible = false;
        tray.Dispose();
        win.DestroyHandle();
        base.ExitThreadCore();
    }

    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hWnd, int id, int mods, int vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int ExtractIconEx(string file, int index, IntPtr[] large, IntPtr[] small, int count);
}

// Toast-like box, bottom-right of the primary screen, for lists too long for a toast.
// Doesn't take focus. Closes on click, or after a few seconds unless hovered.
class Popup : Form
{
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();

    public Popup(string title, string text)
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        bool dark = IsDarkTheme();
        BackColor = dark ? Color.FromArgb(43, 43, 43) : Color.FromArgb(243, 243, 243);
        ForeColor = dark ? Color.White : Color.Black;

        float s;
        using (var g = CreateGraphics()) s = g.DpiX / 96f;
        int pad = (int)(16 * s);
        var head = new Label { AutoSize = true, Text = title, Font = new Font("Segoe UI Semibold", 10.5f), Location = new Point(pad, pad) };
        var body = new Label { AutoSize = true, Text = text, Font = new Font("Segoe UI", 10f), UseMnemonic = false };
        Controls.Add(head);
        Controls.Add(body);
        body.Location = new Point(pad, head.Bottom + pad / 2);
        ClientSize = new Size(Math.Max((int)(330 * s), Math.Max(head.Right, body.Right) + pad), body.Bottom + pad);

        var wa = Screen.PrimaryScreen.WorkingArea;
        Location = new Point(wa.Right - Width - pad, wa.Bottom - Height - pad);

        EventHandler close = delegate { Close(); };
        Click += close; head.Click += close; body.Click += close;
        timer.Interval = 6000;
        timer.Tick += delegate { if (!Bounds.Contains(Cursor.Position)) Close(); };
        timer.Start();
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x08000000 | 0x80 | 0x8; // NOACTIVATE | TOOLWINDOW | TOPMOST
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int round = 2; // DWMWA_WINDOW_CORNER_PREFERENCE = DWMWCP_ROUND (Win11; ignored elsewhere)
        DwmSetWindowAttribute(Handle, 33, ref round, 4);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) timer.Dispose();
        base.Dispose(disposing);
    }

    static bool IsDarkTheme()
    {
        using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
            return k != null && Equals(k.GetValue("SystemUsesLightTheme"), 0);
    }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
}

// Hidden top-level window: receives WM_HOTKEY and broadcast WM_DEVICECHANGE
// (message-only windows don't get broadcasts).
class MsgWindow : NativeWindow
{
    public event Action<Message> Received;
    public MsgWindow() { CreateHandle(new CreateParams()); }
    protected override void WndProc(ref Message m)
    {
        var h = Received;
        if (h != null) h(m);
        base.WndProc(ref m);
    }
}

class Config
{
    public static readonly string FilePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "sercomd.ini");

    const string Default =
@"# sercomd config. Tray menu > Reload config to apply.

# Modifiers Ctrl, Shift, Alt, Win + a key name (C, F12, 1, ...). Empty disables.
hotkey=Ctrl+Shift+C

# Comma-separated wildcard patterns (* ?), case-insensitive. A pattern matches
# the port (COM3), the friendly name, or both as shown (COM3 - USB Serial Device).
# include: if set, only matching ports are reported. exclude: matching ports are hidden.
include=
exclude=

# 1 writes device events to sercomd.log next to the exe.
log=0
";

    public string Hotkey = "Ctrl+Shift+C";
    public bool Log;
    List<Regex> include = new List<Regex>(), exclude = new List<Regex>();

    public static Config Load()
    {
        var c = new Config();
        try
        {
            if (!File.Exists(FilePath)) File.WriteAllText(FilePath, Default);
            foreach (var raw in File.ReadAllLines(FilePath))
            {
                var line = raw.Trim();
                int eq = line.IndexOf('=');
                if (line.StartsWith("#") || line.StartsWith(";") || eq < 0) continue;
                string key = line.Substring(0, eq).Trim().ToLowerInvariant(), val = line.Substring(eq + 1).Trim();
                if (key == "hotkey") c.Hotkey = val;
                else if (key == "include") c.include = Patterns(val);
                else if (key == "exclude") c.exclude = Patterns(val);
                else if (key == "log") c.Log = val == "1";
            }
        }
        catch (Exception) { /* unreadable/unwritable: run with defaults */ }
        return c;
    }

    static List<Regex> Patterns(string s)
    {
        return s.Split(',').Select(p => p.Trim()).Where(p => p.Length > 0)
            .Select(p => new Regex("^" + Regex.Escape(p).Replace(@"\*", ".*").Replace(@"\?", ".") + "$",
                                   RegexOptions.IgnoreCase))
            .ToList();
    }

    public bool Allows(KeyValuePair<string, string> port)
    {
        string label = Ports.Label(port);
        Func<Regex, bool> hit = r => r.IsMatch(port.Key) || r.IsMatch(port.Value) || r.IsMatch(label);
        return (include.Count == 0 || include.Any(hit)) && !exclude.Any(hit);
    }

    public static bool ParseHotkey(string s, out int mods, out int vk)
    {
        mods = 0; vk = 0;
        foreach (var part in s.Split('+').Select(p => p.Trim().ToLowerInvariant()))
        {
            if (part == "ctrl" || part == "control") mods |= 2;
            else if (part == "shift") mods |= 4;
            else if (part == "alt") mods |= 1;
            else if (part == "win") mods |= 8;
            else
            {
                Keys k;
                string name = part.Length == 1 && char.IsDigit(part[0]) ? "D" + part : part;
                if (!Enum.TryParse(name, true, out k)) return false;
                vk = (int)k;
            }
        }
        return vk != 0;
    }
}

static class Ports
{
    static readonly Guid ClassPorts = new Guid("4d36e978-e325-11ce-bfc1-08002be10318");
    static readonly Guid IfaceComPort = new Guid("86e0d1e0-8089-11d0-9ce4-08003e301f73");

    // Port name -> friendly name for present ports.
    public static Dictionary<string, string> Scan()
    {
        var ports = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        Enumerate(ClassPorts, DIGCF_PRESENT, ports);
        Enumerate(IfaceComPort, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE, ports); // e.g. modems
        // Catch-all for drivers that skip both (some virtual ports): name only.
        using (var k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DEVICEMAP\SERIALCOMM"))
            if (k != null)
                foreach (var v in k.GetValueNames())
                {
                    var p = k.GetValue(v) as string;
                    if (!string.IsNullOrEmpty(p) && !ports.ContainsKey(p)) ports[p] = "";
                }
        return ports;
    }

    public static string Label(KeyValuePair<string, string> p)
    {
        return p.Value.Length == 0 ? p.Key : p.Key + " - " + p.Value;
    }

    // Natural order: COM2 before COM10.
    public static IEnumerable<KeyValuePair<string, string>> Sorted(IEnumerable<KeyValuePair<string, string>> ports)
    {
        return ports.OrderBy(p => Regex.Replace(p.Key, @"\d+", m => m.Value.PadLeft(6, '0')),
                             StringComparer.OrdinalIgnoreCase);
    }

    static void Enumerate(Guid guid, int flags, Dictionary<string, string> ports)
    {
        IntPtr set = SetupDiGetClassDevs(ref guid, IntPtr.Zero, IntPtr.Zero, flags);
        if (set == INVALID_HANDLE) return;
        try
        {
            var d = new SP_DEVINFO_DATA();
            d.cbSize = Marshal.SizeOf(d);
            for (int i = 0; SetupDiEnumDeviceInfo(set, i, ref d); i++)
            {
                string port = PortName(set, ref d);
                if (string.IsNullOrEmpty(port) || port.StartsWith("LPT", StringComparison.OrdinalIgnoreCase)
                    || ports.ContainsKey(port)) continue;
                string name = Property(set, ref d, SPDRP_FRIENDLYNAME) ?? Property(set, ref d, SPDRP_DEVICEDESC) ?? "";
                // "USB Serial Device (COM3)" -> "USB Serial Device"
                ports[port] = Regex.Replace(name, @"\s*\(" + Regex.Escape(port) + @"\)\s*$", "", RegexOptions.IgnoreCase);
            }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
    }

    static string PortName(IntPtr set, ref SP_DEVINFO_DATA d)
    {
        IntPtr h = SetupDiOpenDevRegKey(set, ref d, DICS_FLAG_GLOBAL, 0, DIREG_DEV, KEY_READ);
        if (h == INVALID_HANDLE) return null;
        using (var k = RegistryKey.FromHandle(new SafeRegistryHandle(h, true)))
            return k.GetValue("PortName") as string;
    }

    static string Property(IntPtr set, ref SP_DEVINFO_DATA d, int prop)
    {
        var buf = new byte[1024];
        int type, needed;
        if (!SetupDiGetDeviceRegistryProperty(set, ref d, prop, out type, buf, buf.Length, out needed)) return null;
        var s = Encoding.Unicode.GetString(buf, 0, Math.Min(needed, buf.Length)).TrimEnd('\0');
        return s.Length == 0 ? null : s;
    }

    static readonly IntPtr INVALID_HANDLE = new IntPtr(-1);
    const int DIGCF_PRESENT = 0x2, DIGCF_DEVICEINTERFACE = 0x10;
    const int SPDRP_DEVICEDESC = 0x0, SPDRP_FRIENDLYNAME = 0xC;
    const int DICS_FLAG_GLOBAL = 1, DIREG_DEV = 1, KEY_READ = 0x20019;

    [StructLayout(LayoutKind.Sequential)]
    struct SP_DEVINFO_DATA { public int cbSize; public Guid ClassGuid; public int DevInst; public IntPtr Reserved; }

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr SetupDiGetClassDevs(ref Guid classGuid, IntPtr enumerator, IntPtr hwnd, int flags);
    [DllImport("setupapi.dll", SetLastError = true)]
    static extern bool SetupDiEnumDeviceInfo(IntPtr set, int index, ref SP_DEVINFO_DATA d);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool SetupDiGetDeviceRegistryProperty(IntPtr set, ref SP_DEVINFO_DATA d, int prop,
        out int regType, byte[] buf, int size, out int needed);
    [DllImport("setupapi.dll", SetLastError = true)]
    static extern IntPtr SetupDiOpenDevRegKey(IntPtr set, ref SP_DEVINFO_DATA d, int scope, int profile, int keyType, int access);
    [DllImport("setupapi.dll")]
    static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
}
