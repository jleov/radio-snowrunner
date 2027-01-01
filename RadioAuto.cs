// Radio de auto: ventana encima del juego (o sin juego), sin tocar sus archivos.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Windows.Media.Control;

[assembly: System.Reflection.AssemblyTitle("Radio SnowRunner")]
[assembly: System.Reflection.AssemblyProduct("Radio SnowRunner")]
[assembly: System.Reflection.AssemblyCompany("jleov")]
[assembly: System.Reflection.AssemblyDescription("Radio de auto para jugar. Código: https://github.com/jleov/radio-snowrunner")]
[assembly: System.Reflection.AssemblyVersion(Programa.Version)]

static class Programa {
  public const string Version = "1.7.0"; // la cambia publicar.ps1
  public static string Base = AppDomain.CurrentDomain.BaseDirectory, Datos = Path.Combine(Base, "datos");
  public static bool Prueba, Visible, Chica /* la abre el Deck mientras se juega */; public static int Intento;
  [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
  [STAThread] static void Main(string[] a) {
    Prueba = a.Contains("--prueba"); Visible = a.Contains("--visible"); Chica = a.Contains("--chica");
    if (Prueba) Datos = Path.Combine(Base, "datos-prueba");
    var it = a.FirstOrDefault(x => x.StartsWith("--intento=")); if (it != null) int.TryParse(it.Substring(10), out Intento);
    using (var unica = new Mutex(false, Prueba ? "RadioAutoPrueba" : "RadioAutoSnowRunner")) {
      bool nuevo; try { nuevo = unica.WaitOne(Intento > 0 ? 10000 : 0); } catch (AbandonedMutexException) { nuevo = true; }
      if (!nuevo) { // ya está abierta: se agranda
        try { var q = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:8791/orden?op=abrir"); q.Method = "POST"; q.ContentLength = 0; q.Headers["X-Radio"] = "1"; q.Timeout = 3000; q.Proxy = null; q.GetResponse().Close(); }
        catch { MessageBox.Show("La radio ya está abierta. Apretá Ctrl + F9 para verla.", "Radio"); }
        return; }
      SetProcessDPIAware(); Actualizador.Limpiar();
      Directory.CreateDirectory(Datos);
      ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
      ServicePointManager.DefaultConnectionLimit = 20;
      Application.EnableVisualStyles();
      Application.ThreadException += (s, e) => Log(e.Exception.ToString());
      Application.Run(new Radio());
    }
  }
  public static void Log(string t) { try { File.AppendAllText(Path.Combine(Datos, "registro.txt"), DateTime.Now.ToString("s") + " " + t + "\r\n"); } catch { } }
}

class Servidor {
  TcpListener l; // 8791 es el puerto que conoce el Deck Celu
  public int Puerto;
  public Func<string, string, bool> Orden; public Func<string> Cfg; public volatile string Estado = "{}", Tapa = "", Lista = "{}"; public Action<int, string> Titulo;
  public Servidor() { for (int i = 0; ; i++) try { l = new TcpListener(IPAddress.Loopback, 8791); l.Start(); break; } catch (SocketException) { // al reabrirse, la anterior puede tardar en soltarlo
      if (Programa.Intento > 0 && i < 25 && !Programa.Prueba) { Thread.Sleep(200); continue; } l = new TcpListener(IPAddress.Loopback, 0); l.Start(); break; }
    Puerto = ((IPEndPoint)l.LocalEndpoint).Port; new Thread(Escuchar) { IsBackground = true }.Start(); }
  void Escuchar() { while (true) { var c = l.AcceptTcpClient(); new Thread(() => { try { Atender(c); } catch { } finally { c.Close(); } }) { IsBackground = true }.Start(); } }
  // el video para el celular: se espera la foto siguiente a la que ya tiene
  readonly object clipL = new object(); byte[] clip; int clipN; DateTime clipPide; public Action PedirClip;
  public void PonerClip(byte[] b) { lock (clipL) { clip = b; clipN++; Monitor.PulseAll(clipL); } }
  void Clip(Stream s, int n) {
    byte[] b = null; int k = 0;
    lock (clipL) {
      if ((DateTime.UtcNow - clipPide).TotalSeconds > 1) { if ((DateTime.UtcNow - clipPide).TotalSeconds > 5) clip = null; clipPide = DateTime.UtcNow; PedirClip(); }
      var fin = DateTime.UtcNow.AddSeconds(1.5); while (clip == null || clipN == n) { var q = fin - DateTime.UtcNow; if (q <= TimeSpan.Zero || !Monitor.Wait(clipL, q)) break; }
      if (clip != null && clipN != n) { b = clip; k = clipN; }
    }
    if (b == null) { Cab(s, "204 No Content", "image/jpeg", 0); return; }
    Cab(s, "200 OK", "image/jpeg\r\nX-Foto: " + k, b.Length); s.Write(b, 0, b.Length);
  }
  static void Cab(Stream s, string estado, string tipo, long largo) {
    var b = Encoding.ASCII.GetBytes("HTTP/1.1 " + estado + "\r\nContent-Type: " + tipo + "\r\nCache-Control: no-store\r\nConnection: close\r\n" + (largo >= 0 ? "Content-Length: " + largo + "\r\n" : "") + "\r\n");
    s.Write(b, 0, b.Length);
  }
  static void Mandar(Stream s, string tipo, byte[] b) { Cab(s, "200 OK", tipo, b.Length); s.Write(b, 0, b.Length); }
  void Atender(TcpClient c) {
    c.ReceiveTimeout = 5000; c.SendTimeout = 60000;
    var s = c.GetStream(); var r = new StreamReader(s, Encoding.ASCII);
    var pedido = (r.ReadLine() ?? "").Split(' '); var ruta = pedido[1].Split('?')[0]; bool deck = false;
    string h, host = ""; while (!string.IsNullOrEmpty(h = r.ReadLine())) if (h.StartsWith("Host:", StringComparison.OrdinalIgnoreCase)) host = h.Substring(5).Trim(); else if (h.StartsWith("X-Radio:", StringComparison.OrdinalIgnoreCase)) deck = true;
    if (host != "127.0.0.1:" + Puerto) { Cab(s, "403 Forbidden", "text/plain", 0); return; }
    if (ruta == "/") Mandar(s, "text/html; charset=utf-8", File.ReadAllBytes(Path.Combine(Programa.Base, "ui", "index.html")));
    else if (ruta == "/cabina.js") Mandar(s, "text/javascript; charset=utf-8", File.ReadAllBytes(Path.Combine(Programa.Base, "ui", "cabina.js")));
    else if (ruta == "/temas.css") Mandar(s, "text/css; charset=utf-8", File.ReadAllBytes(Path.Combine(Programa.Base, "ui", "temas.css")));
    else if (ruta == "/cfg") Mandar(s, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(Cfg()));
    else if (ruta == "/estado" && deck) Mandar(s, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(Estado));
    else if (ruta == "/lista" && deck) Mandar(s, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(Lista));
    else if (ruta == "/clip" && deck) { int n; int.TryParse(pedido[1].Substring(pedido[1].IndexOf('=') + 1), out n); Clip(s, n); }
    else if (ruta == "/tapa" && deck) Mandar(s, "text/plain", Encoding.UTF8.GetBytes(Tapa));
    else if (ruta == "/orden" && pedido[0] == "POST" && deck) { // el encabezado propio impide que una página web mande órdenes
      var q = System.Web.HttpUtility.ParseQueryString(pedido[1].Contains("?") ? pedido[1].Substring(pedido[1].IndexOf('?') + 1) : "");
      Cab(s, Orden(q["op"] ?? "", q["v"] ?? "") ? "200 OK" : "503 Service Unavailable", "text/plain", 0);
    }
    else if (ruta == "/probar" && deck) Mandar(s, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(Probar(System.Web.HttpUtility.ParseQueryString(pedido[1].Substring(pedido[1].IndexOf('?') + 1))["u"] ?? "", 0))));
    else if (ruta.StartsWith("/s/")) Radio(s, int.Parse(ruta.Substring(3)));
    else Cab(s, "404 Not Found", "text/plain", 0);
  }
  // Dice si un enlace es audio directo, una lista (.m3u/.pls) o la página de una radio
  static object Probar(string u, int vuelta) {
    Uri x; if (!Uri.TryCreate(u, UriKind.Absolute, out x) || (x.Scheme != "http" && x.Scheme != "https")) return new { ok = false, error = "Ese enlace no es válido." };
    try {
      var q = (HttpWebRequest)WebRequest.Create(x); q.UserAgent = "Mozilla/5.0 RadioAuto/1.0"; q.Timeout = 12000; q.ReadWriteTimeout = 8000;
      using (var p = (HttpWebResponse)q.GetResponse()) using (var e = p.GetResponseStream()) {
        var tipo = (p.ContentType ?? "").ToLowerInvariant(); var nombre = p.Headers["icy-name"] ?? "";
        try {
          bool lista = tipo.Contains("mpegurl") || tipo.Contains("scpls") || x.AbsolutePath.EndsWith(".m3u") || x.AbsolutePath.EndsWith(".pls") || x.AbsolutePath.EndsWith(".m3u8");
          if (!lista && !tipo.Contains("html")) {
            if (tipo.StartsWith("audio/") || tipo.Contains("ogg")) return new { ok = true, url = u, nombre };
            return new { ok = false, error = "Ese enlace no es de audio ni la página de una radio." };
          }
          var b = new byte[65536]; var t = Encoding.UTF8.GetString(b, 0, Lleno(e, b, b.Length));
          if (lista) {
            if (t.Contains("#EXT-X-")) return new { ok = false, error = "Ese tipo de enlace (.m3u8) no se puede usar. Pegá el de la página donde se escucha la radio." };
            var m = System.Text.RegularExpressions.Regex.Match(t, @"https?://\S+");
            return m.Success && vuelta < 2 ? Probar(m.Value, vuelta + 1) : new { ok = false, error = "La lista no tiene ninguna radio adentro." };
          }
          var ti = System.Text.RegularExpressions.Regex.Match(t, @"<title[^>]*>([^<]*)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
          return new { ok = true, web = true, url = u, nombre = WebUtility.HtmlDecode(ti.Groups[1].Value).Trim() };
        } finally { q.Abort(); }
      }
    } catch (Exception e) { Programa.Log("probar: " + e.Message); return new { ok = false, error = "No se pudo conectar con ese enlace." }; }
  }
  static int Lleno(Stream e, byte[] b, int n) { int t = 0; while (t < n) { int k = e.Read(b, t, n - t); if (k <= 0) break; t += k; } return t; }
  void Radio(Stream s, int n) {
    var cfg = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(Cfg());
    var est = (Dictionary<string, object>)((System.Collections.ArrayList)cfg["estaciones"])[n];
    var q = (HttpWebRequest)WebRequest.Create((string)est["url"]);
    q.UserAgent = "RadioAuto/1.0"; q.Headers["Icy-MetaData"] = "1"; q.Timeout = 12000; q.ReadWriteTimeout = 20000;
    HttpWebResponse p;
    try { p = (HttpWebResponse)q.GetResponse(); } catch (Exception e) { Programa.Log("radio " + n + ": " + e.Message); Cab(s, "502 Bad Gateway", "text/plain", 0); return; }
    using (p) using (var e = p.GetResponseStream()) {
      var tipo = (p.ContentType ?? "").ToLowerInvariant();
      Cab(s, "200 OK", tipo.Contains("aac") ? "audio/aac" : tipo.Contains("ogg") ? "audio/ogg" : "audio/mpeg", -1);
      int cada; int.TryParse(p.Headers["icy-metaint"], out cada);
      var b = new byte[4096]; int falta = cada; string ult = "";
      try {
        while (true) {
          int k = e.Read(b, 0, cada > 0 ? Math.Min(b.Length, falta) : b.Length);
          if (k <= 0) break;
          s.Write(b, 0, k);
          if (cada > 0 && (falta -= k) == 0) {
            falta = cada; int m = e.ReadByte() * 16; if (m < 0) break;
            if (m > 0) {
              var mb = new byte[m]; if (Lleno(e, mb, m) < m) break;
              string t; try { t = new UTF8Encoding(false, true).GetString(mb); } catch { t = Encoding.GetEncoding(1252).GetString(mb); }
              int i = t.IndexOf("StreamTitle='"); if (i >= 0) { t = t.Substring(i + 13); int f = t.IndexOf("';"); if (f >= 0) t = t.Substring(0, f); if (t != ult) { ult = t; Titulo(n, t.Trim(' ', '-')); } }
            }
          }
        }
      } catch (IOException) { } finally { q.Abort(); }
    }
  }
}

class Spotify {
  public Action<object> Aviso; public volatile bool Activo; string ult = "", ultTiempo = "", temaTapa = "", tapa = "";
  GlobalSystemMediaTransportControlsSessionManager g;
  public Spotify() { var t = new Thread(Bucle) { IsBackground = true }; t.SetApartmentState(ApartmentState.MTA); t.Start(); }
  static T E<T>(Windows.Foundation.IAsyncOperation<T> o) { for (int i = 0; o.Status == Windows.Foundation.AsyncStatus.Started; i++) { if (i > 600) throw new TimeoutException(); Thread.Sleep(5); } return o.GetResults(); }
  GlobalSystemMediaTransportControlsSession Ses() {
    if (g == null) g = E(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
    var app = Programa.Prueba ? Environment.GetEnvironmentVariable("RADIO_SMTC") ?? "spotify" : "spotify";
    return g.GetSessions().FirstOrDefault(s => s.SourceAppUserModelId.IndexOf(app, StringComparison.OrdinalIgnoreCase) >= 0);
  }
  void Bucle() {
    while (true) {
      if (Activo) try { Mirar(); } catch (Exception e) { g = null; Programa.Log("spotify: " + e.Message); }
      Thread.Sleep(900);
    }
  }
  void Mirar() {
    var s = Ses(); string titulo = "", artista = ""; bool suena = false; int pos = 0, dur = 0;
    if (s != null) {
      var m = E(s.TryGetMediaPropertiesAsync()); titulo = m.Title; artista = m.Artist;
      suena = s.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
      var l0 = s.GetTimelineProperties(); // Spotify avisa cada tanto: entre aviso y aviso se suma lo que pasó
      var p0 = l0.Position; if (suena && l0.LastUpdatedTime.Year > 2000) p0 += DateTimeOffset.Now - l0.LastUpdatedTime;
      lock (this) if (l0.LastUpdatedTime < movido && (DateTimeOffset.Now - movido).TotalSeconds < 8) p0 = l0.StartTime + TimeSpan.FromSeconds(movidoA) + (suena ? DateTimeOffset.Now - movido : TimeSpan.Zero); // todavía no avisó el salto
      dur = (int)(l0.EndTime - l0.StartTime).TotalSeconds; pos = Math.Max(0, Math.Min(dur, (int)(p0 - l0.StartTime).TotalSeconds));
      if (titulo + artista != temaTapa) {
        tapa = "";
        if (m.Thumbnail != null) try {
          using (var e = E(m.Thumbnail.OpenReadAsync())) using (var l = new Windows.Storage.Streams.DataReader(e)) { var op = l.LoadAsync((uint)e.Size); while (op.Status == Windows.Foundation.AsyncStatus.Started) Thread.Sleep(5); var b = new byte[l.UnconsumedBufferLength]; l.ReadBytes(b); tapa = "data:image/jpeg;base64," + Convert.ToBase64String(b); }
        } catch { }
        temaTapa = titulo + artista;
      }
    } else { tapa = temaTapa = ""; }
    if (pos + "/" + dur != ultTiempo) { ultTiempo = pos + "/" + dur; Aviso(new { t = "tiempo", f = "spotify", pos, dur }); }
    var k = (s != null) + titulo + artista + suena + tapa.Length;
    if (k != ult) { ult = k; Aviso(new { t = "spotify", hay = s != null, titulo, artista, suena, tapa }); }
  }
  DateTimeOffset movido; int movidoA;
  public void Ir(int seg) {
    lock (this) { movido = DateTimeOffset.Now; movidoA = seg; }
    Task.Run(() => { try { var s = Ses(); if (s != null) { E(s.TryChangePlaybackPositionAsync((s.GetTimelineProperties().StartTime + TimeSpan.FromSeconds(seg)).Ticks)); } } catch (Exception e) { Programa.Log("spotify tiempo: " + e.Message); } });
  }
  public void Op(string op) {
    Task.Run(() => { try {
      var s = op == "abrir" ? null : Ses();
      if (op == "abrir") Process.Start("spotify:");
      else if (s != null) { if (op == "sig") E(s.TrySkipNextAsync()); else if (op == "ant") E(s.TrySkipPreviousAsync()); else if (op == "pausa") E(s.TryPauseAsync()); else E(s.TryPlayAsync()); }
    } catch (Exception e) { Programa.Log("spotify " + op + ": " + e.Message); } });
  }
}

class VentanaWeb : Form {
  public WebView2 V = new WebView2 { Dock = DockStyle.Fill }; public Action AlCerrar;
  public const string Titulo = "Elegí tu música y cerrá esta ventana";
  public VentanaWeb() {
    Text = Titulo; StartPosition = FormStartPosition.Manual; ShowInTaskbar = false; TopMost = true;
    Size = new Size(1150, 760); Location = new Point(-20000, 0); Controls.Add(V);
    FormClosing += (s, e) => { if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Esconder(); if (AlCerrar != null) AlCerrar(); } };
  }
  protected override bool ShowWithoutActivation { get { return true; } }
  // fuera de la pantalla en vez de oculta, así la página sigue sonando
  public void Esconder() { Normal = false; Estilo(false); Opacity = 1; var b = new Rectangle(-20000, 0, 1150, 760); if (Bounds != b) Bounds = b; }
  public bool Normal; // a la vista como ventana común, para elegir o iniciar sesión
  [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
  [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
  void Estilo(bool atraviesa) { int e = GetWindowLong(Handle, -20), n = atraviesa ? e | 0x08080020 : e & ~0x08000020; if (n != e) SetWindowLong(Handle, -20, n); }
  // sin bordes, mostrando solo el video; en chico los clics la atraviesan
  public void Poner(Rectangle b, double opacidad, bool tocable) { if (FormBorderStyle != FormBorderStyle.None) FormBorderStyle = FormBorderStyle.None; if (Bounds != b) Bounds = b; if (Opacity != opacidad) Opacity = opacidad; Estilo(!tocable); }
  public void Mostrar() { Normal = true; FormBorderStyle = FormBorderStyle.Sizable; Opacity = 1; Estilo(false); var a = Screen.PrimaryScreen.WorkingArea; Size = new Size(Math.Min(1150, a.Width), Math.Min(760, a.Height)); Location = new Point(a.X + (a.Width - Width) / 2, a.Y + (a.Height - Height) / 2); Activate(); }
}

class Radio : Form {
  [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
  [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
  [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint m, uint k);
  [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
  [DllImport("user32.dll")] static extern bool ReleaseCapture();
  [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
  [StructLayout(LayoutKind.Sequential)] struct XEstado { public uint n; public ushort b; public byte lt, rt; public short lx, ly, rx, ry; }
  [DllImport("xinput1_4.dll")] static extern int XInputGetState(int i, out XEstado e);

  readonly WebView2 ui = new WebView2 { Dock = DockStyle.Fill }; VentanaWeb web; string webUrl = ""; CoreWebView2Environment env;
  readonly Servidor srv = new Servidor(); readonly Spotify sp = new Spotify(); Camara cam; volatile int dentroJuego = -1; readonly NotifyIcon icono;
  readonly JavaScriptSerializer js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
  readonly string rutaCfg = Path.Combine(Programa.Datos, "config.json"); volatile string cfg;
  object sonido; IntPtr juego; uint pidJuego; float dpi; bool webLista, porMandar; object pendiente; bool chica, eraMia; string miniPos = "ad"; double miniTam = 1, miniOp = .65; Point lugar; bool f9; volatile bool listo; int mandoAntes, sinMando, mantiene; readonly Dictionary<int, bool> antes = new Dictionary<int, bool>();
  int volSpotify = -1, volNuevo = -1;

  public Radio() {
    Text = "Radio SnowRunner"; FormBorderStyle = FormBorderStyle.None; TopMost = true; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; BackColor = Color.Black;
    float d; using (var g = CreateGraphics()) d = g.DpiX / 96f;
    dpi = d; Size = new Size((int)(860 * d), (int)(400 * d)); var a = Screen.PrimaryScreen.WorkingArea;
    Location = Programa.Prueba ? new Point(-20000, 0) : new Point(a.X + (a.Width - Width) / 2, a.Bottom - Height - 20);
    lugar = Location; Redondear(36);
    Controls.Add(ui);
    cfg = Cargar();
    srv.PedirClip = () => { if (listo) BeginInvoke((Action)(() => { if (web != null && webUrl.Contains("www.youtube.com")) AWeb(new { t = "clip" }); })); };
    srv.Cfg = () => cfg; srv.Orden = (op, v) => { if (!listo) return false; if (op == "mostrar") BeginInvoke((Action)Alternar); else if (op == "abrir") BeginInvoke((Action)Abrir); else if (Programa.Prueba && op == "ventana") BeginInvoke((Action)(() => { ventanaPrueba = (IntPtr)long.Parse(v); reloj.Start(); })); else Ui(new { t = "orden", op, v }); return true; }; srv.Titulo = (n, x) => Ui(new { t = "titulo", n, x }); sp.Aviso = o => Ui(o);
    Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); icono = new NotifyIcon { Icon = Icon, Text = "Radio de auto (Ctrl + F9)", Visible = true, ContextMenu = new ContextMenu(new[] {
      new MenuItem("Mostrar la radio", (s, e) => Abrir()), new MenuItem("Cerrar la radio", (s, e) => Close()) }) };
    icono.DoubleClick += (s, e) => Abrir();
    Load += async (s, e) => { try { await Iniciar(); } catch (Exception x) { Programa.Log(x.ToString()); MessageBox.Show("No se pudo abrir la radio:\n" + x.Message, "Radio"); Close(); } };
    FormClosed += (s, e) => { icono.Visible = false; DevolverSpotify(); };
  }
  string Cargar() {
    var deFabrica = js.Deserialize<List<Dictionary<string, object>>>(File.ReadAllText(Path.Combine(Programa.Base, "ui", "estaciones.json")));
    Func<Dictionary<string, object>, string> clave = e => (string)(e.ContainsKey("url") ? e["url"] : e["web"]);
    try {
      // las emisoras de fábrica que salieron después se agregan una sola vez: si las quitan, no vuelven
      var c = js.Deserialize<Dictionary<string, object>>(File.ReadAllText(rutaCfg));
      var vistas = c.ContainsKey("vistas") ? ((System.Collections.ArrayList)c["vistas"]).Cast<string>().ToList() : deFabrica.Take(10).Select(clave).ToList();
      var est = (System.Collections.ArrayList)c["estaciones"]; var hay = est.Cast<Dictionary<string, object>>().Select(clave).ToList();
      foreach (var e in deFabrica.Where(e => e.ContainsKey("antes"))) { // cambió la señal de una emisora: se reemplaza donde esté, con su número y su nombre
        string a = (string)e["antes"], b = clave(e); bool esta = hay.Contains(b);
        for (int i = est.Count - 1; i >= 0; i--) { var v = (Dictionary<string, object>)est[i]; if (clave(v) != a) continue; if (esta) continue; v.Remove("web"); v.Remove("url"); v["url"] = b; esta = true; hay.Add(b); }
        if (c.ContainsKey("memorias")) { var m = (System.Collections.ArrayList)c["memorias"]; for (int i = 0; i < m.Count; i++) if ((string)m[i] == a) m[i] = b; }
        if (vistas.Contains(a) && !vistas.Contains(b)) vistas.Add(b);
      }
      foreach (var e in deFabrica) if (!vistas.Contains(clave(e))) { vistas.Add(clave(e)); if (!hay.Contains(clave(e))) est.Add(e); }
      c["vistas"] = vistas; c["version"] = Programa.Version; return js.Serialize(c);
    } catch { }
    return "{\"version\":\"" + Programa.Version + "\",\"vol\":0.6,\"dentro\":false,\"fuera\":0.3,\"fuente\":\"radio\",\"ultima\":0,\"vistas\":" + js.Serialize(deFabrica.Select(clave)) + ",\"estaciones\":" + js.Serialize(deFabrica) + "}";
  }
  async Task Iniciar() {
    var o = new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required --disable-background-timer-throttling --disable-renderer-backgrounding --disable-backgrounding-occluded-windows --disable-features=CalculateNativeWinOcclusion" + (Programa.Prueba ? " --remote-debugging-port=9333" : ""));
    o.AreBrowserExtensionsEnabled = true; // para el bloqueador de anuncios, si se prende
    env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Programa.Datos, "navegador"), o);
    await ui.EnsureCoreWebView2Async(env);
    ui.CoreWebView2.IsMuted = Programa.Prueba;
    ui.CoreWebView2.Settings.AreDevToolsEnabled = false; ui.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false; ui.CoreWebView2.Settings.IsStatusBarEnabled = false; ui.CoreWebView2.Settings.IsZoomControlEnabled = false;
    ui.CoreWebView2.WebMessageReceived += (s, e) => Recibir(e.WebMessageAsJson);
    ui.CoreWebView2.ProcessFailed += (s, e) => { Programa.Log("navegador: " + e.ProcessFailedKind + " " + e.Reason + " " + e.ExitCode); if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited || e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited) BeginInvoke((Action<bool>)Recuperar, e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited); };
    ui.CoreWebView2.Navigate("http://127.0.0.1:" + srv.Puerto + "/");
    var t = new System.Windows.Forms.Timer { Interval = 30 }; t.Tick += (s, e) => Teclas(); reloj = t; if (!Programa.Prueba) t.Start();
  }
  readonly Stopwatch vida = Stopwatch.StartNew();
  // Si se cae el navegador interno: se recarga la página o se vuelve a abrir la radio (como mucho 8 veces seguidas).
  // Pasa al arrancar si RivaTuner (RTSSHooks64.dll) se mete en el navegador.
  void Recuperar(bool todo) {
    listo = false;
    if (!todo) { ui.CoreWebView2.Reload(); return; }
    int n = vida.Elapsed.TotalMinutes > 2 ? 0 : Programa.Intento;
    if (n < 8) Process.Start(Application.ExecutablePath, "--intento=" + (n + 1) + (Programa.Prueba ? " --prueba" : "") + (chica || Programa.Chica ? " --chica" : ""));
    Close();
  }
  void Ui(object o) { try { BeginInvoke((Action)(() => { if (listo) ui.CoreWebView2.PostWebMessageAsJson(js.Serialize(o)); })); } catch (InvalidOperationException) { } }
  void AWeb(object o) { if (web != null && web.V.CoreWebView2 != null) web.V.CoreWebView2.PostWebMessageAsJson(js.Serialize(o)); }

  async void Recibir(string j) {
    try {
      var d = js.Deserialize<Dictionary<string, object>>(j); Func<string, string> x = k => d.ContainsKey(k) ? Convert.ToString(d[k]) : "";
      switch (x("c")) {
        case "guardar": cfg = js.Serialize(d["cfg"]); Guardar(); break;
        case "sonido":
          sonido = new { t = "sonido", vol = d["vol"], dentro = d["dentro"] /* null: sonido normal */, fuera = d["fuera"] }; AWeb(sonido);
          if ((bool)d["spotify"]) { double v = Convert.ToDouble(d["vol"]) * (!false.Equals(d["dentro"]) ? 1 : Convert.ToDouble(d["fuera"])); VolumenSpotify((int)Math.Round(v * 100)); }
          break;
        case "estado": srv.Estado = js.Serialize(d["e"]); srv.Tapa = x("tapa"); break;
        case "fuente": sp.Activo = x("f") == "spotify"; if (!sp.Activo) DevolverSpotify(); break;
        case "spotify": sp.Op(x("op")); break;
        case "pos": { int seg = (int)Convert.ToDouble(d["v"]); if (x("f") == "spotify") sp.Ir(seg); else AWeb(new { t = "pos", v = seg }); break; }
        case "web": await AbrirWeb(x("url")); break;
        case "webpausa": AWeb(new { t = "pausa" }); break;
        case "websigue": AWeb(new { t = "sigue" }); break;
        case "websalto": AWeb(new { t = x("op") }); break;
        case "yt": // búsqueda, cola o tema elegido
          var pedido = new { t = x("op"), q = x("q") }; if (x("op") == "ytbuscar" || x("op") == "ytcola" || x("op") == "ytmias") srv.Lista = "{\"modo\":\"buscando\",\"items\":[]}";
          var lugarYt = x("f") == "ytv" ? "https://www.youtube.com/" : YT;
          if (webUrl == lugarYt && webLista && !porMandar) AWeb(pedido); else if (webUrl == lugarYt && porMandar) pendiente = pedido; // recién abierta: vale lo último que se pidió
          else { pendiente = pedido; await AbrirWeb(lugarYt); }
          break;
        case "ytlado": if (webUrl == (x("f") == "ytv" ? "https://www.youtube.com/" : YT) && webLista) AWeb(new { t = "ytlado" }); break;
        case "lista": Lado((bool)d["si"]); break;
        case "ytentrar": case "ytsalir": await Cuenta(x("c") == "ytentrar", x("f") == "ytv" ? "https://www.youtube.com/" : YT); break;
        case "anuncios": await PonerAnuncios(d.ContainsKey("si") ? (bool?)d["si"] : null); break;
        case "buscarver": case "instalarver": {
          bool poner = x("c") == "instalarver"; var nv = nueva;
          var tarea = Task.Run(() => {
            try {
              if (poner && nv != null) { Actualizador.Instalar(nv); BeginInvoke((Action)Reabrir); return; }
              nueva = nv = Actualizador.Buscar(); BeginInvoke((Action)(() => Ui(new { t = "version", hay = nv.Hay, version = nv.version, notas = nv.notas })));
            } catch (Exception e) {
              Programa.Log("actualizar: " + e);
              var m = e is Actualizador.Bloqueada ? "Tu antivirus frenó la actualización. Quedó la versión que tenías. Mirá el Historial de protección de Windows." : e is UnauthorizedAccessException ? "No se puede escribir en la carpeta de la radio. Movela a otro lugar, por ejemplo al Escritorio." : e is WebException ? "No se pudo conectar. Revisá internet y probá de nuevo." : "No se pudo instalar: " + e.Message.TrimEnd('.') + ". Quedó la versión que tenías.";
              BeginInvoke((Action)(() => Ui(new { t = "version", error = m })));
            }
          });
          break; }
        case "webver": await AbrirWeb(YT); web.Mostrar(); break;
        case "video": hayVideo = (bool)d["hay"]; tapado = (bool)d["tapado"]; if (d.ContainsKey("w")) { Func<string, int> z = k => (int)Math.Round(Convert.ToDouble(d[k])); hueco = new Rectangle(z("x"), z("y"), z("w"), z("h")); } AcomodarVideo(); break;
        case "maximizar": Maximizar(!max); break;
        case "apagar": Close(); break;
        case "listo": listo = true; AvisarJuego(); Ui(new { t = "vista", mini = chica }); if (Programa.Chica) { Programa.Chica = false; Achicar(); } if (cam == null) cam = new Camara { Aviso = v => { dentroJuego = v ? 1 : 0; Ui(new { t = "dentro", v }); } }; else if (dentroJuego >= 0) Ui(new { t = "dentro", v = dentroJuego == 1 }); break;
        case "ocultar": Achicar(); break;
        case "mini": miniPos = x("pos"); miniTam = Convert.ToDouble(d["tam"]); miniOp = Convert.ToDouble(d["op"]) / 100; if (chica) Acomodar(); break;
        case "foco": Activate(); ui.Focus(); break;
        case "mover": ReleaseCapture(); SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); break;
      }
    } catch (Exception e) { Programa.Log("mensaje: " + e); }
  }
  void Guardar() {
    for (int i = 0; ; i++) try { // el antivirus puede tener el archivo tomado un instante
      File.WriteAllText(rutaCfg + ".tmp", cfg);
      if (File.Exists(rutaCfg)) File.Replace(rutaCfg + ".tmp", rutaCfg, null); else File.Move(rutaCfg + ".tmp", rutaCfg);
      return;
    } catch (IOException) { if (i == 5) throw; Thread.Sleep(40); }
  }
  // La cuenta de Google vale para YouTube Music y para YouTube. Queda guardada solo en esta PC (carpeta datos). La contraseña se escribe en la página de Google.
  bool entrando; const string YT = "https://music.youtube.com/";
  async Task Cuenta(bool entrar, string lugar) {
    webPedida = lugar; if (webIniciando == null) webIniciando = IniciarWeb();
    await webIniciando; webUrl = lugar; webLista = false; entrando = entrar;
    if (!entrar) { web.V.CoreWebView2.CookieManager.DeleteAllCookies(); web.V.CoreWebView2.Navigate(lugar); return; }
    web.V.CoreWebView2.Navigate("https://accounts.google.com/ServiceLogin?service=youtube&continue=" + Uri.EscapeDataString("https://www.youtube.com/signin?action_handle_signin=true&app=desktop&next=" + Uri.EscapeDataString(lugar)));
    web.Text = "Iniciá sesión con tu cuenta de Google. Al terminar se cierra sola"; if (!Programa.Prueba || Programa.Visible) web.Mostrar();
  }
  void FinCuenta() { entrando = false; web.Text = VentanaWeb.Titulo; web.Esconder(); }
  // sin «si» solo cuenta cómo está; cada tanto, si está prendido, busca la versión nueva del bloqueador
  bool anunciosAnda;
  async Task PonerAnuncios(bool? si) {
    if (anunciosAnda) return; anunciosAnda = true; string error = null; var p = ui.CoreWebView2.Profile;
    try {
      bool antes = await Anuncios.Prendido(p);
      if (si != null || antes) await Anuncios.Poner(p, si ?? true);
      if (si != null && si != antes) { await Task.Delay(2000); if (web != null && webUrl.Contains("youtube.com") && !entrando && web.V.CoreWebView2 != null) web.V.CoreWebView2.Reload(); }
    } catch (Exception e) { Programa.Log("bloqueador: " + e); error = e is System.Net.WebException ? "No se pudo descargar. Revisá internet y probá de nuevo." : "No se pudo poner el bloqueador."; }
    finally { anunciosAnda = false; }
    bool ahora = false; try { ahora = await Anuncios.Prendido(p); } catch { }
    Ui(new { t = "anuncios", si = ahora, error = si == null ? null : error });
  }
  volatile Actualizador.Nueva nueva;
  void Reabrir() { Process.Start(Application.ExecutablePath, "--intento=1" + (Programa.Prueba ? " --prueba" : "")); Close(); }
  // ---- el video de YouTube: en el hueco de la radio grande, debajo de la chica o en toda la pantalla ----
  bool hayVideo, tapado, max; Rectangle hueco;
  void AcomodarVideo() {
    if (web == null || web.Normal) return;
    if (!hayVideo) { if (max) { max = false; AWeb(new { t = "max", v = false }); } web.Esconder(); return; }
    if (max) { var b = Screen.FromControl(this).Bounds; if (Programa.Prueba && !Programa.Visible) b.X -= 20000; web.Poner(b, 1, true); }
    else if (chica) {
      if (miniPos == "no") { web.Esconder(); return; }
      int h = Width * 9 / 16, e = (int)(6 * dpi); web.Poner(new Rectangle(Left, miniPos.StartsWith("b") ? Top - h - e : Bottom + e, Width, h), Opacity, false);
    }
    else if (tapado || hueco.Width < 50) web.Esconder();
    else web.Poner(new Rectangle(Left + hueco.X, Top + hueco.Y, hueco.Width, hueco.Height), 1, true);
  }
  void Maximizar(bool v) {
    if (v && !hayVideo) return;
    if (v && chica) Abrir(); max = v; AWeb(new { t = "max", v }); AcomodarVideo();
    if (Programa.Prueba) return; if (v) { web.Activate(); web.V.Focus(); } else { Activate(); ui.Focus(); }
  }
  protected override void OnLocationChanged(EventArgs e) { base.OnLocationChanged(e); if (!chica && !max && hayVideo) AcomodarVideo(); }
  Task webIniciando; string webPedida = "";
  async Task AbrirWeb(string url) {
    webPedida = url; // si piden otra mientras el navegador arranca, vale la última
    if (webIniciando == null) webIniciando = IniciarWeb();
    await webIniciando; if (webPedida != url) return;
    // YouTube Music no se recarga si ya está abierto; una radio sí, porque su clave vence
    if (url == webUrl && url.Contains("youtube.com")) { AWeb(new { t = "sigue" }); return; }
    webUrl = url; webLista = false; web.V.CoreWebView2.Navigate(url);
  }
  async Task IniciarWeb() {
      web = new VentanaWeb { Owner = this }; web.Show(); // siempre por encima de la radio, que le deja su hueco
      web.AlCerrar = () => { if (entrando) { FinCuenta(); web.V.CoreWebView2.Navigate(webUrl); } AcomodarVideo(); }; // cerró sin entrar
      await web.V.EnsureCoreWebView2Async(env);
      var c = web.V.CoreWebView2; c.IsMuted = Programa.Prueba;
      c.NewWindowRequested += (s, e) => { if (webUrl != YT && !entrando) e.Handled = true; }; // publicidad emergente
      c.WebMessageReceived += (s, e) => {
        var crudo = e.WebMessageAsJson;
        if (crudo.StartsWith("\"F")) { if (webUrl.Contains("www.youtube.com") && crudo.Length < 2000000) try { srv.PonerClip(Convert.FromBase64String(e.TryGetWebMessageAsString().Substring(1))); } catch (FormatException) { } return; } // una foto del video para el celular
        var d = js.Deserialize<Dictionary<string, object>>(crudo);
        if ((string)d["c"] == "video") { if ((string)d["op"] == "max") Maximizar(!max); else if (max) Maximizar(false); else Achicar(); }
        else if ((string)d["c"] == "ytaviso") { d["t"] = "ytaviso"; Ui(d); }
        else if ((string)d["c"] == "nota") Programa.Log(Convert.ToString(d["x"]));
        else if ((string)d["c"] == "tiempo") { d.Remove("c"); d["t"] = "tiempo"; Ui(d); }
        else if ((string)d["c"] == "weblista") { webLista = true; if (sonido != null) AWeb(sonido); if (pendiente != null && !porMandar && webUrl.Contains("youtube.com")) { porMandar = true; Task.Delay(1500).ContinueWith(_ => BeginInvoke((Action)(() => { var q = pendiente; pendiente = null; porMandar = false; if (q != null) AWeb(q); }))); } }
        else if ((string)d["c"] == "ytsesion") { if (entrando && (bool)d["si"]) FinCuenta(); d["t"] = "ytsesion"; Ui(d); }
        else if ((string)d["c"] == "ytlista") { d.Remove("c"); if ((string)d["modo"] != "lado") srv.Lista = js.Serialize(d); d["t"] = "ytlista"; Ui(d); } else if ((string)d["c"] == "web") { d["t"] = "web"; d.Remove("c"); Ui(d); }
      };
      await c.AddScriptToExecuteOnDocumentCreatedAsync(File.ReadAllText(Path.Combine(Programa.Base, "ui", "cabina.js")) + "\n" + File.ReadAllText(Path.Combine(Programa.Base, "ui", "web.js")));
  }

  // Spotify no deja filtrar su sonido: se maneja su volumen en el mezclador y al salir se le devuelve el que tenía
  void VolumenSpotify(int v) { volNuevo = v; Task.Run(() => { lock (sp) { try { if (volSpotify < 0) volSpotify = DeckAudio.Leer("Spotify"); if (v == volNuevo && volSpotify >= 0) DeckAudio.Programa("Spotify", "fijar", v); } catch { } } }); }
  void DevolverSpotify() { lock (sp) { volNuevo = -1; if (volSpotify >= 0) { try { DeckAudio.Programa("Spotify", "fijar", volSpotify); } catch { } volSpotify = -1; } } }

  protected override bool ShowWithoutActivation { get { return true; } }
  protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x80; return c; } }
  [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
  [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
  void Redondear(int radio) { using (var p = new GraphicsPath()) { int r = (int)(radio * dpi); p.AddArc(0, 0, r, r, 180, 90); p.AddArc(Width - r, 0, r, r, 270, 90); p.AddArc(Width - r, Height - r, r, r, 0, 90); p.AddArc(0, Height - r, r, r, 90, 90); p.CloseFigure(); var v = Region; Region = new Region(p); if (v != null) v.Dispose(); } }
  // Radio chica: transparente y los clics la atraviesan, para no molestar al jugar
  void Acomodar() {
    var b = (juego != IntPtr.Zero ? Screen.FromHandle(juego) : Screen.PrimaryScreen).Bounds; int m = (int)(16 * dpi);
    Region = null; Size = new Size((int)(300 * dpi * miniTam), (int)(54 * dpi * miniTam));
    Location = Programa.Prueba && !Programa.Visible ? new Point(-20000, 0) : new Point(miniPos.EndsWith("i") ? b.Left + m : b.Right - Width - m, miniPos.StartsWith("b") ? b.Bottom - Height - m : b.Top + m);
    Redondear((int)(18 * miniTam)); Opacity = Math.Max(.2, Math.Min(1, miniOp));
    SetWindowLong(Handle, -20, GetWindowLong(Handle, -20) | 0x08080020);
    if (miniPos == "no") Hide(); else Show();
    AcomodarVideo();
  }
  // la lista al costado: la ventana crece a la derecha y, si no entra en la pantalla, se corre lo justo; al cerrarla vuelve
  bool lado; int corrida; Point corridaA; Size Grande { get { return new Size((int)((lado ? 1160 : 860) * dpi), (int)(400 * dpi)); } }
  void Lado(bool si) {
    if (si == lado) return; lado = si; var l = chica ? lugar : Location; var b = Screen.FromPoint(new Point(l.X + (int)(430 * dpi), l.Y + 50)).WorkingArea;
    if (si) { corrida = Programa.Prueba && !Programa.Visible ? 0 : Math.Max(0, Math.Min(l.X - b.Left, l.X + Grande.Width - b.Right)); l.X -= corrida; corridaA = l; } else { if (l == corridaA) l.X += corrida; corrida = 0; } // si la arrastraron, se queda donde está
    if (chica) { lugar = l; return; }
    Region = null; Location = l; Size = Grande; Redondear(36); AcomodarVideo();
  }
  void Achicar() { if (max) { max = false; AWeb(new { t = "max", v = false }); } if (!chica) { chica = true; lugar = Location; Ui(new { t = "vista", mini = true }); Acomodar(); } if (juego != IntPtr.Zero && !Programa.Prueba) SetForegroundWindow(juego); }
  void Abrir() {
    if (chica) { chica = false; SetWindowLong(Handle, -20, GetWindowLong(Handle, -20) & ~0x08000020); Opacity = 1; Region = null; Size = Grande; Location = lugar; Redondear(36); Ui(new { t = "vista", mini = false }); }
    Show(); AcomodarVideo(); Activate(); ui.Focus();
  }
  void Alternar() { if (max) Maximizar(false); else if (chica) Abrir(); else Achicar(); }
  protected override void WndProc(ref Message m) { if (m.Msg == 0x312) { int id = (int)m.WParam; if (id < 10) Alternar(); else if (id < 10 + Acciones.Length) Tecla(Acciones[id - 10]); } base.WndProc(ref m); }
  bool Recien(int k) { bool a = (GetAsyncKeyState(k) & 0x8000) != 0, b; antes.TryGetValue(k, out b); antes[k] = a; return a && !b; }
  bool CamaraAuto { get { return cam != null && cam.Hay; } }
  void Tecla(string k) { Ui(new { t = "tecla", k }); }

  // ---- qué juego hay: en los no calibrados, sonido normal y teclas con Ctrl ----
  IntPtr ultVentana, ventanaPrueba; bool ultJuego, ctrl, ctrlF9; int vuelta; string nombreJuego = ""; System.Windows.Forms.Timer reloj;
  bool Calibrado { get { return nombreJuego == Juegos.Calibrado; } }
  void AvisarJuego() { Ui(new { t = "juego", nombre = nombreJuego, cabina = Calibrado }); }
  void PonerJuego(IntPtr h, uint p, string n) { bool otro = n != nombreJuego; juego = h; pidJuego = p; nombreJuego = n; if (otro) AvisarJuego(); }
  bool EsJuego(IntPtr h) {
    if (h == ultVentana && (ultJuego || vuelta % 30 != 0)) return ultJuego; // una ventana puede pasar a pantalla completa después
    ultVentana = h; ultJuego = false; if (h == IntPtr.Zero || h == Handle || (web != null && h == web.Handle)) return false;
    uint p; GetWindowThreadProcessId(h, out p); string n = null; try { n = Juegos.Nombre(h, p); } catch { }
    if (n != null) { ultJuego = true; PonerJuego(h, p, n); }
    return ultJuego;
  }
  void Teclas() {
    vuelta++; var h = Programa.Prueba ? ventanaPrueba : GetForegroundWindow(); bool enJuego = EsJuego(h), mia = h == Handle || (web != null && !web.Normal && h == web.Handle), propio = enJuego && Calibrado;
    if (!Programa.Prueba) {
      if (!ctrlF9) ctrlF9 = RegisterHotKey(Handle, 2, 0x4002, 0x78);
      if (propio || mia) { if (!f9) f9 = RegisterHotKey(Handle, 1, 0x4000, 0x78); } else if (f9) { UnregisterHotKey(Handle, 1); f9 = false; }
      // en otros juegos las teclas van con Ctrl, porque solas suelen tener otro uso (en los de SCS, F7 es la asistencia)
      if (enJuego && !propio) { if (!ctrl) { ctrl = true; for (int i = 0; i < ConCtrl.Length; i++) RegisterHotKey(Handle, 10 + i, i < 4 ? 0x4002u : 2u, (uint)ConCtrl[i]); } }
      else if (ctrl) { ctrl = false; for (int i = 0; i < ConCtrl.Length; i++) UnregisterHotKey(Handle, 10 + i); }
    }
    if (enJuego && eraMia && !chica) Achicar(); if (enJuego || mia) eraMia = mia; // al volver al juego se achica sola
    bool tec1 = Recien(0x31), cor = Recien(0x7A); var toca = new bool[6]; for (int i = 0; i < 6; i++) toca[i] = Recien(ConCtrl[i]);
    if (propio && (cor || (tec1 && !CamaraAuto))) Tecla("camara"); // la tecla 1 solo hace falta si no se pudo leer la cámara
    if (propio || mia) for (int i = 0; i < 6; i++) if (toca[i]) Tecla(Acciones[i]);
    if (enJuego || mia) Mando(enJuego);
    if (vuelta % 60 == 0) {
      if (pidJuego != 0) { try { Process.GetProcessById((int)pidJuego).Dispose(); } catch { bool era = Calibrado; PonerJuego(IntPtr.Zero, 0, ""); ultVentana = IntPtr.Zero; if (era) Ui(new { t = "juegocerrado" }); } }
      else { IntPtr v; uint p; string n; if (!Programa.Prueba && Juegos.Abierto(out v, out p, out n)) PonerJuego(v, p, n); }
    }
  }
  static readonly int[] ConCtrl = { 0x75, 0x76, 0x77, 0x79, 0x21, 0x22 }; static readonly string[] Acciones = { "ant", "pausa", "sig", "fuente", "mas", "menos" };
  void Mando(bool enJuego) {
    if (sinMando > 0) { sinMando--; return; }
    XEstado e; bool hay = false; int b = 0;
    for (int i = 0; i < 4; i++) if (XInputGetState(i, out e) == 0) { hay = true; b |= e.b; }
    if (!hay) { sinMando = 70; mandoAntes = 0; return; }
    int n = b & ~mandoAntes; mandoAntes = b;
    if (enJuego && Calibrado && (n & 0x80) != 0 && !CamaraAuto) Tecla("camara"); // R3
    if ((b & 0x300) == 0x300) { if (++mantiene == (enJuego && !Calibrado ? 34 : 18)) Alternar(); } else mantiene = 0; // LB + RB
    if (!chica && !enJuego) { if ((n & 8) != 0) Tecla("sig"); if ((n & 4) != 0) Tecla("ant"); if ((n & 1) != 0) Tecla("mas"); if ((n & 2) != 0) Tecla("menos"); if ((n & 0x1000) != 0) Tecla("pausa"); if ((n & 0x4000) != 0) Tecla("fuente"); if ((n & 0x2000) != 0) { if (max) Maximizar(false); else Achicar(); } }
  }
}
