using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using CorrectorImpresoras.Core;
using CorrectorImpresoras.Infra;

namespace CorrectorImpresoras.Checks
{
    internal static class Esc
    {
        public static ConfigEscaneo Cfg(Contexto c) => c.Escaneo;

        public static Resultado SinConfig() => Resultado.Info("Primero configure la carpeta de escaneo.");

        /// <summary>Garantiza carpeta + recurso + permisos en un paso (lo usan varias reparaciones).</summary>
        public static string PrepararTodo(Contexto ctx)
        {
            var c = ctx.Escaneo;
            var hechos = new System.Collections.Generic.List<string>();
            if (!Directory.Exists(c.Ruta)) { Directory.CreateDirectory(c.Ruta); hechos.Add("creó " + c.Ruta); }
            var u = Usuarios.Estado(c.Usuario);
            var r = Compartidos.Buscar(c.Recurso);
            if (r == null || !MismaRuta(r.Ruta, c.Ruta))
            {
                if (!u.Existe) throw new Exception($"Primero cree el usuario «{c.Usuario}» (verificación del usuario de escaneo).");
                Compartidos.Crear(c.Recurso, c.Ruta, c.Usuario);
                hechos.Add($"compartió {c.Ruta} como «{c.Recurso}»");
            }
            if (u.Existe && !Compartidos.NtfsPermiteEscritura(c.Ruta, u.Sid, out _))
            {
                Compartidos.NtfsDarModificar(c.Ruta, u.Sid);
                hechos.Add($"dio permiso de escritura a «{c.Usuario}»");
            }
            c.Guardar();
            return string.Join("; ", hechos);
        }

        public static bool MismaRuta(string a, string b) =>
            string.Equals((a ?? "").TrimEnd('\\'), (b ?? "").TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

        public static void AccesoDirectoEscritorio(string ruta, string nombre)
        {
            try
            {
                string escritorio = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
                string lnk = Path.Combine(escritorio, nombre + ".lnk");
                if (File.Exists(lnk)) return;
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                dynamic acc = shell.CreateShortcut(lnk);
                acc.TargetPath = ruta;
                acc.Description = "Documentos escaneados";
                acc.Save();
            }
            catch { }
        }
    }

    public sealed class EscaneoSinConfigurar : Verificacion
    {
        public EscaneoSinConfigurar() : base(Etapa.Escaneo, "Carpeta de escaneo") { }

        public override Resultado Diagnosticar(Contexto ctx)
        {
            if (ctx.Escaneo != null) return Resultado.Ok($"Configurada: {ctx.Escaneo.Ruta} → «{ctx.Escaneo.Recurso}».");
            return Resultado.Info("No hay carpeta de escaneo configurada ni detectada en esta PC.",
                    "No se encontró ningún recurso compartido con nombre de escaneo. Indique la carpeta donde la impresora debe dejar los escaneos " +
                    "(o una nueva, por ejemplo C:\\Escaneos) para revisar todo lo necesario.")
                .ConReparacion("Configurar la carpeta de escaneo");
        }

        public override string Reparar(Contexto ctx, IInteraccion ui)
        {
            if (!ui.ConfigurarEscaneo()) throw new OperationCanceledException();
            return null;
        }
    }

    public sealed class CarpetaExiste : Verificacion
    {
        public CarpetaExiste() : base(Etapa.Escaneo, "La carpeta existe") { }

        public override Resultado Diagnosticar(Contexto ctx)
        {
            var c = Esc.Cfg(ctx);
            if (Directory.Exists(c.Ruta)) return Resultado.Ok(c.Ruta, $"La carpeta {c.Ruta} existe.");
            return Resultado.Falla($"La carpeta {c.Ruta} ya no existe.", "Alguien la borró, la renombró o la movió. La impresora no tiene dónde dejar los escaneos.")
                .ConReparacion("Crear la carpeta");
        }

        public override string Reparar(Contexto ctx, IInteraccion ui)
        {
            Directory.CreateDirectory(ctx.Escaneo.Ruta);
            Esc.AccesoDirectoEscritorio(ctx.Escaneo.Ruta, "Escaneos");
            return $"Carpeta {ctx.Escaneo.Ruta} creada.";
        }
    }

    public sealed class CarpetaFueraDeOneDrive : Verificacion
    {
        public CarpetaFueraDeOneDrive() : base(Etapa.Escaneo, "Carpeta fuera de OneDrive") { }

        public override Resultado Diagnosticar(Contexto ctx)
        {
            var c = Esc.Cfg(ctx);
            bool enOneDrive = c.Ruta.IndexOf("\\OneDrive", StringComparison.OrdinalIgnoreCase) >= 0;
            string od = Environment.GetEnvironmentVariable("OneDrive");
            if (!string.IsNullOrEmpty(od) && c.Ruta.StartsWith(od, StringComparison.OrdinalIgnoreCase)) enOneDrive = true;
            if (!enOneDrive) return Resultado.Ok("No está dentro de OneDrive.");
            return Resultado.Aviso("La carpeta está dentro de OneDrive: cuando OneDrive la mueve o libera espacio, el escaneo falla.",
                    $"{c.Ruta} está sincronizada con OneDrive. OneDrive mueve Escritorio y Documentos por su cuenta y deja archivos solo en la nube, " +
                    "lo que rompe la ruta compartida.\r\n\r\nRecomendación: usar C:\\Escaneos (con acceso directo en el escritorio).")
                .ConReparacion("Mover la carpeta de escaneo a C:\\Escaneos",
                    "Se creará C:\\Escaneos, se compartirá con el mismo nombre de recurso y se pondrá un acceso directo en el escritorio. Los archivos ya escaneados quedan donde están. La ruta en la impresora no cambia si usa el mismo nombre de recurso.");
        }

        public override string Reparar(Contexto ctx, IInteraccion ui)
        {
            string anterior = ctx.Escaneo.Ruta;
            ctx.Escaneo.Ruta = @"C:\Escaneos";
            string hecho = Esc.PrepararTodo(ctx);
            Esc.AccesoDirectoEscritorio(ctx.Escaneo.Ruta, "Escaneos");
            return $"Carpeta de escaneo movida de {anterior} a C:\\Escaneos ({hecho}).";
        }
    }

    public sealed class RecursoCompartido : Verificacion
    {
        public RecursoCompartido() : base(Etapa.Escaneo, "Recurso compartido") { }

        public override Resultado Diagnosticar(Contexto ctx)
        {
            var c = Esc.Cfg(ctx);
            var r = Compartidos.Buscar(c.Recurso);
            string todos = string.Join("\r\n", Compartidos.Listar().Select(x => $"• «{x.Nombre}» → {x.Ruta}"));
            string det = "Recursos compartidos en esta PC:\r\n" + (todos.Length > 0 ? todos : "(ninguno)");
            if (r == null)
                return Resultado.Falla($"No existe el recurso «{c.Recurso}»: la ruta \\\\{ctx.Equipo.Nombre}\\{c.Recurso} no lleva a ningún lado.", det)
                    .ConReparacion($"Compartir {c.Ruta} como «{c.Recurso}»");
            if (!Esc.MismaRuta(r.Ruta, c.Ruta))
            {
                if (!Directory.Exists(r.Ruta))
                    return Resultado.Falla($"«{c.Recurso}» apunta a {r.Ruta}, que ya no existe.", det)
                        .ConReparacion($"Apuntar «{c.Recurso}» a {c.Ruta}");
                return Resultado.Aviso($"«{c.Recurso}» apunta a {r.Ruta}, no a {c.Ruta}.", det)
                    .ConReparacion("Elegir la carpeta correcta");
            }
            return Resultado.Ok($"«{c.Recurso}» → {r.Ruta}", det);
        }

        public override string Reparar(Contexto ctx, IInteraccion ui)
        {
            var c = ctx.Escaneo;
            var r = Compartidos.Buscar(c.Recurso);
            if (r != null && !Esc.MismaRuta(r.Ruta, c.Ruta) && Directory.Exists(r.Ruta))
            {
                int sel = ui.Elegir("¿Qué carpeta es la de escaneo?", $"El recurso «{c.Recurso}» apunta a una carpeta distinta de la configurada.",
                    new[] { $"Usar {r.Ruta} (la que ya está compartida)", $"Apuntar el recurso a {c.Ruta}" }, 0);
                if (sel < 0) throw new OperationCanceledException();
                if (sel == 0)
                {
                    c.Ruta = r.Ruta; c.Guardar();
                    return $"Configuración de escaneo actualizada a {r.Ruta}.";
                }
            }
            return Esc.PrepararTodo(ctx) is string s && s.Length > 0 ? "Recurso compartido: " + s : "Recurso compartido correcto.";
        }
    }

    public sealed class UsuarioEscaneo : Verificacion
    {
        public UsuarioEscaneo() : base(Etapa.Escaneo, "Usuario de escaneo") { }

        public override Resultado Diagnosticar(Contexto ctx)
        {
            var c = Esc.Cfg(ctx);
            var u = Usuarios.Estado(c.Usuario);
            string det = $"Cuenta local «{ctx.Equipo.Nombre}\\{c.Usuario}». La impresora inicia sesión con ella para dejar los archivos.\r\n" +
                         "Si el cliente entra a Windows con una cuenta Microsoft o solo con PIN, la impresora no puede usar esa cuenta: por eso conviene un usuario local dedicado.";
            if (!u.Existe)
                return Resultado.Falla($"No existe el usuario local «{c.Usuario}».", det)
                    .ConReparacion($"Crear el usuario «{c.Usuario}»");
            if (u.Deshabilitado || u.Bloqueado)
                return Resultado.Falla($"El usuario «{c.Usuario}» está {(u.Deshabilitado ? "deshabilitado" : "bloqueado")}.", det)
                    .ConReparacion("Habilitar y desbloquear el usuario");
            if (!u.NoVence)
                return Resultado.Aviso($"La contraseña de «{c.Usuario}» vence: un día el escaneo dejará de funcionar.", det)
                    .ConReparacion("Hacer que la contraseña no venza");
            return Resultado.Ok($"«{c.Usuario}» existe, activo y sin vencimiento.", det);
        }

        public override string Reparar(Contexto ctx, IInteraccion ui)
        {
            var c = ctx.Escaneo;
            var u = Usuarios.Estado(c.Usuario);
            string clave = null;
            if (!u.Existe)
            {
                string sugerida = "Escaneo-" + new Random().Next(1000, 9999);
                clave = ui.PedirTexto("Contraseña del usuario de escaneo",
                    $"Contraseña para «{c.Usuario}». Anótela: hay que escribirla también en la libreta de direcciones de la impresora.", c.Contrasena ?? sugerida, false);
                if (string.IsNullOrEmpty(clave)) throw new OperationCanceledException();
            }
            Usuarios.CrearOCorregir(c.Usuario, clave);
            if (clave != null) c.Contrasena = clave;
            c.Guardar();
            return u.Existe ? $"Usuario «{c.Usuario}» habilitado, desbloqueado y sin vencimiento." : $"Usuario local «{c.Usuario}» creado (contraseña sin vencimiento, oculto en la pantalla de inicio).";
        }
    }

    public sealed class PermisoRecurso : Verificacion
    {
        public PermisoRecurso() : base(Etapa.Escaneo, "Permisos del recurso") { }

        public override Resultado Diagnosticar(Contexto ctx)
        {
            var c = Esc.Cfg(ctx);
            if (Compartidos.Buscar(c.Recurso) == null) return Resultado.Info("Se revisa cuando exista el recurso.");
            var u = Usuarios.Estado(c.Usuario);
            if (!u.Existe) return Resultado.Info("Se revisa cuando exista el usuario de escaneo.");
            bool ok = Compartidos.PermiteEscritura(c.Recurso, u.Sid, out string det);
            if (!ok)
                return Resultado.Falla($"El recurso no deja escribir a «{c.Usuario}».", "Permisos del recurso compartido:\r\n" + det)
                    .ConReparacion("Dar control total al usuario de escaneo",
                        $"Se volverá a crear el recurso «{c.Recurso}» con control total para «{c.Usuario}» y los administradores. Si otras personas usaban ese recurso con otros permisos, revíselos después.");
            return Resultado.Ok($"«{c.Usuario}» puede escribir.", "Permisos del recurso compartido:\r\n" + det);
        }

        public override string Reparar(Contexto ctx, IInteraccion ui)
        {
            var c = ctx.Escaneo;
            Compartidos.Crear(c.Recurso, c.Ruta, c.Usuario);
            return $"Recurso «{c.Recurso}» recreado con control total para «{c.Usuario}».";
        }
    }

    public sealed class PermisoCarpeta : Verificacion
    {
        public PermisoCarpeta() : base(Etapa.Escaneo, "Permisos de la carpeta (NTFS)") { }

        public override Resultado Diagnosticar(Contexto ctx)
        {
            var c = Esc.Cfg(ctx);
            if (!Directory.Exists(c.Ruta)) return Resultado.Info("Se revisa cuando exista la carpeta.");
            var u = Usuarios.Estado(c.Usuario);
            if (!u.Existe) return Resultado.Info("Se revisa cuando exista el usuario de escaneo.");
            bool ok = Compartidos.NtfsPermiteEscritura(c.Ruta, u.Sid, out string det);
            if (!ok)
                return Resultado.Falla($"Windows no deja a «{c.Usuario}» guardar archivos en la carpeta.", det)
                    .ConReparacion("Dar permiso de modificar");
            return Resultado.Ok($"«{c.Usuario}» puede guardar archivos.", det);
        }

        public override string Reparar(Contexto ctx, IInteraccion ui)
        {
            var c = ctx.Escaneo;
            Compartidos.NtfsDarModificar(c.Ruta, Usuarios.Estado(c.Usuario).Sid);
            return $"Permiso «Modificar» para «{c.Usuario}» en {c.Ruta}.";
        }
    }

    public sealed class FirmaSmb : Verificacion
    {
        public FirmaSmb() : base(Etapa.Escaneo, "Firma SMB obligatoria") { }

        public override Resultado Diagnosticar(Contexto ctx)
        {
            bool req = SistemaWin.FirmaSmbRequerida(ctx.Equipo.EsWin8OSuperior);
            string det = "Desde Windows 11 24H2, Windows exige por defecto que toda conexión SMB entrante esté firmada. " +
                         "Las bizhub y Epson recientes lo soportan; equipos con firmware antiguo no, y el escaneo falla con error de conexión o de autenticación.";
            if (req)
                return Resultado.Aviso("Exige firma SMB: impresoras con firmware antiguo no pueden escanear aquí.", det + "\r\n\r\nPrimero intente actualizar el firmware de la impresora. Desactive la exigencia solo si el escaneo falla.")
                    .ConReparacion("No exigir firma SMB",
                        "Se desactiva «RequireSecuritySignature» del servidor SMB de esta PC. La firma protege contra la manipulación de datos en la red; desactívela solo si la impresora no puede escanear de otra forma.");
            return Resultado.Ok("No exige firma: cualquier impresora puede conectarse.", det);
        }

        public override string Reparar(Contexto ctx, IInteraccion ui)
        {
            SistemaWin.DesactivarFirmaSmbObligatoria(ctx.Equipo.EsWin8OSuperior);
            return "Servidor SMB: firma ya no obligatoria (RequireSecuritySignature = false).";
        }
    }

    public sealed class ProtocoloSmb1 : Verificacion
    {
        public ProtocoloSmb1() : base(Etapa.Escaneo, "SMB1 para equipos antiguos") { }

        public override Resultado Diagnosticar(Contexto ctx)
        {
            var v = SistemaWin.Smb1ServidorHabilitado(ctx.Equipo.EsWin8OSuperior);
            string det = "SMB1 es el protocolo antiguo de carpetas compartidas. Solo lo necesitan impresoras muy antiguas (por ejemplo, bizhub de antes de 2014 sin actualizar). Es inseguro.";
            if (v == null) return Resultado.Info("No se pudo determinar el estado de SMB1.", det);
            if (v == true) return Resultado.Info("SMB1 habilitado (solo hace falta para equipos antiguos).", det);
            return Resultado.Ok("SMB1 deshabilitado (lo recomendado).", det + "\r\n\r\nSi la impresora es antigua y solo soporta SMB1, se puede habilitar.")
                .ConReparacion("Habilitar SMB1 (equipos antiguos)",
                    "SMB1 es un protocolo inseguro (lo usó el ransomware WannaCry). Habilítelo solo si la impresora no soporta SMB2/3 y no se puede actualizar su firmware. Requiere reiniciar la PC.");
        }

        public override string Reparar(Contexto ctx, IInteraccion ui) => SistemaWin.HabilitarSmb1(ctx.Equipo.EsWin8OSuperior, ctx.Equipo.Build);
    }

    public sealed class NivelNtlm : Verificacion
    {
        public NivelNtlm() : base(Etapa.Escaneo, "Autenticación NTLM") { }

        public override Resultado Diagnosticar(Contexto ctx)
        {
            int nivel = SistemaWin.LeerDword(SistemaWin.RutaLsa, "LmCompatibilityLevel") ?? 3;
            string det = $"LmCompatibilityLevel = {nivel}. Con nivel 5 esta PC rechaza NTLMv1, el único método de algunas impresoras antiguas.";
            if (nivel >= 5)
                return Resultado.Aviso("Rechaza NTLMv1: impresoras antiguas no pueden iniciar sesión.", det)
                    .ConReparacion("Aceptar NTLMv1 (nivel 3)", "Se baja LmCompatibilityLevel a 3 (valor por defecto de Windows). Hágalo solo si la impresora es antigua y falla la autenticación.");
            return Resultado.Ok($"Nivel {nivel}: acepta las impresoras habituales.", det);
        }

        public override string Reparar(Contexto ctx, IInteraccion ui)
        {
            SistemaWin.EscribirDword(SistemaWin.RutaLsa, "LmCompatibilityLevel", 3);
            return "LmCompatibilityLevel = 3.";
        }
    }

    /// <summary>Prueba real: se conecta al recurso como lo haría la impresora y escribe un archivo.</summary>
    public sealed class PruebaEscritura : Verificacion
    {
        public PruebaEscritura() : base(Etapa.Escaneo, "Prueba real de escritura") { }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private class NETRESOURCE
        {
            public int dwScope, dwType = 1 /*DISK*/, dwDisplayType, dwUsage;
            public string lpLocalName, lpRemoteName, lpComment, lpProvider;
        }

        [DllImport("mpr.dll", CharSet = CharSet.Unicode)]
        private static extern int WNetAddConnection2(NETRESOURCE nr, string clave, string usuario, int flags);

        [DllImport("mpr.dll", CharSet = CharSet.Unicode)]
        private static extern int WNetCancelConnection2(string nombre, int flags, bool forzar);

        public override Resultado Diagnosticar(Contexto ctx)
        {
            var c = Esc.Cfg(ctx);
            if (Compartidos.Buscar(c.Recurso) == null || !Usuarios.Estado(c.Usuario).Existe)
                return Resultado.Info("Se prueba cuando existan el recurso y el usuario.");
            if (string.IsNullOrEmpty(c.Contrasena))
                return Resultado.Info("Falta la contraseña del usuario de escaneo para la prueba.",
                        "La contraseña no se guarda en ningún lado. Escríbala (la misma que tiene la impresora) para probar la conexión de punta a punta.")
                    .ConReparacion("Escribir la contraseña y probar");

            if (!Usuarios.ValidarContrasena(c.Usuario, c.Contrasena, out int err))
                return Resultado.Falla($"La contraseña de «{c.Usuario}» no es correcta (error {err}: {new Win32Exception(err).Message}).",
                        "La impresora tiene que usar la misma contraseña. Si nadie la recuerda, se puede definir una nueva y cargarla en la impresora.")
                    .ConReparacion("Probar otra contraseña o definir una nueva");

            string ip = ctx.Equipo.IpPrincipal;
            string unc = $@"\\{ip}\{c.Recurso}";
            var nr = new NETRESOURCE { lpRemoteName = unc };
            int rc = WNetAddConnection2(nr, c.Contrasena, $@"{ctx.Equipo.Nombre}\{c.Usuario}", 4 /*TEMPORARY*/);
            if (rc == 1219)
            {
                unc = $@"\\{ctx.Equipo.Nombre}\{c.Recurso}";
                nr.lpRemoteName = unc;
                rc = WNetAddConnection2(nr, c.Contrasena, $@"{ctx.Equipo.Nombre}\{c.Usuario}", 4);
            }
            string det = $"Conexión a {unc} como {ctx.Equipo.Nombre}\\{c.Usuario}, igual que la impresora.\r\n" +
                         "Esta prueba se hace desde la propia PC: confirma recurso, usuario, contraseña y permisos. No prueba el firewall ni la compatibilidad SMB de la impresora.";
            if (rc != 0)
                return Resultado.Falla($"No se pudo conectar a {unc} (error {rc}: {new Win32Exception(rc).Message}).", det);
            try
            {
                string archivo = Path.Combine(unc, $"prueba_corrector_{DateTime.Now:HHmmss}.txt");
                File.WriteAllText(archivo, "Prueba del Corrector de Impresoras. Se puede borrar.");
                File.Delete(archivo);
            }
            catch (Exception ex)
            {
                return Resultado.Falla("Conecta, pero no puede guardar archivos: " + ex.Message, det);
            }
            finally { WNetCancelConnection2(unc, 0, true); }
            return Resultado.Ok($"Escribió y borró un archivo de prueba en {unc}.", det);
        }

        public override string Reparar(Contexto ctx, IInteraccion ui)
        {
            var c = ctx.Escaneo;
            string clave = ui.PedirTexto("Contraseña de escaneo", $"Contraseña de «{c.Usuario}» (la que tiene cargada la impresora):", "", true);
            if (clave == null) throw new OperationCanceledException();
            if (!Usuarios.ValidarContrasena(c.Usuario, clave, out _))
            {
                if (!ui.Confirmar("Contraseña incorrecta", $"Esa contraseña no corresponde a «{c.Usuario}».\r\n\r\n¿Definirla como NUEVA contraseña? Después habrá que cargarla en la libreta de direcciones de la impresora."))
                    throw new OperationCanceledException();
                Usuarios.CrearOCorregir(c.Usuario, clave);
                c.Contrasena = clave;
                return $"Contraseña de «{c.Usuario}» cambiada (cargarla en la impresora).";
            }
            c.Contrasena = clave;
            return null;
        }
    }
}
