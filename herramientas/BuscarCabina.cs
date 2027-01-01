// Busca, SOLO LEYENDO, qué dato del juego alterna al cambiar la cámara. Un cartel encima del juego marca el ritmo;
// no mira teclas: agrupa los datos de dos valores que cambian juntos.
using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq; using System.Runtime.InteropServices; using System.Threading; using System.Windows.Forms; using System.Drawing;
class B {
  [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int a, bool b, int p);
  [DllImport("kernel32.dll")] static extern bool ReadProcessMemory(IntPtr h, IntPtr a, [In, Out] byte[] b, IntPtr n, out IntPtr r);
  [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
  class Bl { public long dir; public int tam, pos, padre, desde; public bool mal; } // padre -1 = .data
  static IntPtr h; static long bas, dva; static int dtam; static List<Bl> bl = new List<Bl>(); static int total;
  static int Leer(long d, byte[] b, int n) { IntPtr r; if (ReadProcessMemory(h, (IntPtr)d, b, (IntPtr)n, out r)) return n; int q = (int)(0x1000 - (d & 0xfff)); if (q < n && ReadProcessMemory(h, (IntPtr)d, b, (IntPtr)q, out r)) return q; return 0; }
  static void Di(string t) { Console.WriteLine(DateTime.Now.ToString("HH:mm:ss ") + t); Console.Out.Flush(); }
  static byte[] Foto() { var f = new byte[total]; var t = new byte[0x10000]; foreach (var x in bl) { if (x.mal) continue; int n = Leer(x.dir, t, x.tam); if (n < x.tam && x.padre < 0 && x.tam > 0x1000) n = 0; if (n == 0) { x.mal = true; continue; } Buffer.BlockCopy(t, 0, f, x.pos, n); } return f; }
  static void Agregar(long d, int n, int padre, int desde) { bl.Add(new Bl { dir = d, tam = n, pos = total, padre = padre, desde = desde }); total += n; }
  static bool Ptr(long p, long fin) { return p > 0x100000 && p < 0x7ff000000000 && (p & 7) == 0 && !(p >= bas && p < fin); }
  class Cartel : Form {
    public Label L = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 26, FontStyle.Bold), ForeColor = Color.White };
    public Cartel() { FormBorderStyle = FormBorderStyle.None; TopMost = true; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; BackColor = Color.FromArgb(25, 25, 25); Size = new Size(1000, 110); Location = new Point((Screen.PrimaryScreen.Bounds.Width - 1000) / 2, 40); Controls.Add(L); }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x08000088; return c; } }
  }
  static Cartel car; static void Decir(string t, bool ya) { car.BeginInvoke((Action)(() => { car.L.Text = t; car.BackColor = ya ? Color.FromArgb(200, 90, 0) : Color.FromArgb(25, 25, 25); })); }
  static bool Delante(int pid) { uint p; GetWindowThreadProcessId(GetForegroundWindow(), out p); return p == pid; }
  static string Camino(Bl x, int off) { return x.padre < 0 ? (x.dir - bas + off).ToString("x") : Camino(bl[x.padre], x.desde) + ">" + off.ToString("x"); }
  static int Main(string[] a) {
    bool auto = a.Contains("--ensayo"); string nom = a.Length > 0 && !a[0].StartsWith("-") ? a[0] : "SnowRunner";
    Process p = null; for (int i = 0; i < 1800 && p == null; i++) { p = Process.GetProcessesByName(nom).FirstOrDefault(); if (p == null) Thread.Sleep(1000); }
    if (p == null) { Di("el juego no se abrió"); return 1; }
    h = OpenProcess(0x410, false, p.Id); if (h == IntPtr.Zero) { Di("no se pudo leer"); return 1; }
    bas = p.MainModule.BaseAddress.ToInt64(); long fin = bas + p.MainModule.ModuleMemorySize; var c = new byte[0x1000]; Leer(bas, c, 0x1000);
    int pe = BitConverter.ToInt32(c, 60), ns = BitConverter.ToInt16(c, pe + 6), o = pe + 24 + BitConverter.ToInt16(c, pe + 20);
    for (int i = 0; i < ns; i++) if (System.Text.Encoding.ASCII.GetString(c, o + i * 40, 8).TrimEnd('\0') == ".data") { dtam = BitConverter.ToInt32(c, o + i * 40 + 8); dva = BitConverter.ToInt32(c, o + i * 40 + 12); }
    Di("listo; sello " + BitConverter.ToInt32(c, pe + 8).ToString("x") + ""); var listo = new ManualResetEvent(false);
    var hc = new Thread(() => { car = new Cartel(); car.L.Text = "Volvé al juego para empezar"; car.Shown += (s, e) => listo.Set(); Application.Run(car); }) { IsBackground = true }; hc.SetApartmentState(ApartmentState.STA); hc.Start(); listo.WaitOne();
    if (!auto) { var lim = DateTime.Now.AddMinutes(40); bool salio = false; while (!(salio && Delante(p.Id))) { if (!Delante(p.Id)) salio = true; if (p.HasExited || DateTime.Now > lim) { Di("se acabó la espera"); return 1; } Thread.Sleep(100); }
      for (int s = 15; s > 0; s--) { Decir("Subite al camión, cámara AFUERA. Empieza en " + s, false); Thread.Sleep(1000); } }
    Decir("Esperá…", false);
    for (int q = 0; q < dtam; q += 0x10000) Agregar(bas + dva + q, Math.Min(0x10000, dtam - q), -1, 0);
    var vistos = new HashSet<long>(); int n0 = bl.Count; var b = new byte[0x10000];
    for (int i = 0; i < n0; i++) { int n = Leer(bl[i].dir, b, bl[i].tam); for (int q = 0; q + 8 <= n && total < 170000000; q += 8) { long v = BitConverter.ToInt64(b, q); if (Ptr(v, fin) && vistos.Add(v)) { var t = new byte[8]; if (Leer(v, t, 8) > 0) Agregar(v, 0x1000, i, q); } } }
    int n1 = bl.Count;
    for (int i = n0; i < n1; i++) { int n = Leer(bl[i].dir, b, bl[i].tam); for (int q = 0; q + 8 <= n && total < 420000000; q += 8) { long v = BitConverter.ToInt64(b, q); if (Ptr(v, fin) && vistos.Add(v)) { var t = new byte[8]; if (Leer(v, t, 8) > 0) Agregar(v, 0x400, i, q); } } }
    Di(string.Format("{0} bloques ({1} directos), {2} MB", bl.Count, n1 - n0, total >> 20));
    var v1 = Foto(); var v2 = new byte[total]; var est = new byte[total]; var seq = new ulong[total]; // est: 0 un valor, 1 dos, 2 descartado
    var reloj = Stopwatch.StartNew(); int N = auto ? 12 : 60, paso = auto ? 300 : 1000; int dicho = -1;
    for (int m = 1; m < N; m++) {
      while (true) { // ritmo: 6 s por cambio, los 2 primeros en naranja
        long ms = reloj.ElapsedMilliseconds; int c6 = (int)(ms / 6000), f6 = ms % 6000 < 2000 ? 1 : 0, d = c6 * 2 + f6;
        if (d != dicho) { dicho = d; Decir(f6 == 1 ? "¡CAMBIÁ LA CÁMARA!   " + (c6 + 1) + " de 10" : "Esperá…", f6 == 1); }
        if (ms >= (long)m * paso) break; Thread.Sleep(15);
      }
      if (p.HasExited) { Di("se cerró el juego"); return 1; }
      var f = Foto(); ulong bit = 1UL << m;
      for (int i = 0; i < total; i++) { if (est[i] == 2) continue; byte x = f[i]; if (x == v1[i]) continue; if (est[i] == 0) { est[i] = 1; v2[i] = x; seq[i] |= bit; } else if (x == v2[i]) seq[i] |= bit; else est[i] = 2; }
    }
    Decir("¡Listo, gracias! Ya podés seguir jugando", false);
    Di("muestras " + N + " en " + reloj.Elapsed.TotalSeconds.ToString("0") + " s");
    var gr = new Dictionary<ulong, List<int>>(); for (int i = 0; i < total; i++) if (est[i] == 1) { List<int> l; if (!gr.TryGetValue(seq[i], out l)) gr[seq[i]] = l = new List<int>(); l.Add(i); }
    Func<ulong, int[]> tramos = s => { var l = new List<int>(); int ini = 0; for (int i = 1; i <= N; i++) if (i == N || ((s >> i) & 1) != ((s >> (i - 1)) & 1)) { l.Add(i - ini); ini = i; } return l.ToArray(); };
    var bu = gr.Select(g => new { g.Key, l = g.Value, t = tramos(g.Key) }).Where(g => g.t.Length >= 6 && g.t.Length <= 14).Select(g => new { g.Key, g.l, g.t, min = g.t.Skip(1).Take(g.t.Length - 2).Min() }).Where(g => g.min >= 3).OrderByDescending(g => g.l.Count).ToList();
    var sal = new List<string>();
    foreach (var g in bu) { sal.Add("# grupo de " + g.l.Count + ", tramos " + string.Join(",", g.t)); int k = 0;
      var q = new List<string>(); foreach (int i in g.l) { while (k + 1 < bl.Count && bl[k + 1].pos <= i) k++; if (!bl[k].mal) q.Add((v1[i] <= 1 && v2[i] <= 1 ? "0 " : "1 ") + (bl[k].padre < 0 ? "0 " : bl[bl[k].padre].padre < 0 ? "1 " : "2 ") + Camino(bl[k], i - bl[k].pos) + " " + v1[i].ToString("x2") + " " + v2[i].ToString("x2")); }
      q.Sort(StringComparer.Ordinal); sal.AddRange(q); }
    File.WriteAllLines(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "candidatos.txt"), sal); Di("FIN: " + bu.Count + " grupos");
    foreach (var g in bu.Take(12)) Console.WriteLine(g.l.Count + " datos, tramos " + string.Join(",", g.t));
    Console.Out.Flush(); Thread.Sleep(auto ? 200 : 6000);
    return 0;
  }
}
