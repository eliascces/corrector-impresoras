using System;
using System.Collections.Generic;
using System.Management;

namespace CorrectorImpresoras.Infra
{
    public static class Wmi
    {
        private static ManagementScope Ambito()
        {
            var opciones = new ConnectionOptions { EnablePrivileges = true, Impersonation = ImpersonationLevel.Impersonate };
            var scope = new ManagementScope(@"\\.\root\cimv2", opciones);
            scope.Connect();
            return scope;
        }

        public static List<ManagementObject> Consultar(string wql)
        {
            var lista = new List<ManagementObject>();
            using (var s = new ManagementObjectSearcher(Ambito(), new ObjectQuery(wql)))
            {
                foreach (ManagementObject mo in s.Get()) lista.Add(mo);
            }
            return lista;
        }

        public static ManagementClass Clase(string nombre)
        {
            return new ManagementClass(Ambito(), new ManagementPath(nombre), null);
        }

        /// <summary>Escapa un valor para usarlo entre comillas simples en WQL.</summary>
        public static string Esc(string valor) => (valor ?? "").Replace("\\", "\\\\").Replace("'", "\\'");

        public static string Texto(ManagementBaseObject mo, string prop)
        {
            try { return mo[prop]?.ToString(); } catch { return null; }
        }

        public static bool Bool(ManagementBaseObject mo, string prop)
        {
            try { var v = mo[prop]; return v != null && Convert.ToBoolean(v); } catch { return false; }
        }

        public static long Num(ManagementBaseObject mo, string prop, long defecto = 0)
        {
            try { var v = mo[prop]; return v == null ? defecto : Convert.ToInt64(v); } catch { return defecto; }
        }

        public static DateTime? Fecha(ManagementBaseObject mo, string prop)
        {
            try
            {
                var v = mo[prop] as string;
                if (string.IsNullOrEmpty(v)) return null;
                return ManagementDateTimeConverter.ToDateTime(v);
            }
            catch { return null; }
        }
    }
}
