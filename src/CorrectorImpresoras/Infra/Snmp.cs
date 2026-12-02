using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace CorrectorImpresoras.Infra
{
    public sealed class SnmpValor
    {
        public byte Tipo;
        public byte[] Bytes;
        public long? Entero;
        public string Oid;

        public bool EsError => Tipo == 0x80 || Tipo == 0x81 || Tipo == 0x82 || Tipo == 0x05;

        public string Texto
        {
            get
            {
                if (Entero.HasValue) return Entero.Value.ToString();
                if (Oid != null) return Oid;
                if (Bytes == null) return "";
                if (Tipo == 0x40 && Bytes.Length == 4) return string.Join(".", Bytes.Select(b => b.ToString()));
                bool imprimible = Bytes.All(b => b == 0 || b == 9 || b == 10 || b == 13 || (b >= 32 && b != 127));
                if (imprimible)
                {
                    var s = Encoding.UTF8.GetString(Bytes);
                    if (s.Contains('�')) s = Encoding.GetEncoding(28591).GetString(Bytes);
                    return s.Replace("\0", "").Trim();
                }
                return Hex;
            }
        }

        public string Hex => Bytes == null ? "" : string.Join(":", Bytes.Select(b => b.ToString("X2")));
    }

    /// <summary>Cliente SNMP v1 mínimo (Get y GetNext) para leer modelo, serie, consumibles y alertas.</summary>
    public static class Snmp
    {
        public const string SysDescr = "1.3.6.1.2.1.1.1.0";
        public const string SysName = "1.3.6.1.2.1.1.5.0";
        public const string HrDeviceDescr = "1.3.6.1.2.1.25.3.2.1.3.1";
        public const string PrtSerie = "1.3.6.1.2.1.43.5.1.1.17.1";
        public const string PrtContador = "1.3.6.1.2.1.43.10.2.1.4.1.1";
        public const string HrPrinterStatus = "1.3.6.1.2.1.25.3.5.1.1.1";
        public const string HrErrorState = "1.3.6.1.2.1.25.3.5.1.2.1";
        public const string SuministroDesc = "1.3.6.1.2.1.43.11.1.1.6.1";
        public const string SuministroMax = "1.3.6.1.2.1.43.11.1.1.8.1";
        public const string SuministroNivel = "1.3.6.1.2.1.43.11.1.1.9.1";
        public const string AlertaSeveridad = "1.3.6.1.2.1.43.18.1.1.2.1";
        public const string AlertaDesc = "1.3.6.1.2.1.43.18.1.1.8.1";
        public const string Pantalla = "1.3.6.1.2.1.43.16.5.1.2.1";

        private static int _id = Environment.TickCount & 0x7FFF;

        public static Dictionary<string, SnmpValor> Get(string ip, IEnumerable<string> oids, string comunidad = "public", int timeoutMs = 800, int reintentos = 1)
        {
            var lista = oids.ToList();
            var r = Pedir(ip, 0xA0, lista, comunidad, timeoutMs, reintentos);
            if (r == null) return null;
            var d = new Dictionary<string, SnmpValor>();
            foreach (var kv in r) d[kv.Key] = kv.Value;
            return d;
        }

        public static List<KeyValuePair<string, SnmpValor>> Caminar(string ip, string raiz, string comunidad = "public", int max = 120, int timeoutMs = 800)
        {
            var res = new List<KeyValuePair<string, SnmpValor>>();
            string actual = raiz;
            for (int i = 0; i < max; i++)
            {
                var r = Pedir(ip, 0xA1, new List<string> { actual }, comunidad, timeoutMs, 1);
                if (r == null || r.Count == 0) break;
                var kv = r[0];
                if (!kv.Key.StartsWith(raiz + ".") || kv.Value.EsError) break;
                if (kv.Key == actual) break;
                res.Add(kv);
                actual = kv.Key;
            }
            return res;
        }

        private static List<KeyValuePair<string, SnmpValor>> Pedir(string ip, byte pdu, List<string> oids, string comunidad, int timeoutMs, int reintentos)
        {
            int id = Interlocked.Increment(ref _id);
            byte[] paquete = Construir(pdu, id, oids, comunidad);
            for (int intento = 0; intento <= reintentos; intento++)
            {
                try
                {
                    using (var udp = new UdpClient())
                    {
                        udp.Client.ReceiveTimeout = timeoutMs;
                        var destino = new IPEndPoint(IPAddress.Parse(ip), 161);
                        udp.Send(paquete, paquete.Length, destino);
                        var desde = new IPEndPoint(IPAddress.Any, 0);
                        var fin = DateTime.UtcNow.AddMilliseconds(timeoutMs);
                        while (DateTime.UtcNow < fin)
                        {
                            byte[] resp = udp.Receive(ref desde);
                            var r = Analizar(resp, id);
                            if (r != null) return r;
                        }
                    }
                }
                catch (SocketException) { }
                catch (Exception) { return null; }
            }
            return null;
        }

        // ---------- Codificación BER ----------

        private static byte[] Construir(byte pdu, int id, List<string> oids, string comunidad)
        {
            var binds = new MemoryStream();
            foreach (var oid in oids)
            {
                var vb = Concat(Tlv(0x06, CodificarOid(oid)), new byte[] { 0x05, 0x00 });
                Escribir(binds, Tlv(0x30, vb));
            }
            var cuerpoPdu = Concat(Tlv(0x02, Entero(id)), Tlv(0x02, Entero(0)), Tlv(0x02, Entero(0)), Tlv(0x30, binds.ToArray()));
            var msg = Concat(Tlv(0x02, Entero(0)), Tlv(0x04, Encoding.ASCII.GetBytes(comunidad)), Tlv(pdu, cuerpoPdu));
            return Tlv(0x30, msg);
        }

        private static void Escribir(MemoryStream ms, byte[] b) => ms.Write(b, 0, b.Length);

        private static byte[] Concat(params byte[][] partes)
        {
            var ms = new MemoryStream();
            foreach (var p in partes) Escribir(ms, p);
            return ms.ToArray();
        }

        private static byte[] Tlv(byte tipo, byte[] valor)
        {
            var ms = new MemoryStream();
            ms.WriteByte(tipo);
            int n = valor.Length;
            if (n < 128) ms.WriteByte((byte)n);
            else if (n < 256) { ms.WriteByte(0x81); ms.WriteByte((byte)n); }
            else { ms.WriteByte(0x82); ms.WriteByte((byte)(n >> 8)); ms.WriteByte((byte)n); }
            Escribir(ms, valor);
            return ms.ToArray();
        }

        private static byte[] Entero(long v)
        {
            var bytes = new List<byte>();
            do { bytes.Insert(0, (byte)(v & 0xFF)); v >>= 8; }
            while (v != 0 && v != -1);
            if (v == 0 && (bytes[0] & 0x80) != 0) bytes.Insert(0, 0);
            if (v == -1 && (bytes[0] & 0x80) == 0) bytes.Insert(0, 0xFF);
            return bytes.ToArray();
        }

        private static byte[] CodificarOid(string oid)
        {
            var partes = oid.Split('.').Select(uint.Parse).ToArray();
            var ms = new MemoryStream();
            ms.WriteByte((byte)(partes[0] * 40 + partes[1]));
            for (int i = 2; i < partes.Length; i++)
            {
                uint v = partes[i];
                var pila = new Stack<byte>();
                pila.Push((byte)(v & 0x7F));
                v >>= 7;
                while (v > 0) { pila.Push((byte)((v & 0x7F) | 0x80)); v >>= 7; }
                while (pila.Count > 0) ms.WriteByte(pila.Pop());
            }
            return ms.ToArray();
        }

        // ---------- Decodificación ----------

        private sealed class Nodo { public byte Tipo; public byte[] Valor; }

        private static Nodo Leer(byte[] b, ref int pos)
        {
            byte tipo = b[pos++];
            int len = b[pos++];
            if ((len & 0x80) != 0)
            {
                int n = len & 0x7F; len = 0;
                for (int i = 0; i < n; i++) len = (len << 8) | b[pos++];
            }
            var valor = new byte[len];
            Array.Copy(b, pos, valor, 0, len);
            pos += len;
            return new Nodo { Tipo = tipo, Valor = valor };
        }

        private static List<Nodo> Hijos(byte[] b)
        {
            var l = new List<Nodo>();
            int pos = 0;
            while (pos < b.Length) l.Add(Leer(b, ref pos));
            return l;
        }

        private static long LeerEntero(byte[] v, bool sinSigno)
        {
            long r = (!sinSigno && v.Length > 0 && (v[0] & 0x80) != 0) ? -1 : 0;
            foreach (var x in v) r = (r << 8) | x;
            return r;
        }

        private static string DecodificarOid(byte[] v)
        {
            if (v.Length == 0) return "";
            var sb = new StringBuilder();
            sb.Append(v[0] / 40).Append('.').Append(v[0] % 40);
            long acc = 0;
            for (int i = 1; i < v.Length; i++)
            {
                acc = (acc << 7) | (uint)(v[i] & 0x7F);
                if ((v[i] & 0x80) == 0) { sb.Append('.').Append(acc); acc = 0; }
            }
            return sb.ToString();
        }

        private static List<KeyValuePair<string, SnmpValor>> Analizar(byte[] resp, int idEsperado)
        {
            try
            {
                int pos = 0;
                var msg = Leer(resp, ref pos);
                if (msg.Tipo != 0x30) return null;
                var partes = Hijos(msg.Valor);
                if (partes.Count < 3 || partes[2].Tipo != 0xA2) return null;
                var pdu = Hijos(partes[2].Valor);
                if ((int)LeerEntero(pdu[0].Valor, false) != idEsperado) return null;
                long error = LeerEntero(pdu[1].Valor, false);
                var lista = new List<KeyValuePair<string, SnmpValor>>();
                if (error != 0) return lista; // noSuchName (v1) u otro error: sin datos
                foreach (var vb in Hijos(pdu[3].Valor))
                {
                    var par = Hijos(vb.Valor);
                    string oid = DecodificarOid(par[0].Valor);
                    var n = par[1];
                    var val = new SnmpValor { Tipo = n.Tipo, Bytes = n.Valor };
                    switch (n.Tipo)
                    {
                        case 0x02: val.Entero = LeerEntero(n.Valor, false); break;
                        case 0x41: case 0x42: case 0x43: case 0x46: val.Entero = LeerEntero(n.Valor, true); break;
                        case 0x06: val.Oid = DecodificarOid(n.Valor); break;
                    }
                    lista.Add(new KeyValuePair<string, SnmpValor>(oid, val));
                }
                return lista;
            }
            catch { return null; }
        }
    }
}
