using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Text.RegularExpressions;
using CorrectorImpresoras.Infra;
using Microsoft.Win32;

namespace CorrectorImpresoras.Core
{
    public enum Marca { KonicaMinolta, Epson, HP, Brother, Canon, Ricoh, Kyocera, Xerox, Lexmark, Samsung, Sharp, Toshiba, Otra }

    public static class Marcas
    {
        private static readonly (Marca, string[])[] Claves =
        {
            (Marca.KonicaMinolta, new[] { "konica", "minolta", "bizhub", "develop ineo" }),
            (Marca.Epson, new[] { "epson" }),
            (Marca.HP, new[] { "hewlett", "hp ", "laserjet", "officejet", "deskjet", "pagewide" }),
            (Marca.Brother, new[] { "brother" }),
            (Marca.Canon, new[] { "canon", "imagerunner", "i-sensys", "pixma" }),
            (Marca.Ricoh, new[] { "ricoh", "savin", "lanier", "aficio" }),
            (Marca.Kyocera, new[] { "kyocera", "taskalfa", "ecosys" }),
            (Marca.Xerox, new[] { "xerox", "fuji xerox", "fujifilm" }),
            (Marca.Lexmark, new[] { "lexmark" }),
            (Marca.Samsung, new[] { "samsung" }),
            (Marca.Sharp, new[] { "sharp" }),
            (Marca.Toshiba, new[] { "toshiba", "e-studio" }),
        };

        public static Marca Detectar(string texto)
        {
            if (string.IsNullOrEmpty(texto)) return Marca.Otra;
            var t = " " + texto.ToLowerInvariant() + " ";
            foreach (var (m, claves) in Claves)
                if (claves.Any(c => t.Contains(c))) return m;
            return Marca.Otra;
        }

        public static string Nombre(Marca m)
        {
            switch (m)
            {
                case Marca.KonicaMinolta: return "Konica Minolta";
                case Marca.Otra: return "otra marca";
                default: return m.ToString();
            }
        }

        /// <summary>Fichas de modelo: C300i, L3250, WF-C5790, M428…</summary>
        public static HashSet<string> Modelos(string texto)
        {
            var set = new HashSet<string>();
            if (string.IsNullOrEmpty(texto)) return set;
            foreach (Match m in Regex.Matches(texto.ToUpperInvariant(), @"\b[A-Z]{0,3}-?[A-Z]?\d{3,5}[A-Z]{0,3}\b"))
            {
                var v = m.Value.Replace("-", "");
                if (v.Length >= 3 && !Regex.IsMatch(v, @"^\d{4}$")) set.Add(v);
            }
            // "C300iSeriesPCL" → C300I
            foreach (Match m in Regex.Matches(texto.ToUpperInvariant(), @"[A-Z]{1,3}\d{3,5}[A-Z]?(?=SERIES|PCL|PS|XPS)"))
                set.Add(m.Value);
            return set;
        }
    }

    public enum TipoPuerto { TcpIp, Wsd, Local, Virtual, Conexion, Propietario }

    public sealed class ImpresoraInfo
    {
        public string Nombre;
        public string Driver;
        public string Puerto;
        public TipoPuerto Tipo;
        public bool Compartida;
        public string NombreCompartido;
        public bool Predeterminada;
        public bool SinConexion;      // "Usar impresora sin conexión"
        public bool Pausada;
        public string Servidor;       // para conexiones \\servidor\impresora
        public string Host;           // IP o nombre del puerto TCP/IP
        public int NumeroPuerto = 9100;
        public int Protocolo = 1;     // 1 RAW, 2 LPR
        public bool SnmpHabilitado;
        public string SnmpComunidad = "public";
        public Marca Marca;

        public bool EsRed => Tipo == TipoPuerto.TcpIp || Tipo == TipoPuerto.Wsd || (Tipo == TipoPuerto.Propietario && Host != null);

        public string NombreCorto
        {
            get
            {
                var n = Nombre ?? "";
                if (n.StartsWith(@"\\")) n = n.Substring(n.LastIndexOf('\\') + 1);
                return n.Length > 42 ? n.Substring(0, 40) + "…" : n;
            }
        }
    }

    public sealed class InfoEquipo
    {
        public string Nombre;
        public string Sistema;      // "Windows 11 Pro 24H2"
        public int Build;
        public Version Version;
        public bool EsAdmin;
        public string Usuario;
        public List<InterfazLocal> Interfaces = new List<InterfazLocal>();

        public InterfazLocal Principal => Interfaces.FirstOrDefault();
        public string IpPrincipal => Principal?.Ip.ToString() ?? "sin red";
        public bool EsWin8OSuperior => Version >= new Version(6, 2);
        public bool EsWin11 => Version.Major >= 10 && Build >= 22000;

        public static InfoEquipo Leer()
        {
            var e = new InfoEquipo
            {
                Nombre = Environment.MachineName,
                Version = Environment.OSVersion.Version,
                Usuario = Environment.UserDomainName + "\\" + Environment.UserName
            };
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                {
                    string producto = k?.GetValue("ProductName") as string ?? "Windows";
                    int.TryParse(k?.GetValue("CurrentBuild") as string ?? k?.GetValue("CurrentBuildNumber") as string, out e.Build);
                    string ver = k?.GetValue("DisplayVersion") as string ?? k?.GetValue("ReleaseId") as string;
                    string sp = k?.GetValue("CSDVersion") as string;
                    if (e.Build >= 22000) producto = producto.Replace("Windows 10", "Windows 11");
                    e.Sistema = producto + (string.IsNullOrEmpty(ver) ? "" : " " + ver) + (string.IsNullOrEmpty(sp) ? "" : " " + sp);
                }
            }
            catch { e.Sistema = Environment.OSVersion.VersionString; }
            if (e.Build == 0) e.Build = e.Version.Build;
            try { e.EsAdmin = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); } catch { }
            try { e.Interfaces = Red.Interfaces(); } catch { }
            return e;
        }
    }

    public static class Inventario
    {
        private static readonly string[] PuertosVirtuales = { "PORTPROMPT:", "NUL:", "FILE:", "XPSPORT:", "SHRFAX:", "NE00:", "MICROSOFT DOCUMENT IMAGING WRITER PORT:" };
        private static readonly string[] DriversVirtuales = { "PDF", "XPS", "ONENOTE", "FAX", "DOCUMENT IMAGING", "SEND TO", "SNAGIT", "CUTEPDF" };

        public static List<ImpresoraInfo> Impresoras()
        {
            var puertos = new Dictionary<string, System.Management.ManagementObject>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (var p in Wmi.Consultar("SELECT * FROM Win32_TCPIPPrinterPort"))
                {
                    var n = Wmi.Texto(p, "Name");
                    if (n != null) puertos[n] = p;
                }
            }
            catch { }

            var lista = new List<ImpresoraInfo>();
            foreach (var mo in Wmi.Consultar("SELECT * FROM Win32_Printer"))
            {
                var i = new ImpresoraInfo
                {
                    Nombre = Wmi.Texto(mo, "Name"),
                    Driver = Wmi.Texto(mo, "DriverName") ?? "",
                    Puerto = Wmi.Texto(mo, "PortName") ?? "",
                    Compartida = Wmi.Bool(mo, "Shared"),
                    NombreCompartido = Wmi.Texto(mo, "ShareName"),
                    Predeterminada = Wmi.Bool(mo, "Default"),
                    SinConexion = Wmi.Bool(mo, "WorkOffline"),
                    Pausada = (Wmi.Num(mo, "PrinterState") & 1) != 0 || Wmi.Num(mo, "PrinterStatus") == 8,
                    Servidor = Wmi.Texto(mo, "ServerName"),
                };
                bool esConexion = Wmi.Bool(mo, "Network") && (i.Nombre ?? "").StartsWith(@"\\");
                i.Marca = Marcas.Detectar(i.Driver + " " + i.Nombre);

                string pu = i.Puerto.ToUpperInvariant();
                if (esConexion)
                {
                    i.Tipo = TipoPuerto.Conexion;
                    if (string.IsNullOrEmpty(i.Servidor))
                    {
                        var partes = i.Nombre.TrimStart('\\').Split('\\');
                        i.Servidor = partes[0];
                    }
                    i.Servidor = i.Servidor?.TrimStart('\\');
                }
                else if (puertos.TryGetValue(i.Puerto, out var tcp))
                {
                    i.Tipo = TipoPuerto.TcpIp;
                    i.Host = Wmi.Texto(tcp, "HostAddress");
                    i.NumeroPuerto = (int)Wmi.Num(tcp, "PortNumber", 9100);
                    i.Protocolo = (int)Wmi.Num(tcp, "Protocol", 1);
                    i.SnmpHabilitado = Wmi.Bool(tcp, "SNMPEnabled");
                    i.SnmpComunidad = Wmi.Texto(tcp, "SNMPCommunity") ?? "public";
                }
                else if (pu.StartsWith("WSD"))
                    i.Tipo = TipoPuerto.Wsd;
                else if (PuertosVirtuales.Contains(pu) || DriversVirtuales.Any(d => i.Driver.ToUpperInvariant().Contains(d)) || pu.EndsWith(".PDF") || pu.Contains("ONENOTE"))
                    i.Tipo = TipoPuerto.Virtual;
                else if (pu.StartsWith("USB") || pu.StartsWith("DOT4") || pu.StartsWith("LPT") || pu.StartsWith("COM") || pu.StartsWith("TS"))
                    i.Tipo = TipoPuerto.Local;
                else
                {
                    i.Tipo = TipoPuerto.Propietario;
                    var m = Regex.Match(i.Puerto, @"\b(\d{1,3}\.){3}\d{1,3}\b");
                    if (m.Success) i.Host = m.Value;
                }
                lista.Add(i);
            }
            return lista;
        }
    }

    /// <summary>Configuración de la carpeta de escaneo. La contraseña vive solo en memoria.</summary>
    public sealed class ConfigEscaneo
    {
        public string Ruta;
        public string Recurso;
        public string Usuario = "escaner";
        public string Contrasena;
        public bool Detectada;

        private const string Clave = @"SOFTWARE\CorrectorImpresoras";

        public static ConfigEscaneo Cargar()
        {
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(Clave))
                {
                    if (k?.GetValue("RutaEscaneo") is string ruta && k.GetValue("RecursoEscaneo") is string rec)
                        return new ConfigEscaneo { Ruta = ruta, Recurso = rec, Usuario = k.GetValue("UsuarioEscaneo") as string ?? "escaner" };
                }
            }
            catch { }
            return Detectar();
        }

        public void Guardar()
        {
            using (var k = Registry.LocalMachine.CreateSubKey(Clave))
            {
                k.SetValue("RutaEscaneo", Ruta ?? "");
                k.SetValue("RecursoEscaneo", Recurso ?? "");
                k.SetValue("UsuarioEscaneo", Usuario ?? "");
            }
            Detectada = false;
        }

        /// <summary>Busca un recurso compartido con nombre de escaneo ya existente en la PC.</summary>
        public static ConfigEscaneo Detectar()
        {
            try
            {
                foreach (var r in Compartidos.Listar())
                {
                    if (Regex.IsMatch(r.Nombre + " " + r.Ruta, "scan|escan|digitaliz", RegexOptions.IgnoreCase))
                        return new ConfigEscaneo { Ruta = r.Ruta, Recurso = r.Nombre, Detectada = true };
                }
            }
            catch { }
            return null;
        }

        public string RutaRed(string hostOIp) => $@"\\{hostOIp}\{Recurso}";
    }

    /// <summary>Recuerda la serie y MAC de cada impresora para reconocerla si cambia de IP.</summary>
    public static class Identidades
    {
        private static string Archivo => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "CorrectorImpresoras", "identidades.txt");

        public sealed class Identidad { public string Impresora, Serie, Mac, Modelo, Ip; }

        public static List<Identidad> Todas()
        {
            var l = new List<Identidad>();
            try
            {
                if (!File.Exists(Archivo)) return l;
                foreach (var linea in File.ReadAllLines(Archivo))
                {
                    var p = linea.Split('\t');
                    if (p.Length >= 5) l.Add(new Identidad { Impresora = p[0], Serie = p[1], Mac = p[2], Modelo = p[3], Ip = p[4] });
                }
            }
            catch { }
            return l;
        }

        public static Identidad De(string impresora) => Todas().FirstOrDefault(i => string.Equals(i.Impresora, impresora, StringComparison.OrdinalIgnoreCase));

        public static void Guardar(string impresora, DispositivoRed d)
        {
            try
            {
                var l = Todas().Where(i => !string.Equals(i.Impresora, impresora, StringComparison.OrdinalIgnoreCase)).ToList();
                l.Add(new Identidad { Impresora = impresora, Serie = d.Serie ?? "", Mac = d.Mac ?? "", Modelo = (d.Descripcion ?? "").Replace('\t', ' '), Ip = d.Ip });
                Directory.CreateDirectory(Path.GetDirectoryName(Archivo));
                File.WriteAllLines(Archivo, l.Select(i => string.Join("\t", i.Impresora, i.Serie, i.Mac, i.Modelo, i.Ip)));
            }
            catch { }
        }
    }
}
