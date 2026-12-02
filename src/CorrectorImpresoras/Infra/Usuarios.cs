using System;
using System.DirectoryServices;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32;

namespace CorrectorImpresoras.Infra
{
    public sealed class EstadoUsuario
    {
        public bool Existe;
        public bool Deshabilitado;
        public bool Bloqueado;
        public bool NoVence;
        public string Sid;
    }

    /// <summary>Usuarios locales mediante el proveedor WinNT (funciona de Windows 7 a 11).</summary>
    public static class Usuarios
    {
        private const int UF_ACCOUNTDISABLE = 0x2;
        private const int UF_LOCKOUT = 0x10;
        private const int UF_PASSWD_CANT_CHANGE = 0x40;
        private const int UF_NORMAL_ACCOUNT = 0x200;
        private const int UF_DONT_EXPIRE_PASSWD = 0x10000;

        private static DirectoryEntry Equipo() => new DirectoryEntry("WinNT://" + Environment.MachineName + ",computer");

        private static DirectoryEntry Buscar(DirectoryEntry eq, string nombre)
        {
            try { return eq.Children.Find(nombre, "user"); }
            catch (COMException) { return null; }
        }

        public static EstadoUsuario Estado(string nombre)
        {
            using (var eq = Equipo())
            using (var u = Buscar(eq, nombre))
            {
                if (u == null) return new EstadoUsuario { Existe = false };
                int flags = (int)u.Properties["UserFlags"].Value;
                return new EstadoUsuario
                {
                    Existe = true,
                    Deshabilitado = (flags & UF_ACCOUNTDISABLE) != 0,
                    Bloqueado = (flags & UF_LOCKOUT) != 0 || Convert.ToBoolean(u.InvokeGet("IsAccountLocked")),
                    NoVence = (flags & UF_DONT_EXPIRE_PASSWD) != 0,
                    Sid = Sid(nombre)
                };
            }
        }

        public static string Sid(string nombre)
        {
            try { return new NTAccount(Environment.MachineName, nombre).Translate(typeof(SecurityIdentifier)).Value; }
            catch { return null; }
        }

        /// <summary>Crea o corrige el usuario: habilitado, desbloqueado y con contraseña que no vence.</summary>
        public static void CrearOCorregir(string nombre, string contrasena)
        {
            using (var eq = Equipo())
            {
                var u = Buscar(eq, nombre);
                bool nuevo = u == null;
                if (nuevo)
                {
                    u = eq.Children.Add(nombre, "user");
                    u.Invoke("SetPassword", contrasena);
                    u.Properties["Description"].Value = "Usuario para escanear a carpeta desde la impresora";
                    u.Properties["FullName"].Value = "Escaneo";
                    u.CommitChanges();
                }
                else if (!string.IsNullOrEmpty(contrasena))
                {
                    u.Invoke("SetPassword", contrasena);
                }
                int flags = (int)u.Properties["UserFlags"].Value;
                flags &= ~UF_ACCOUNTDISABLE;
                flags &= ~UF_LOCKOUT;
                flags |= UF_DONT_EXPIRE_PASSWD | UF_PASSWD_CANT_CHANGE | UF_NORMAL_ACCOUNT;
                u.Properties["UserFlags"].Value = flags;
                try { u.InvokeSet("IsAccountLocked", false); } catch { }
                u.CommitChanges();

                if (nuevo)
                {
                    try
                    {
                        string grupoUsuarios = new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null).Translate(typeof(NTAccount)).Value;
                        grupoUsuarios = grupoUsuarios.Substring(grupoUsuarios.IndexOf('\\') + 1);
                        using (var g = eq.Children.Find(grupoUsuarios, "group")) g.Invoke("Add", u.Path);
                    }
                    catch { /* ya era miembro del grupo */ }
                }
                u.Dispose();
            }
            OcultarDeInicioDeSesion(nombre);
        }

        /// <summary>Evita que el usuario de escaneo aparezca en la pantalla de inicio del cliente.</summary>
        public static void OcultarDeInicioDeSesion(string nombre)
        {
            try
            {
                using (var k = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon\SpecialAccounts\UserList"))
                    k.SetValue(nombre, 0, RegistryValueKind.DWord);
            }
            catch { }
        }

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool LogonUser(string usuario, string dominio, string clave, int tipo, int proveedor, out IntPtr token);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr h);

        /// <summary>Comprueba la contraseña con un inicio de sesión de red (igual que lo hará la impresora).</summary>
        public static bool ValidarContrasena(string nombre, string contrasena, out int error)
        {
            error = 0;
            if (LogonUser(nombre, Environment.MachineName, contrasena, 3 /*NETWORK*/, 0, out var token))
            {
                CloseHandle(token);
                return true;
            }
            error = Marshal.GetLastWin32Error();
            return false;
        }
    }
}
