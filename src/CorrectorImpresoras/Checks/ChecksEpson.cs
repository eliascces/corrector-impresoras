using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using CorrectorImpresoras.Core;
using CorrectorImpresoras.Infra;
using Microsoft.Win32;

namespace CorrectorImpresoras.Checks
{
    /// <summary>
    /// Epson Scan 2 guarda la IP del escáner de red en su configuración. Epson no documenta la ubicación en Windows,
    /// así que se buscan direcciones IPv4 en la configuración de Epson Scan (archivos y registro) y se comprueba si responden.
    /// </summary>
    public sealed class EpsonScan2 : Verificacion
    {
        public EpsonScan2() : base(Etapa.Escaneo, "Epson Scan 2 · IP del escáner") { }

        private sealed class Hallazgo
        {
            public string Ip;
            public string Archivo;      // o null si es registro
            public string ClaveReg;     // HKLM\..., HKCU\..., HKU\...
            public string ValorReg;
            public bool Responde;
            public override string ToString() => Archivo != null ? $"{Ip} en {Archivo}" : $"{Ip} en {ClaveReg} [{ValorReg}]";
        }

        private List<Hallazgo> _hallazgos = new List<Hallazgo>();

        public static string Utilidad()
        {
            foreach (var pf in new[] { Environment.GetEnvironmentVariable("ProgramFiles(x86)"), Environment.GetEnvironmentVariable("ProgramFiles") })
            {
                if (string.IsNullOrEmpty(pf)) continue;
                var dir = Path.Combine(pf, "EPSON", "Epson Scan 2");
                if (!Directory.Exists(dir)) continue;
                try
                {
                    var exe = Directory.GetFiles(dir, "es2utility.exe", SearchOption.AllDirectories).FirstOrDefault();
                    return exe ?? dir;
                }
                catch { return dir; }
            }
            return null;
        }

        public override Resultado Diagnosticar(Contexto ctx)
        {
            var util = Utilidad();
            if (util == null) return Resultado.NoAplica("Epson Scan 2 no está instalado.");

            _hallazgos = Buscar().GroupBy(h => h.Ip + "|" + h.Archivo + "|" + h.ClaveReg + "|" + h.ValorReg).Select(g => g.First()).ToList();
            foreach (var h in _hallazgos)
                h.Responde = Red.PuertoAbierto(h.Ip, 9100, 900) || Red.PuertoAbierto(h.Ip, 1865, 900) || Red.Ping(h.Ip, 900);

            var epsonInstaladas = ctx.Impresoras.Where(i => i.Marca == Marca.Epson && i.Host != null).Select(i => $"{i.NombreCorto}: {i.Host}").ToList();
            string conocidas = epsonInstaladas.Count > 0 ? "\r\nImpresoras Epson instaladas: " + string.Join("; ", epsonInstaladas) : "";

            if (_hallazgos.Count == 0)
                return Resultado.Info("No se encontró una IP guardada en Epson Scan 2.",
                        "Epson Scan 2 está instalado pero no se halló una dirección de escáner de red en su configuración (puede estar conectado por USB o usar búsqueda automática)." + conocidas +
                        "\r\n\r\nSi el escáner no aparece, abra «Epson Scan 2 Utility» > Agregar > «Especificar dirección» y escriba la IP de la impresora.")
                    .ConReparacion("Abrir Epson Scan 2 Utility");

            string det = "Direcciones encontradas en la configuración de Epson Scan 2:\r\n" +
                         string.Join("\r\n", _hallazgos.Select(h => $"• {h} — {(h.Responde ? "responde" : "NO responde")}")) + conocidas;
            var muertas = _hallazgos.Where(h => !h.Responde).Select(h => h.Ip).Distinct().ToList();
            if (muertas.Count > 0)
                return Resultado.Falla($"Epson Scan 2 busca el escáner en {string.Join(", ", muertas)}, que no responde.", det)
                    .ConReparacion("Apuntar Epson Scan 2 a la IP actual",
                        "Se buscará la Epson en la red y se reemplazará la IP vieja en la configuración de Epson Scan 2 (se guarda una copia .bak de cada archivo modificado). Cierre Epson Scan 2 antes de continuar.");
            return Resultado.Ok($"Epson Scan 2 apunta a {string.Join(", ", _hallazgos.Select(h => h.Ip).Distinct())}, que responde.", det);
        }

        public override string Reparar(Contexto ctx, IInteraccion ui)
        {
            var util = Utilidad();
            var muertas = _hallazgos.Where(h => !h.Responde).ToList();
            if (muertas.Count == 0)
            {
                if (util != null && util.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) System.Diagnostics.Process.Start(util);
                else if (util != null) System.Diagnostics.Process.Start("explorer.exe", "\"" + util + "\"");
                return null;
            }

            ctx.Avisar("Buscando impresoras Epson en la red…");
            var epsons = ctx.Dispositivos().Where(d => Marcas.Detectar(d.Descripcion) == Marca.Epson).ToList();
            var opciones = epsons.Select(d => d.ToString()).ToList();
            opciones.Add("Escribir la IP a mano…");
            int sel = ui.Elegir("¿Cuál es el escáner Epson?",
                epsons.Count == 0 ? "No se encontraron Epson en la red. Escriba la IP que muestra la impresora:" : "Epson encontradas en la red:",
                opciones, epsons.Count == 1 ? 0 : -1);
            if (sel < 0) throw new OperationCanceledException();
            string nueva = sel < epsons.Count ? epsons[sel].Ip : ui.PedirTexto("IP del escáner", "IP de la impresora Epson:", "", false)?.Trim();
            if (nueva == null) throw new OperationCanceledException();
            if (!Red.EsIpv4(nueva)) throw new Exception($"«{nueva}» no es una IPv4 válida.");

            var hechos = new List<string>();
            foreach (var h in muertas)
            {
                if (h.Archivo != null)
                {
                    var bytes = File.ReadAllBytes(h.Archivo);
                    bool utf16 = bytes.Length > 1 && ((bytes[0] == 0xFF && bytes[1] == 0xFE) || (bytes.Length > 3 && bytes[1] == 0 && bytes[3] == 0));
                    var enc = utf16 ? Encoding.Unicode : Encoding.GetEncoding(1252);
                    string txt = enc.GetString(bytes);
                    string nuevo = Regex.Replace(txt, @"(?<![\d.])" + Regex.Escape(h.Ip) + @"(?![\d.])", nueva);
                    if (nuevo == txt) continue;
                    File.Copy(h.Archivo, h.Archivo + ".bak", true);
                    File.WriteAllBytes(h.Archivo, Concat(utf16 ? enc.GetPreamble() : new byte[0], enc.GetBytes(nuevo.TrimStart('﻿'))));
                    hechos.Add($"{h.Archivo}: {h.Ip} → {nueva}");
                }
                else
                {
                    using (var k = AbrirClave(h.ClaveReg, true))
                    {
                        if (k?.GetValue(h.ValorReg) is string s)
                        {
                            k.SetValue(h.ValorReg, Regex.Replace(s, @"(?<![\d.])" + Regex.Escape(h.Ip) + @"(?![\d.])", nueva));
                            hechos.Add($"{h.ClaveReg}\\{h.ValorReg}: {h.Ip} → {nueva}");
                        }
                    }
                }
            }
            if (hechos.Count == 0) throw new Exception("No se pudo modificar la configuración de Epson Scan 2. Use «Epson Scan 2 Utility» para cambiar la IP manualmente.");
            return "Epson Scan 2 reconfigurado: " + string.Join("; ", hechos);
        }

        private static byte[] Concat(byte[] a, byte[] b) { var r = new byte[a.Length + b.Length]; a.CopyTo(r, 0); b.CopyTo(r, a.Length); return r; }

        private static readonly Regex Ipv4 = new Regex(@"(?<![\d.])(?:25[0-5]|2[0-4]\d|1?\d?\d)(?:\.(?:25[0-5]|2[0-4]\d|1?\d?\d)){3}(?![\d.])");
        private static readonly string[] Extensiones = { ".ini", ".conf", ".cfg", ".xml", ".json", ".txt", ".dat", ".sf2" };

        private static IEnumerable<Hallazgo> Buscar()
        {
            // Archivos
            var raices = new List<string>
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "EPSON"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EPSON"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EPSON"),
            };
            try
            {
                var usuarios = Path.GetDirectoryName(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
                foreach (var perfil in Directory.GetDirectories(usuarios))
                {
                    raices.Add(Path.Combine(perfil, @"AppData\Roaming\EPSON"));
                    raices.Add(Path.Combine(perfil, @"AppData\Local\EPSON"));
                }
            }
            catch { }

            foreach (var raiz in raices.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!Directory.Exists(raiz)) continue;
                string[] archivos;
                try { archivos = Directory.GetFiles(raiz, "*", SearchOption.AllDirectories); } catch { continue; }
                foreach (var f in archivos)
                {
                    if (f.IndexOf("scan", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    if (!Extensiones.Contains(Path.GetExtension(f).ToLowerInvariant())) continue;
                    string txt;
                    try
                    {
                        if (new FileInfo(f).Length > 1024 * 1024) continue;
                        var b = File.ReadAllBytes(f);
                        txt = (b.Length > 3 && b[1] == 0 && b[3] == 0) ? Encoding.Unicode.GetString(b) : Encoding.GetEncoding(1252).GetString(b);
                    }
                    catch { continue; }
                    foreach (Match m in Ipv4.Matches(txt))
                        if (EsIpLan(m.Value)) yield return new Hallazgo { Ip = m.Value, Archivo = f };
                }
            }

            // Registro
            var claves = new List<string> { @"HKLM\SOFTWARE\EPSON", @"HKLM\SOFTWARE\WOW6432Node\EPSON", @"HKCU\Software\EPSON" };
            try { foreach (var sid in Registry.Users.GetSubKeyNames()) claves.Add($@"HKU\{sid}\Software\EPSON"); } catch { }
            foreach (var c in claves.Distinct(StringComparer.OrdinalIgnoreCase))
                foreach (var h in BuscarRegistro(c, 0)) yield return h;
        }

        private static IEnumerable<Hallazgo> BuscarRegistro(string ruta, int nivel)
        {
            if (nivel > 6) yield break;
            var lista = new List<Hallazgo>();
            string[] sub = new string[0];
            using (var k = AbrirClave(ruta, false))
            {
                if (k == null) yield break;
                bool esScan = ruta.IndexOf("scan", StringComparison.OrdinalIgnoreCase) >= 0;
                foreach (var v in k.GetValueNames())
                {
                    if (!esScan) break;
                    if (k.GetValue(v) is string s)
                        foreach (Match m in Ipv4.Matches(s))
                            if (EsIpLan(m.Value)) lista.Add(new Hallazgo { Ip = m.Value, ClaveReg = ruta, ValorReg = v });
                }
                try { sub = k.GetSubKeyNames(); } catch { }
            }
            foreach (var h in lista) yield return h;
            foreach (var s in sub)
                foreach (var h in BuscarRegistro(ruta + "\\" + s, nivel + 1)) yield return h;
        }

        private static RegistryKey AbrirClave(string ruta, bool escribir)
        {
            int i = ruta.IndexOf('\\');
            string raiz = ruta.Substring(0, i), resto = ruta.Substring(i + 1);
            RegistryKey baseKey = raiz == "HKLM" ? RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)
                : raiz == "HKCU" ? Registry.CurrentUser : Registry.Users;
            try { return baseKey.OpenSubKey(resto, escribir); } catch { return null; }
        }

        private static bool EsIpLan(string ip)
        {
            return ip.StartsWith("192.168.") || ip.StartsWith("10.") ||
                   Regex.IsMatch(ip, @"^172\.(1[6-9]|2\d|3[01])\.");
        }
    }
}
