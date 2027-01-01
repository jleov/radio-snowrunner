// Busca e instala la última versión publicada en GitHub. No toca la carpeta «datos».
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

static class Actualizador {
  static string Origen { get { var p = Programa.Prueba ? Environment.GetEnvironmentVariable("RADIO_ORIGEN") : null; return p ?? "https://raw.githubusercontent.com/jleov/radio-snowrunner/"; } }
  public static byte[] Bajar(string ruta) { return BajarDe(Origen + ruta); }
  public static byte[] BajarDe(string url) { using (var w = new WebClient()) { w.Headers["User-Agent"] = "RadioSnowRunner"; return w.DownloadData(url); } }
  public static void Comprobar(byte[] b, string sha256) { using (var h = SHA256.Create()) if (!BitConverter.ToString(h.ComputeHash(b)).Replace("-", "").Equals(sha256, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("la descarga llegó dañada"); }

  public class Nueva { public string version = "", sha256 = "", notas = ""; public bool Hay { get { return new Version(version) > new Version(Programa.Version); } } }
  public static Nueva Buscar() {
    var n = new JavaScriptSerializer().Deserialize<Nueva>(Encoding.UTF8.GetString(Bajar("main/descarga/version.json?t=" + DateTime.UtcNow.Ticks)));
    if (!Regex.IsMatch(n.version, @"^\d+\.\d+\.\d+$")) throw new InvalidDataException("versión no válida");
    return n;
  }

  // El antivirus frenó la actualización: no se insiste ni se esquiva, se avisa y queda la versión que había
  public class Bloqueada : Exception { public Bloqueada(Exception x) : base("el antivirus bloqueó la versión nueva", x) { } }
  static bool EsAntivirus(Exception x) { return x is IOException && ((x.HResult & 0xFFFF) == 225 || (x.HResult & 0xFFFF) == 226); }

  public static void Instalar(Nueva n) {
    var zip = Bajar("v" + n.version + "/descarga/RadioSnowRunner.zip");
    Comprobar(zip, n.sha256);
    var raiz = Path.GetFullPath(Programa.Base); var nuevos = new List<string>(); var puestos = new List<string[]>();
    try {
      // primero se escribe todo al lado, y recién cuando está completo se cambia
      using (var z = new ZipArchive(new MemoryStream(zip))) foreach (var e in z.Entries) {
        var nombre = e.FullName.Replace('\\', '/'); int b = nombre.IndexOf('/'); if (b < 0 || nombre.EndsWith("/")) continue;
        nombre = nombre.Substring(b + 1); var destino = Path.GetFullPath(Path.Combine(raiz, nombre));
        if (!destino.StartsWith(raiz, StringComparison.OrdinalIgnoreCase) || nombre.StartsWith("datos", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("archivo no esperado: " + nombre);
        byte[] c; using (var m = new MemoryStream()) { using (var s = e.Open()) s.CopyTo(m); c = m.ToArray(); }
        if (File.Exists(destino) && new FileInfo(destino).Length == c.Length && File.ReadAllBytes(destino).SequenceEqual(c)) continue;
        Directory.CreateDirectory(Path.GetDirectoryName(destino)); File.WriteAllBytes(destino + ".nuevo", c); nuevos.Add(destino);
      }
      var marca = "." + DateTime.Now.ToString("HHmmss") + ".viejo"; // un .exe o .dll en uso no se puede pisar, pero sí renombrar
      foreach (var d in nuevos) { string v = null; if (File.Exists(d)) { v = d + marca; File.Move(d, v); } puestos.Add(new[] { d, v }); File.Move(d + ".nuevo", d); }
      // el antivirus puede tardar un momento en revisarlos: se confirma que sigan ahí antes de dar por hecho el cambio
      if (nuevos.Count > 0) { System.Threading.Thread.Sleep(2500); foreach (var d in nuevos) using (var s = File.OpenRead(d)) s.ReadByte(); }
    } catch (Exception causa) {
      bool virus = EsAntivirus(causa) || (causa is FileNotFoundException && nuevos.Count > 0);
      foreach (var p in Enumerable.Reverse(puestos)) try { if (File.Exists(p[0])) File.Delete(p[0]); if (p[1] != null) File.Move(p[1], p[0]); } catch (Exception x) { Programa.Log("volver atrás: " + x.Message); }
      foreach (var d in nuevos) try { File.Delete(d + ".nuevo"); } catch { }
      if (virus) throw new Bloqueada(causa); throw;
    }
  }
  public static void Limpiar() {
    foreach (var c in new[] { Programa.Base, Path.Combine(Programa.Base, "ui") }) foreach (var f in Directory.GetFiles(c, "*.viejo").Concat(Directory.GetFiles(c, "*.nuevo"))) try { File.Delete(f); } catch { }
  }
}
