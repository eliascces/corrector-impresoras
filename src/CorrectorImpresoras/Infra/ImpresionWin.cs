using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management;
using System.ServiceProcess;

namespace CorrectorImpresoras.Infra
{
    public sealed class TrabajoImpresion
    {
        public string Impresora;
        public string Documento;
        public string Estado;
        public DateTime? Enviado;
        public bool ConError;
    }

    /// <summary>Spooler, colas, puertos TCP/IP e impresoras mediante WMI (Windows 7+).</summary>
    public static class ImpresionWin
    {
        public static ServiceController Spooler() => new ServiceController("Spooler");

        public static string ModoInicio(string servicio)
        {
            var mo = Wmi.Consultar($"SELECT StartMode FROM Win32_Service WHERE Name='{servicio}'").FirstOrDefault();
            return mo == null ? null : Wmi.Texto(mo, "StartMode");
        }

        public static void PonerAutomatico(string servicio)
        {
            var mo = Wmi.Consultar($"SELECT * FROM Win32_Service WHERE Name='{servicio}'").FirstOrDefault();
            if (mo == null) throw new Exception("No existe el servicio " + servicio);
            var r = mo.InvokeMethod("ChangeStartMode", new object[] { "Automatic" });
            if (Convert.ToInt32(r) != 0) throw new Exception($"ChangeStartMode devolvió {r}");
        }

        public static void Iniciar(string servicio)
        {
            using (var sc = new ServiceController(servicio))
            {
                if (sc.Status == ServiceControllerStatus.Running) return;
                if (sc.Status != ServiceControllerStatus.StartPending) sc.Start();
                sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(30));
            }
        }

        public static void Detener(string servicio)
        {
            using (var sc = new ServiceController(servicio))
            {
                if (sc.Status == ServiceControllerStatus.Stopped) return;
                if (sc.CanStop) sc.Stop();
                sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(30));
            }
        }

        public static List<TrabajoImpresion> Trabajos()
        {
            var l = new List<TrabajoImpresion>();
            foreach (var mo in Wmi.Consultar("SELECT * FROM Win32_PrintJob"))
            {
                long mask = Wmi.Num(mo, "StatusMask");
                string nombre = Wmi.Texto(mo, "Name") ?? "";
                var t = new TrabajoImpresion
                {
                    Impresora = nombre.Contains(",") ? nombre.Substring(0, nombre.LastIndexOf(',')) : nombre,
                    Documento = Wmi.Texto(mo, "Document"),
                    Estado = Wmi.Texto(mo, "JobStatus") ?? Wmi.Texto(mo, "Status"),
                    Enviado = Wmi.Fecha(mo, "TimeSubmitted"),
                };
                // 2 error, 4 eliminando, 32 sin conexión, 64 sin papel, 512 bloqueado, 1024 intervención
                t.ConError = (mask & (2 | 4 | 32 | 64 | 512 | 1024)) != 0 ||
                             (t.Enviado.HasValue && (DateTime.Now - t.Enviado.Value).TotalMinutes > 15);
                l.Add(t);
            }
            return l;
        }

        public static string CarpetaCola => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"spool\PRINTERS");

        /// <summary>Detiene el Spooler, borra los archivos de la cola y lo vuelve a iniciar.</summary>
        public static int VaciarCola()
        {
            Detener("Spooler");
            int borrados = 0;
            try
            {
                foreach (var f in Directory.GetFiles(CarpetaCola))
                {
                    try { File.Delete(f); borrados++; } catch { }
                }
            }
            finally
            {
                Iniciar("Spooler");
            }
            return borrados;
        }

        public static ManagementObject Impresora(string nombre)
        {
            return Wmi.Consultar($"SELECT * FROM Win32_Printer WHERE Name='{Wmi.Esc(nombre)}'").FirstOrDefault()
                ?? throw new Exception("No se encontró la impresora " + nombre);
        }

        public static void Reanudar(string nombre)
        {
            var mo = Impresora(nombre);
            try { mo.InvokeMethod("Resume", null); } catch { }
            if (Wmi.Bool(mo, "WorkOffline"))
            {
                mo["WorkOffline"] = false;
                mo.Put();
            }
        }

        public static ManagementObject PuertoTcp(string nombre)
        {
            return Wmi.Consultar($"SELECT * FROM Win32_TCPIPPrinterPort WHERE Name='{Wmi.Esc(nombre)}'").FirstOrDefault();
        }

        /// <summary>Crea un puerto Standard TCP/IP RAW 9100 (sin SNMP de estado) y devuelve su nombre.</summary>
        public static string CrearPuertoTcp(string ip, int puerto = 9100)
        {
            string nombre = "IP_" + ip;
            if (PuertoTcp(nombre) != null) return nombre;
            try
            {
                using (var cls = Wmi.Clase("Win32_TCPIPPrinterPort"))
                using (var p = cls.CreateInstance())
                {
                    p["Name"] = nombre;
                    p["Protocol"] = 1;
                    p["HostAddress"] = ip;
                    p["PortNumber"] = puerto;
                    p["SNMPEnabled"] = false;
                    p.Put();
                }
            }
            catch (Exception ex)
            {
                // Alternativa: el script de administración de Windows.
                var vbs = BuscarScript("prnport.vbs");
                if (vbs == null) throw new Exception("No se pudo crear el puerto: " + ex.Message);
                var r = Proc.Ejecutar(Proc.Sistema("cscript.exe"), $"//nologo \"{vbs}\" -a -r {nombre} -h {ip} -o raw -n {puerto}");
                if (!r.Ok && PuertoTcp(nombre) == null) throw new Exception("No se pudo crear el puerto: " + r.Todo);
            }
            if (PuertoTcp(nombre) == null) throw new Exception("Windows no registró el puerto " + nombre);
            return nombre;
        }

        public static void AsignarPuerto(string impresora, string puerto)
        {
            try
            {
                var mo = Impresora(impresora);
                mo["PortName"] = puerto;
                mo.Put();
            }
            catch (Exception ex)
            {
                var r = Proc.Ejecutar(Proc.Sistema("rundll32.exe"), $"printui.dll,PrintUIEntry /Xs /n \"{impresora}\" PortName \"{puerto}\"");
                if (!string.Equals(Wmi.Texto(Impresora(impresora), "PortName"), puerto, StringComparison.OrdinalIgnoreCase))
                    throw new Exception("No se pudo cambiar el puerto: " + ex.Message + " " + r.Todo);
            }
        }

        public static void DesactivarSnmp(string puerto)
        {
            var p = PuertoTcp(puerto) ?? throw new Exception("No se encontró el puerto " + puerto);
            p["SNMPEnabled"] = false;
            p.Put();
        }

        public static void AbrirPreferencias(string impresora)
        {
            System.Diagnostics.Process.Start(Proc.Sistema("rundll32.exe"), $"printui.dll,PrintUIEntry /e /n \"{impresora}\"");
        }

        private static string BuscarScript(string nombre)
        {
            try
            {
                var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "Printing_Admin_Scripts");
                if (!Directory.Exists(dir)) return null;
                return Directory.GetFiles(dir, nombre, SearchOption.AllDirectories).FirstOrDefault();
            }
            catch { return null; }
        }
    }
}
