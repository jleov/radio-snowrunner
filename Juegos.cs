// Reconoce qué juego está adelante. De los demás juegos solo mira el nombre del programa y si su ventana ocupa la pantalla.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

static class Juegos {
  [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int a, bool b, uint p);
  [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(IntPtr h, int f, StringBuilder s, ref int n);
  [StructLayout(LayoutKind.Sequential)] struct Rect { public int i, a, d, b; }
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Rect r);
  [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);

  // Calibrado: la radio sabe cuándo la cámara está en la cabina. Para sumar otro juego hay que enseñarle a Camara.cs dónde mirarlo.
  public const string Calibrado = "SnowRunner";
  static readonly Dictionary<string, string> Conocidos = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
    { "SnowRunner", "SnowRunner" }, { "eurotrucks2", "Euro Truck Simulator 2" }, { "amtrucks", "American Truck Simulator" } };
  static readonly HashSet<string> NoSon = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { // pueden ocupar toda la pantalla o estar en la carpeta de juegos
    "explorer", "chrome", "msedge", "firefox", "opera", "brave", "vivaldi", "iexplore", "vlc", "mpc-hc", "mpc-hc64", "mpc-be64", "PotPlayerMini64", "ApplicationFrameHost", "Video.UI", "Microsoft.Media.Player", "wmplayer", "Spotify",
    "LockApp", "LogonUI", "SearchHost", "SearchApp", "ShellExperienceHost", "StartMenuExperienceHost", "TextInputHost", "ScreenClippingHost", "SnippingTool", "mstsc", "vmconnect", "POWERPNT", "obs64", "Discord", "claude", "Code",
    "steam", "steamwebhelper", "EpicGamesLauncher", "wallpaper32", "wallpaper64", "Soundpad", "RadioSnowRunner", "MSIAfterburner", "RTSS" };
  static readonly string[] Carpetas = { @"\steamapps\common\", @"\Epic Games\", @"\XboxGames\", @"\GOG Galaxy\Games\", @"\GOG Games\", @"\Riot Games\", @"\Ubisoft Game Launcher\games\", @"\EA Games\", @"\Origin Games\", @"\Rockstar Games\" };

  static string Ruta(uint pid) {
    var h = OpenProcess(0x1000, false, pid); if (h == IntPtr.Zero) return "";
    try { var s = new StringBuilder(1024); int n = 1024; return QueryFullProcessImageNameW(h, 0, s, ref n) ? s.ToString() : ""; } finally { CloseHandle(h); }
  }
  // Nombre del juego, o null si esa ventana no es de un juego
  public static string Nombre(IntPtr v, uint pid) {
    string proc; using (var p = Process.GetProcessById((int)pid)) proc = p.ProcessName;
    string n; if (Conocidos.TryGetValue(proc, out n)) return n;
    Rect r; if (NoSon.Contains(proc) || !GetWindowRect(v, out r)) return null;
    var ruta = Ruta(pid);
    foreach (var c in Carpetas) { int i = ruta.IndexOf(c, StringComparison.OrdinalIgnoreCase); if (i >= 0) return r.d - r.i >= 640 && r.b - r.a >= 400 ? Corto(ruta.Substring(i + c.Length).Split('\\')[0]) : null; }
    var m = Screen.FromHandle(v).Bounds; // en otra carpeta: solo si tapa toda la pantalla y no tiene barra de título
    if (r.i > m.Left || r.a > m.Top || r.d < m.Right || r.b < m.Bottom || (GetWindowLong(v, -16) & 0xC00000) == 0xC00000) return null;
    try { var f = FileVersionInfo.GetVersionInfo(ruta); n = (f.ProductName ?? "").Trim(); } catch { n = ""; }
    return Corto(n.Length > 1 ? n : proc);
  }
  static string Corto(string s) { return s.Length > 30 ? s.Substring(0, 29).TrimEnd() + "…" : s; }
  // Los conocidos se encuentran aunque todavía no se haya entrado a su ventana
  public static bool Abierto(out IntPtr v, out uint pid, out string nombre) {
    foreach (var c in Conocidos) foreach (var p in Process.GetProcessesByName(c.Key)) using (p) if (p.MainWindowHandle != IntPtr.Zero) { v = p.MainWindowHandle; pid = (uint)p.Id; nombre = c.Value; return true; }
    v = IntPtr.Zero; pid = 0; nombre = ""; return false;
  }
}
