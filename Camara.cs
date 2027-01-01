// Lee (sin modificar nada) si la cámara del juego está en la cabina: objeto combine::DRIVE_CAMERA, byte +0x18 (1 = afuera, 0 = cabina).
// Se ubica por el nombre de su clase, para que siga sirviendo si una actualización lo mueve de lugar.
using System; using System.Diagnostics; using System.Linq; using System.Runtime.InteropServices; using System.Text; using System.Threading;
class Camara {
  [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int a, bool b, int p);
  [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
  [DllImport("kernel32.dll")] static extern bool ReadProcessMemory(IntPtr h, IntPtr a, [Out] byte[] b, IntPtr n, out IntPtr r);
  const string Clase = ".?AVDRIVE_CAMERA@combine@@\0"; const int Conocido = 0x2a93c00, Indicador = 0x18;
  public Action<bool> Aviso; public volatile bool Hay;
  IntPtr h; long bas, fin; int dva, dtam;
  public Camara() { new Thread(Bucle) { IsBackground = true }.Start(); }
  byte[] Leer(long d, int n) { var b = new byte[n]; IntPtr r; return d > 0x10000 && ReadProcessMemory(h, (IntPtr)d, b, (IntPtr)n, out r) ? b : null; }
  long Ptr(long d) { var b = Leer(d, 8); return b == null ? 0 : BitConverter.ToInt64(b, 0); }
  bool EsCamara(long vt) {
    if (vt <= bas || vt >= fin) return false;
    var c = Leer(Ptr(vt - 8), 16); if (c == null || BitConverter.ToInt32(c, 0) != 1) return false;
    var n = Leer(bas + BitConverter.ToUInt32(c, 12) + 16, Clase.Length); return n != null && Encoding.ASCII.GetString(n) == Clase;
  }
  // Devuelve la dirección fija que apunta al objeto
  long Ubicar() {
    if (EsCamara(Ptr(Ptr(bas + Conocido)))) return bas + Conocido;
    for (int q = 0; q < dtam; q += 0x10000) {
      var b = Leer(bas + dva + q, Math.Min(0x10000, dtam - q)); if (b == null) continue;
      for (int i = 0; i + 8 <= b.Length; i += 8) { long o = BitConverter.ToInt64(b, i); if (o > 0x100000 && o < 0x7ff000000000 && (o & 7) == 0 && (o < bas || o >= fin) && EsCamara(Ptr(o))) return bas + dva + q + i; }
    }
    return 0;
  }
  bool Secciones() {
    var c = Leer(bas, 0x1000); if (c == null) return false; int pe = BitConverter.ToInt32(c, 60), n = BitConverter.ToInt16(c, pe + 6), o = pe + 24 + BitConverter.ToInt16(c, pe + 20);
    for (int i = 0; i < n; i++) if (Encoding.ASCII.GetString(c, o + i * 40, 6) == ".data\0") { dtam = BitConverter.ToInt32(c, o + i * 40 + 8); dva = BitConverter.ToInt32(c, o + i * 40 + 12); return true; }
    return false;
  }
  void Bucle() {
    while (true) {
      try {
        using (var p = Process.GetProcessesByName("SnowRunner").FirstOrDefault()) if (p != null && (h = OpenProcess(0x410, false, p.Id)) != IntPtr.Zero) try {
          bas = p.MainModule.BaseAddress.ToInt64(); fin = bas + p.MainModule.ModuleMemorySize;
          long lugar = 0, vt = 0; int ult = -1, prev = -1;
          if (Secciones()) while (!p.HasExited) {
            if (lugar == 0) { lugar = Ubicar(); if (lugar == 0) { Thread.Sleep(8000); continue; } vt = Ptr(Ptr(lugar)); Programa.Log("cámara en " + (lugar - bas).ToString("x")); }
            long o = Ptr(lugar); var b = Leer(o, Indicador + 1);
            if (b == null || BitConverter.ToInt64(b, 0) != vt || b[Indicador] > 1) { Hay = false; ult = prev = -1; if (o != 0) lugar = 0; Thread.Sleep(1000); continue; }
            int v = b[Indicador]; if (v == prev && v != ult) { ult = v; Hay = true; Aviso(v == 0); } prev = v; // dos lecturas iguales
            Thread.Sleep(60);
          }
        } finally { CloseHandle(h); Hay = false; }
      } catch (Exception e) { Hay = false; Programa.Log("cámara: " + e.Message); }
      Thread.Sleep(3000);
    }
  }
}
