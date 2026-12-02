using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management;
using System.Security.AccessControl;
using System.Security.Principal;

namespace CorrectorImpresoras.Infra
{
    public sealed class Recurso
    {
        public string Nombre;
        public string Ruta;
    }

    /// <summary>Recursos compartidos SMB y permisos (compatible con Windows 7).</summary>
    public static class Compartidos
    {
        public static List<Recurso> Listar()
        {
            var l = new List<Recurso>();
            foreach (var mo in Wmi.Consultar("SELECT Name, Path, Type FROM Win32_Share"))
            {
                if (Wmi.Num(mo, "Type") != 0) continue; // solo discos
                var n = Wmi.Texto(mo, "Name");
                if (n == null || n.EndsWith("$")) continue;
                l.Add(new Recurso { Nombre = n, Ruta = Wmi.Texto(mo, "Path") });
            }
            return l;
        }

        public static Recurso Buscar(string nombre)
        {
            var mo = Wmi.Consultar($"SELECT Name, Path FROM Win32_Share WHERE Name='{Wmi.Esc(nombre)}'").FirstOrDefault();
            return mo == null ? null : new Recurso { Nombre = Wmi.Texto(mo, "Name"), Ruta = Wmi.Texto(mo, "Path") };
        }

        public static string NombreCuenta(WellKnownSidType tipo)
        {
            return new SecurityIdentifier(tipo, null).Translate(typeof(NTAccount)).Value;
        }

        /// <summary>Crea (o recrea) el recurso con control total para el usuario de escaneo y los administradores.</summary>
        public static void Crear(string nombre, string ruta, string usuario)
        {
            if (Buscar(nombre) != null) Eliminar(nombre);
            string admins = NombreCuenta(WellKnownSidType.BuiltinAdministratorsSid);
            string args = $"share \"{nombre}={ruta.TrimEnd('\\')}\" /GRANT:\"{usuario}\",FULL /GRANT:\"{admins}\",FULL /UNLIMITED /REMARK:\"Carpeta de escaneo\"";
            var r = Proc.Ejecutar(Proc.Sistema("net.exe"), args);
            if (!r.Ok) throw new Exception("net share falló: " + r.Todo);
        }

        public static void Eliminar(string nombre)
        {
            var r = Proc.Ejecutar(Proc.Sistema("net.exe"), $"share \"{nombre}\" /delete /y");
            if (!r.Ok) throw new Exception("No se pudo quitar el recurso: " + r.Todo);
        }

        private static readonly string[] SidsAmplios = { "S-1-1-0", "S-1-5-11", "S-1-5-32-545" }; // Todos, Usuarios autenticados, Usuarios

        /// <summary>¿El usuario puede escribir a través del recurso? Lee la DACL del recurso.</summary>
        public static bool PermiteEscritura(string recurso, string sidUsuario, out string detalle)
        {
            detalle = "";
            var mo = Wmi.Consultar($"SELECT * FROM Win32_LogicalShareSecuritySetting WHERE Name='{Wmi.Esc(recurso)}'").FirstOrDefault();
            if (mo == null) { detalle = "No se pudo leer la seguridad del recurso."; return false; }
            var salida = mo.InvokeMethod("GetSecurityDescriptor", null, null);
            var sd = salida?["Descriptor"] as ManagementBaseObject;
            var dacl = sd?["DACL"] as ManagementBaseObject[];
            if (dacl == null) { detalle = "El recurso no tiene lista de permisos (acceso total)."; return true; }
            var lineas = new List<string>();
            bool ok = false;
            foreach (var ace in dacl)
            {
                var trustee = ace["Trustee"] as ManagementBaseObject;
                string sid = trustee?["SIDString"]?.ToString();
                string nombre = trustee?["Name"]?.ToString() ?? sid;
                uint mascara = Convert.ToUInt32(ace["AccessMask"]);
                uint tipo = Convert.ToUInt32(ace["AceType"]);
                string nivel = (mascara & 0x1F01FF) == 0x1F01FF ? "Control total" : (mascara & 0x2) != 0 ? "Cambiar" : "Leer";
                lineas.Add($"{nombre}: {nivel}{(tipo == 1 ? " (DENEGADO)" : "")}");
                if (tipo == 0 && (mascara & 0x2) != 0 && (sid == sidUsuario || SidsAmplios.Contains(sid))) ok = true;
                if (tipo == 1 && (sid == sidUsuario || SidsAmplios.Contains(sid)) && (mascara & 0x2) != 0) { ok = false; break; }
            }
            detalle = string.Join("\r\n", lineas);
            return ok;
        }

        /// <summary>¿El usuario puede escribir en la carpeta según NTFS?</summary>
        public static bool NtfsPermiteEscritura(string ruta, string sidUsuario, out string detalle)
        {
            var di = new DirectoryInfo(ruta);
            var acl = di.GetAccessControl(AccessControlSections.Access);
            var reglas = acl.GetAccessRules(true, true, typeof(SecurityIdentifier));
            bool permitido = false, denegado = false;
            var lineas = new List<string>();
            foreach (FileSystemAccessRule r in reglas)
            {
                string sid = r.IdentityReference.Value;
                bool aplica = sid == sidUsuario || SidsAmplios.Contains(sid);
                bool escribe = (r.FileSystemRights & FileSystemRights.WriteData) != 0;
                if (aplica && escribe)
                {
                    if (r.AccessControlType == AccessControlType.Allow) permitido = true; else denegado = true;
                }
                if (aplica) lineas.Add($"{Nombre(sid)}: {r.FileSystemRights}{(r.AccessControlType == AccessControlType.Deny ? " (DENEGADO)" : "")}");
            }
            detalle = lineas.Count == 0 ? "Ninguna regla aplica al usuario." : string.Join("\r\n", lineas.Distinct());
            return permitido && !denegado;
        }

        public static void NtfsDarModificar(string ruta, string sidUsuario)
        {
            var di = new DirectoryInfo(ruta);
            var acl = di.GetAccessControl(AccessControlSections.Access);
            acl.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(sidUsuario), FileSystemRights.Modify | FileSystemRights.Synchronize,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            di.SetAccessControl(acl);
        }

        private static string Nombre(string sid)
        {
            try { return new SecurityIdentifier(sid).Translate(typeof(NTAccount)).Value; } catch { return sid; }
        }
    }
}
