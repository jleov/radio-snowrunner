// Audio de Windows para el Deck: volumen por programa, salidas de audio y silencio de emergencia.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

public static class DeckAudio {
  [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IMMDeviceEnumerator {
    int EnumAudioEndpoints(int flujo, int estados, out IMMDeviceCollection lista);
    int GetDefaultAudioEndpoint(int flujo, int rol, out IMMDevice d);
    int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice d);
  }
  [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IMMDeviceCollection { int GetCount(out int c); int Item(int i, out IMMDevice d); }
  [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IMMDevice {
    int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    int OpenPropertyStore(int acceso, out IPropertyStore s);
    int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    int GetState(out int e);
  }
  [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IPropertyStore { int GetCount(out int c); int GetAt(int i, out CLAVE k); int GetValue(ref CLAVE k, out PROPVARIANT v); }
  [StructLayout(LayoutKind.Sequential)] struct CLAVE { public Guid fmtid; public int pid; }
  [StructLayout(LayoutKind.Sequential)] struct PROPVARIANT { public ushort vt; public ushort r1, r2, r3; public IntPtr p; public IntPtr p2; }
  [DllImport("ole32.dll")] static extern int PropVariantClear(ref PROPVARIANT v);

  [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IAudioEndpointVolume {
    int RegisterControlChangeNotify(IntPtr p); int UnregisterControlChangeNotify(IntPtr p);
    int GetChannelCount(out int c);
    int SetMasterVolumeLevel(float l, ref Guid g); int SetMasterVolumeLevelScalar(float l, ref Guid g);
    int GetMasterVolumeLevel(out float l); int GetMasterVolumeLevelScalar(out float l);
    int SetChannelVolumeLevel(uint n, float l, ref Guid g); int SetChannelVolumeLevelScalar(uint n, float l, ref Guid g);
    int GetChannelVolumeLevel(uint n, out float l); int GetChannelVolumeLevelScalar(uint n, out float l);
    int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid g); int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m);
  }
  [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IAudioSessionManager2 { int GetAudioSessionControl(IntPtr a, int b, out IntPtr c); int GetSimpleAudioVolume(IntPtr a, int b, out IntPtr c); int GetSessionEnumerator(out IAudioSessionEnumerator e); }
  [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IAudioSessionEnumerator { int GetCount(out int c); int GetSession(int i, [MarshalAs(UnmanagedType.IUnknown)] out object s); }
  [ComImport, Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IAudioSessionControl2 {
    int GetState(out int s);
    int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string n);
    int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string n, ref Guid g);
    int GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string p);
    int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string p, ref Guid g);
    int GetGroupingParam(out Guid g);
    int SetGroupingParam(ref Guid g, ref Guid c);
    int RegisterAudioSessionNotification(IntPtr n);
    int UnregisterAudioSessionNotification(IntPtr n);
    int GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);
    int GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);
    int GetProcessId(out uint pid);
    int IsSystemSoundsSession();
    int SetDuckingPreference([MarshalAs(UnmanagedType.Bool)] bool o);
  }
  [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface ISimpleAudioVolume {
    int SetMasterVolume(float l, ref Guid g); int GetMasterVolume(out float l);
    int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid g); int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m);
  }
  // Interfaz sin documentar que usa Windows para elegir el dispositivo predeterminado
  [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IPolicyConfig {
    int GetMixFormat(); int GetDeviceFormat(); int ResetDeviceFormat(); int SetDeviceFormat();
    int GetProcessingPeriod(); int SetProcessingPeriod(); int GetShareMode(); int SetShareMode();
    int GetPropertyValue(); int SetPropertyValue();
    int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int rol);
    int SetEndpointVisibility();
  }
  [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerador {}
  [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")] class Politica {}

  static Guid nada = Guid.Empty;
  static IMMDeviceEnumerator En() { return (IMMDeviceEnumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"))); }

  static string Esc(string s) {
    var b = new StringBuilder();
    foreach (char c in s ?? "") {
      if (c == '"' || c == '\\') b.Append('\\').Append(c);
      else if (c < 32) b.Append(' ');
      else b.Append(c);
    }
    return b.ToString();
  }

  static string Nombre(IMMDevice d) {
    try {
      IPropertyStore ps; d.OpenPropertyStore(0, out ps);
      var k = new CLAVE { fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), pid = 14 };
      PROPVARIANT v; ps.GetValue(ref k, out v);
      string n = v.vt == 31 ? Marshal.PtrToStringUni(v.p) : "";
      PropVariantClear(ref v);
      return n;
    } catch { return ""; }
  }

  static List<IMMDevice> Activos(int flujo) {
    var l = new List<IMMDevice>();
    IMMDeviceCollection c; if (En().EnumAudioEndpoints(flujo, 1, out c) != 0) return l;
    int n; c.GetCount(out n);
    for (int i = 0; i < n; i++) { IMMDevice d; c.Item(i, out d); if (d != null) l.Add(d); }
    return l;
  }

  static T Activar<T>(IMMDevice d) {
    Guid iid = typeof(T).GUID; object o;
    d.Activate(ref iid, 23, IntPtr.Zero, out o);
    return (T)o;
  }

  // ---------- Dispositivos (flujo 0 = salidas, 1 = micrófonos) ----------
  public static string Dispositivos(int flujo) {
    string pred = "";
    try { IMMDevice d; En().GetDefaultAudioEndpoint(flujo, 0, out d); d.GetId(out pred); } catch {}
    var sb = new StringBuilder("[");
    bool primero = true;
    foreach (var d in Activos(flujo)) {
      string id; d.GetId(out id);
      if (!primero) sb.Append(','); primero = false;
      sb.Append("{\"id\":\"").Append(Esc(id)).Append("\",\"nombre\":\"").Append(Esc(Nombre(d))).Append("\",\"pred\":").Append(id == pred ? "true" : "false").Append('}');
    }
    return sb.Append(']').ToString();
  }

  public static void Predeterminado(string id) {
    var pc = (IPolicyConfig)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")));
    for (int rol = 0; rol < 3; rol++) pc.SetDefaultEndpoint(id, rol);
  }

  /** Pasa a la salida (o micrófono) siguiente de la lista; si «contiene» no está vacío, a la primera cuyo nombre lo contenga. */
  public static string Siguiente(int flujo, string contiene) {
    var lista = Activos(flujo);
    if (lista.Count == 0) return "";
    string pred = "";
    try { IMMDevice d; En().GetDefaultAudioEndpoint(flujo, 0, out d); d.GetId(out pred); } catch {}
    int actual = -1;
    for (int i = 0; i < lista.Count; i++) { string id; lista[i].GetId(out id); if (id == pred) actual = i; }
    IMMDevice elegido = null;
    if (!string.IsNullOrEmpty(contiene)) {
      foreach (var d in lista) if (Nombre(d).IndexOf(contiene, StringComparison.OrdinalIgnoreCase) >= 0) { elegido = d; break; }
    }
    if (elegido == null) elegido = lista[(actual + 1) % lista.Count];
    string nuevo; elegido.GetId(out nuevo);
    Predeterminado(nuevo);
    return Nombre(elegido);
  }

  // ---------- Silencio de emergencia: todos los micrófonos ----------
  public static int SilenciarMicrofonos(bool mudo) {
    int n = 0;
    foreach (var d in Activos(1)) {
      try { var v = Activar<IAudioEndpointVolume>(d); v.SetMute(mudo, ref nada); n++; } catch {}
    }
    return n;
  }

  // ---------- Volumen por programa ----------
  class Sesion { public string proceso; public ISimpleAudioVolume vol; }

  static List<Sesion> Sesiones() {
    var l = new List<Sesion>();
    foreach (var d in Activos(0)) {
      try {
        var m = Activar<IAudioSessionManager2>(d);
        IAudioSessionEnumerator e; m.GetSessionEnumerator(out e);
        int n; e.GetCount(out n);
        for (int i = 0; i < n; i++) {
          object o; e.GetSession(i, out o);
          var c = (IAudioSessionControl2)o;
          uint pid; c.GetProcessId(out pid);
          string proc;
          if (pid == 0) proc = "Sonidos del sistema";
          else { try { proc = Process.GetProcessById((int)pid).ProcessName; } catch { continue; } }
          l.Add(new Sesion { proceso = proc, vol = (ISimpleAudioVolume)o });
        }
      } catch {}
    }
    return l;
  }

  public static string Programas() {
    var vistos = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    foreach (var s in Sesiones()) {
      if (vistos.ContainsKey(s.proceso)) continue;
      float v; bool m; s.vol.GetMasterVolume(out v); s.vol.GetMute(out m);
      vistos[s.proceso] = "{\"proceso\":\"" + Esc(s.proceso) + "\",\"vol\":" + Math.Round(v * 100) + ",\"mudo\":" + (m ? "true" : "false") + "}";
    }
    return "[" + string.Join(",", vistos.Values) + "]";
  }

  public static int Leer(string proceso) {
    foreach (var s in Sesiones()) if (string.Equals(s.proceso, proceso, StringComparison.OrdinalIgnoreCase)) { float v; s.vol.GetMasterVolume(out v); return (int)Math.Round(v * 100); }
    return -1;
  }

  /** op: subir, bajar, fijar, silenciar (alterna). Devuelve cuántas sesiones tocó. */
  public static int Programa(string proceso, string op, int valor) {
    int n = 0; bool? nuevoMudo = null;
    foreach (var s in Sesiones()) {
      if (!string.Equals(s.proceso, proceso, StringComparison.OrdinalIgnoreCase)) continue;
      float v; s.vol.GetMasterVolume(out v);
      if (op == "silenciar") {
        bool m; s.vol.GetMute(out m);
        if (nuevoMudo == null) nuevoMudo = !m;
        s.vol.SetMute(nuevoMudo.Value, ref nada);
      } else {
        float x = op == "fijar" ? valor / 100f : v + (op == "bajar" ? -valor : valor) / 100f;
        s.vol.SetMasterVolume(Math.Max(0, Math.Min(1, x)), ref nada);
        if (op != "bajar") s.vol.SetMute(false, ref nada);
      }
      n++;
    }
    return n;
  }
}
