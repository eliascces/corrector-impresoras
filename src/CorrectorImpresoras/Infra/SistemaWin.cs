using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace CorrectorImpresoras.Infra
{
    public sealed class PerfilRed
    {
        public string Nombre;
        public int Categoria; // 0 Pública, 1 Privada, 2 Dominio
        public string CategoriaTexto => Categoria == 0 ? "Pública" : Categoria == 1 ? "Privada" : "Dominio";
    }

    /// <summary>Red, firewall, energía, SMB y registro. Todo con alternativas para Windows 7.</summary>
    public static class SistemaWin
    {
        // ---------- Registro ----------

        public static object LeerHKLM(string ruta, string valor)
        {
            using (var k = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64).OpenSubKey(ruta))
                return k?.GetValue(valor);
        }

        public static int? LeerDword(string ruta, string valor)
        {
            var v = LeerHKLM(ruta, valor);
            if (v == null) return null;
            try { return Convert.ToInt32(v); } catch { return null; }
        }

        public static void EscribirDword(string ruta, string valor, int dato)
        {
            using (var k = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64).CreateSubKey(ruta))
                k.SetValue(valor, dato, RegistryValueKind.DWord);
        }

        // ---------- Perfil de red (Pública / Privada) ----------

        private static readonly Guid ClsidNlm = new Guid("DCB00C01-570F-4A9B-8D69-199FDBA5723B");

        public static List<PerfilRed> PerfilesConectados()
        {
            var l = new List<PerfilRed>();
            dynamic nlm = Activator.CreateInstance(Type.GetTypeFromCLSID(ClsidNlm));
            foreach (dynamic red in nlm.GetNetworks(1 /*CONNECTED*/))
                l.Add(new PerfilRed { Nombre = (string)red.GetName(), Categoria = (int)red.GetCategory() });
            return l;
        }

        public static void PonerRedesPrivadas()
        {
            try
            {
                dynamic nlm = Activator.CreateInstance(Type.GetTypeFromCLSID(ClsidNlm));
                foreach (dynamic red in nlm.GetNetworks(1))
                    if ((int)red.GetCategory() == 0) red.SetCategory(1);
            }
            catch (Exception ex)
            {
                var r = Proc.PowerShell("Get-NetConnectionProfile | Where-Object {$_.NetworkCategory -eq 'Public'} | Set-NetConnectionProfile -NetworkCategory Private");
                if (!r.Ok) throw new Exception("No se pudo cambiar el perfil de red: " + ex.Message + " " + r.Todo);
            }
        }

        // ---------- Firewall ----------

        public const string GrupoCompartir = "@FirewallAPI.dll,-28502"; // Compartir archivos e impresoras

        public static bool CompartirPermitidoEnFirewall(out bool firewallActivo)
        {
            dynamic fw = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2"));
            int perfiles = fw.CurrentProfileTypes;
            firewallActivo = false;
            foreach (int p in new[] { 1, 2, 4 })
            {
                if ((perfiles & p) == 0) continue;
                try { if ((bool)fw.get_FirewallEnabled(p)) firewallActivo = true; }
                catch { firewallActivo = true; }
            }
            return (bool)fw.IsRuleGroupCurrentlyEnabled(GrupoCompartir);
        }

        public static void PermitirCompartirEnFirewall()
        {
            dynamic fw = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2"));
            int perfiles = (int)fw.CurrentProfileTypes | 1 | 2; // actual + dominio + privado
            fw.EnableRuleGroup(perfiles, GrupoCompartir, true);
        }

        // ---------- Energía ----------

        /// <summary>Minutos de inactividad antes de suspender con corriente alterna (0 = nunca).</summary>
        public static int? MinutosSuspensionCA()
        {
            var r = Proc.Ejecutar(Proc.Sistema("powercfg.exe"), "/query SCHEME_CURRENT SUB_SLEEP STANDBYIDLE", 20000);
            if (!r.Ok) return null;
            var valores = Regex.Matches(r.Salida, @"0x[0-9a-fA-F]{8}").Cast<Match>().Select(m => Convert.ToInt32(m.Value, 16)).ToList();
            // Los dos últimos hexadecimales son el índice actual en CA y en CC.
            if (valores.Count < 2) return null;
            return valores[valores.Count - 2] / 60;
        }

        public static void DesactivarSuspensionCA()
        {
            var r = Proc.Ejecutar(Proc.Sistema("powercfg.exe"), "/change standby-timeout-ac 0", 20000);
            if (!r.Ok) throw new Exception(r.Todo);
            Proc.Ejecutar(Proc.Sistema("powercfg.exe"), "/change hibernate-timeout-ac 0", 20000);
        }

        // ---------- SMB servidor ----------

        private const string ParamServidor = @"SYSTEM\CurrentControlSet\Services\LanmanServer\Parameters";

        /// <summary>¿Esta PC exige firma SMB a quien se conecta (por ejemplo, la impresora)?</summary>
        public static bool FirmaSmbRequerida(bool win8OSuperior)
        {
            if (win8OSuperior)
            {
                var r = Proc.PowerShell("(Get-SmbServerConfiguration).RequireSecuritySignature", 30000);
                if (r.Ok && bool.TryParse(r.Salida.Trim(), out var v)) return v;
            }
            return (LeerDword(ParamServidor, "RequireSecuritySignature") ?? 0) == 1;
        }

        public static void DesactivarFirmaSmbObligatoria(bool win8OSuperior)
        {
            if (win8OSuperior)
            {
                var r = Proc.PowerShell("Set-SmbServerConfiguration -RequireSecuritySignature $false -Confirm:$false -Force", 30000);
                if (r.Ok) return;
            }
            EscribirDword(ParamServidor, "RequireSecuritySignature", 0);
        }

        /// <summary>null = no se pudo determinar.</summary>
        public static bool? Smb1ServidorHabilitado(bool win8OSuperior)
        {
            if (win8OSuperior)
            {
                var r = Proc.PowerShell("(Get-SmbServerConfiguration).EnableSMB1Protocol", 30000);
                if (r.Ok && bool.TryParse(r.Salida.Trim(), out var v)) return v;
                return null;
            }
            var reg = LeerDword(ParamServidor, "SMB1");
            return reg == null || reg == 1; // Windows 7: habilitado por defecto
        }

        public static string HabilitarSmb1(bool win8OSuperior, int build)
        {
            if (!win8OSuperior)
            {
                EscribirDword(ParamServidor, "SMB1", 1);
                return "SMB1 habilitado en el registro. Reinicie la PC.";
            }
            if (build >= 16299)
            {
                var d = Proc.Ejecutar(Proc.Sistema("dism.exe"), "/online /enable-feature /featurename:SMB1Protocol /all /norestart", 300000);
                if (d.Codigo != 0 && d.Codigo != 3010)
                    throw new Exception("Windows no permitió instalar SMB1 (puede no estar disponible en esta versión). " + d.Todo);
            }
            Proc.PowerShell("Set-SmbServerConfiguration -EnableSMB1Protocol $true -Confirm:$false -Force", 30000);
            return "SMB1 habilitado. Es necesario reiniciar la PC para que tome efecto.";
        }

        public const string RutaLsa = @"SYSTEM\CurrentControlSet\Control\Lsa";

        // ---------- Impresión compartida (RPC) ----------

        public const string RutaRpcCliente = @"SOFTWARE\Policies\Microsoft\Windows NT\Printers\RPC";
        public const string RutaPrint = @"SYSTEM\CurrentControlSet\Control\Print";
        public const string RutaPointAndPrint = @"SOFTWARE\Policies\Microsoft\Windows NT\Printers\PointAndPrint";
    }
}
