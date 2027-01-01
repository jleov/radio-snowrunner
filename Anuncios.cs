// Bloqueador de anuncios opcional: uBlock Origin Lite (GPLv3), tal como lo publica su autor. Solo se descarga si se prende.
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Microsoft.Web.WebView2.Core;

static class Anuncios {
  class Ficha { public string version = "", url = "", sha256 = ""; }
  static string Carpeta { get { return Path.Combine(Programa.Datos, "bloqueador"); } }
  static async Task<CoreWebView2BrowserExtension> Buscar(CoreWebView2Profile p) { return (await p.GetBrowserExtensionsAsync()).FirstOrDefault(e => e.Name.StartsWith("uBlock Origin Lite") || e.Name.StartsWith("uBO Lite")); }
  public static async Task<bool> Prendido(CoreWebView2Profile p) { var e = await Buscar(p); return e != null && e.IsEnabled; }

  // baja la versión indicada en GitHub, si no está; devuelve su carpeta
  static string Preparar() {
    var f = new JavaScriptSerializer().Deserialize<Ficha>(Encoding.UTF8.GetString(Actualizador.Bajar("main/descarga/bloqueador.json?t=" + DateTime.UtcNow.Ticks)));
    if (!Regex.IsMatch(f.version, @"^[\d.]+$") || !f.url.StartsWith("https://github.com/uBlockOrigin/uBOL-home/releases/download/")) throw new InvalidDataException("la ficha del bloqueador no es válida");
    var d = Path.Combine(Carpeta, f.version); if (File.Exists(Path.Combine(d, "manifest.json"))) return d;
    var zip = Actualizador.BajarDe(f.url); Actualizador.Comprobar(zip, f.sha256);
    var t = d + ".nuevo"; if (Directory.Exists(t)) Directory.Delete(t, true); Directory.CreateDirectory(t);
    using (var z = new ZipArchive(new MemoryStream(zip))) foreach (var e in z.Entries) {
      var a = Path.GetFullPath(Path.Combine(t, e.FullName)); if (!a.StartsWith(Path.GetFullPath(t) + "\\", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("archivo no esperado");
      if (e.FullName.EndsWith("/")) { Directory.CreateDirectory(a); continue; }
      Directory.CreateDirectory(Path.GetDirectoryName(a)); using (var s = e.Open()) using (var o = File.Create(a)) s.CopyTo(o);
    }
    Directory.Move(t, d); return d;
  }
  // se llama desde la ventana; la descarga va aparte para no trabarla
  public static async Task Poner(CoreWebView2Profile p, bool si) {
    var e = await Buscar(p);
    if (!si) { if (e != null) await e.EnableAsync(false); return; }
    var d = await Task.Run(() => Preparar());
    var marca = Path.Combine(Carpeta, "puesta.txt"); var puesta = File.Exists(marca) ? File.ReadAllText(marca) : "";
    if (e != null && puesta == Path.GetFileName(d)) { if (!e.IsEnabled) await e.EnableAsync(true); return; }
    if (e != null) await e.RemoveAsync();
    await p.AddBrowserExtensionAsync(d); File.WriteAllText(marca, Path.GetFileName(d));
    foreach (var v in Directory.GetDirectories(Carpeta)) if (v != d) try { Directory.Delete(v, true); } catch { }
  }
}
