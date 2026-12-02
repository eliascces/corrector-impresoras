using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using CorrectorImpresoras.Core;

namespace CorrectorImpresoras.Infra
{
    public sealed class InterfazLocal
    {
        public string Nombre;
        public string Descripcion;
        public IPAddress Ip;
        public IPAddress Mascara;
        public IPAddress Puerta;
        public bool Dhcp;
        public int Prefijo;
        public string Mac;

        public string Subred
        {
            get
            {
                var b = Ip.GetAddressBytes(); var m = Mascara.GetAddressBytes();
                for (int i = 0; i < 4; i++) b[i] &= m[i];
                return new IPAddress(b) + "/" + Prefijo;
            }
        }
    }

    public sealed class DispositivoRed
    {
        public string Ip;
        public string Mac;
        public string Descripcion;   // hrDeviceDescr o sysDescr
        public string NombreHost;    // sysName
        public string Serie;
        public bool Puerto9100;
        public bool Snmp;

        public bool PareceImpresora => Puerto9100 || !string.IsNullOrEmpty(Serie) ||
            Marcas.Detectar(Descripcion) != Marca.Otra;

        public override string ToString()
        {
            string s = Ip + " — " + (string.IsNullOrEmpty(Descripcion) ? "equipo sin identificar" : Descripcion);
            if (!string.IsNullOrEmpty(Serie)) s += " · serie " + Serie;
            return s;
        }
    }

    public static class Red
    {
        [DllImport("iphlpapi.dll", ExactSpelling = true)]
        private static extern int SendARP(uint destIp, uint srcIp, byte[] macAddr, ref uint macLen);

        public static List<InterfazLocal> Interfaces()
        {
            var lista = new List<InterfazLocal>();
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback || ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                IPInterfaceProperties props;
                try { props = ni.GetIPProperties(); } catch { continue; }
                bool dhcp = false;
                try { dhcp = props.GetIPv4Properties()?.IsDhcpEnabled ?? false; } catch { }
                var gw = props.GatewayAddresses.Select(g => g.Address).FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork && !a.Equals(IPAddress.Any));
                foreach (var ua in props.UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    if (ua.Address.ToString().StartsWith("169.254.")) continue;
                    var mask = ua.IPv4Mask ?? IPAddress.Parse("255.255.255.0");
                    lista.Add(new InterfazLocal
                    {
                        Nombre = ni.Name,
                        Descripcion = ni.Description,
                        Ip = ua.Address,
                        Mascara = mask,
                        Puerta = gw,
                        Dhcp = dhcp,
                        Prefijo = ContarBits(mask),
                        Mac = string.Join(":", ni.GetPhysicalAddress().GetAddressBytes().Select(b => b.ToString("X2")))
                    });
                }
            }
            // Primero las que tienen puerta de enlace (la red real de la oficina).
            return lista.OrderBy(i => i.Puerta == null ? 1 : 0).ToList();
        }

        private static int ContarBits(IPAddress mask)
        {
            int n = 0;
            foreach (var b in mask.GetAddressBytes()) for (int i = 0; i < 8; i++) if ((b & (0x80 >> i)) != 0) n++;
            return n;
        }

        public static bool EsIpv4(string s) => IPAddress.TryParse(s, out var a) && a.AddressFamily == AddressFamily.InterNetwork && s.Count(c => c == '.') == 3;

        public static string Resolver(string host)
        {
            if (EsIpv4(host)) return host;
            try
            {
                var dir = Dns.GetHostAddresses(host).FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork);
                return dir?.ToString();
            }
            catch { return null; }
        }

        public static bool Ping(string ip, int timeoutMs = 800)
        {
            try
            {
                using (var p = new Ping())
                {
                    var r = p.Send(ip, timeoutMs);
                    return r.Status == IPStatus.Success;
                }
            }
            catch { return false; }
        }

        public static bool PuertoAbierto(string ip, int puerto, int timeoutMs = 800)
        {
            try
            {
                using (var c = new TcpClient())
                {
                    var ar = c.BeginConnect(ip, puerto, null, null);
                    bool ok = ar.AsyncWaitHandle.WaitOne(timeoutMs) && c.Connected;
                    try { c.EndConnect(ar); } catch { }
                    return ok;
                }
            }
            catch { return false; }
        }

        public static string Mac(string ip)
        {
            try
            {
                var bytes = IPAddress.Parse(ip).GetAddressBytes();
                uint dest = BitConverter.ToUInt32(bytes, 0);
                var mac = new byte[6]; uint len = 6;
                if (SendARP(dest, 0, mac, ref len) != 0) return null;
                return string.Join(":", mac.Take((int)len).Select(b => b.ToString("X2")));
            }
            catch { return null; }
        }

        /// <summary>Lista las IP a explorar alrededor de la interfaz: como máximo un /24.</summary>
        public static List<string> HostsDe(InterfazLocal itf)
        {
            var ip = itf.Ip.GetAddressBytes();
            var lista = new List<string>();
            int prefijo = Math.Max(itf.Prefijo, 24);
            uint baseIp = (uint)(ip[0] << 24 | ip[1] << 16 | ip[2] << 8 | ip[3]);
            uint mascara = prefijo == 32 ? 0xFFFFFFFF : ~((1u << (32 - prefijo)) - 1);
            uint red = baseIp & mascara;
            uint total = (uint)(1 << (32 - prefijo));
            for (uint i = 1; i < total - 1; i++)
            {
                uint h = red + i;
                if (h == baseIp) continue;
                lista.Add($"{h >> 24 & 255}.{h >> 16 & 255}.{h >> 8 & 255}.{h & 255}");
            }
            return lista;
        }

        /// <summary>Explora la subred buscando impresoras (SNMP + puerto 9100).</summary>
        public static List<DispositivoRed> Explorar(InterfazLocal itf, Action<string> progreso, CancellationToken ct = default(CancellationToken))
        {
            var hosts = HostsDe(itf);
            var encontrados = new List<DispositivoRed>();
            int hechos = 0;
            var opciones = new ParallelOptions { MaxDegreeOfParallelism = 48, CancellationToken = ct };
            try
            {
                Parallel.ForEach(hosts, opciones, ip =>
                {
                    var d = Sondear(ip);
                    int n = Interlocked.Increment(ref hechos);
                    if (n % 16 == 0) progreso?.Invoke($"Explorando la red {itf.Subred}: {n} de {hosts.Count}…");
                    if (d != null) lock (encontrados) encontrados.Add(d);
                });
            }
            catch (OperationCanceledException) { }
            return encontrados.OrderBy(d => IpOrdenable(d.Ip)).ToList();
        }

        public static DispositivoRed Sondear(string ip, string comunidad = "public")
        {
            var sys = Snmp.Get(ip, new[] { Snmp.SysDescr }, comunidad, 600, 1);
            bool snmp = sys != null && sys.Count > 0;
            bool p9100 = false;
            if (!snmp)
            {
                p9100 = PuertoAbierto(ip, 9100, 500);
                if (!p9100) return null;
            }
            var d = new DispositivoRed { Ip = ip, Snmp = snmp, Puerto9100 = p9100 };
            if (snmp)
            {
                d.Descripcion = sys[Snmp.SysDescr].Texto;
                d.Descripcion = Uno(ip, Snmp.HrDeviceDescr, comunidad) ?? d.Descripcion;
                d.Serie = Uno(ip, Snmp.PrtSerie, comunidad);
                d.NombreHost = Uno(ip, Snmp.SysName, comunidad);
                if (!d.Puerto9100) d.Puerto9100 = PuertoAbierto(ip, 9100, 500);
            }
            d.Mac = Mac(ip);
            return d;
        }

        public static string Uno(string ip, string oid, string comunidad = "public")
        {
            var r = Snmp.Get(ip, new[] { oid }, comunidad, 700, 1);
            if (r == null || !r.TryGetValue(oid, out var v) || v.EsError) return null;
            var t = v.Texto;
            return string.IsNullOrWhiteSpace(t) ? null : t.Trim();
        }

        public static long IpOrdenable(string ip)
        {
            var p = ip.Split('.');
            long n = 0;
            foreach (var x in p) n = n * 256 + (long.TryParse(x, out var v) ? v : 0);
            return n;
        }
    }
}
