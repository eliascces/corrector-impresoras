using System.Linq;
using CorrectorImpresoras.Core;
using CorrectorImpresoras.Infra;

namespace CorrectorImpresoras.Checks
{
    public sealed class ConexionRed : Verificacion
    {
        public ConexionRed() : base(Etapa.Red, "Conexión a la red") { }

        public override Resultado Diagnosticar(Contexto ctx)
        {
            var itfs = ctx.Equipo.Interfaces;
            if (itfs.Count == 0)
                return Resultado.Falla("Esta PC no tiene una red activa.", "No hay ningún adaptador con dirección IPv4 válida. Revise el cable o el Wi-Fi.");
            var p = itfs[0];
            string det = string.Join("\r\n", itfs.Select(i => $"• {i.Nombre} ({i.Descripcion}): {i.Ip}/{i.Prefijo}" +
                (i.Puerta != null ? $", puerta {i.Puerta}" : ", sin puerta de enlace") + (i.Dhcp ? ", DHCP" : ", IP fija")));
            if (p.Puerta == null)
                return Resultado.Aviso($"Conectada a {p.Subred}, sin puerta de enlace.", det);
            bool gw = Red.Ping(p.Puerta.ToString(), 1000);
            if (!gw) det += $"\r\nLa puerta de enlace {p.Puerta} no responde al ping (algunos routers lo bloquean).";
            return Resultado.Ok($"{p.Nombre}: {p.Ip} en la red {p.Subred}.", det);
        }
    }

    public sealed class PerfilDeRed : Verificacion
    {
        public PerfilDeRed() : base(Etapa.Red, "Perfil de red") { }

        public override Resultado Diagnosticar(Contexto ctx)
        {
            var perfiles = SistemaWin.PerfilesConectados();
            if (perfiles.Count == 0) return Resultado.Info("No hay redes conectadas.");
            string det = string.Join("\r\n", perfiles.Select(p => $"• «{p.Nombre}»: {p.CategoriaTexto}"));
            var publicas = perfiles.Where(p => p.Categoria == 0).ToList();
            if (publicas.Count > 0)
                return Resultado.Aviso($"«{publicas[0].Nombre}» está como Pública: bloquea las carpetas compartidas.",
                        det + "\r\n\r\nEn una red Pública, Windows no deja que la impresora entre a la carpeta de escaneo.")
                    .ConReparacion("Cambiar la red a Privada");
            return Resultado.Ok("Red " + string.Join(", ", perfiles.Select(p => p.CategoriaTexto).Distinct()) + ".", det);
        }

        public override string Reparar(Contexto ctx, IInteraccion ui)
        {
            SistemaWin.PonerRedesPrivadas();
            return "Redes conectadas cambiadas de Pública a Privada.";
        }
    }

    public sealed class FirewallCompartir : Verificacion
    {
        public FirewallCompartir() : base(Etapa.Red, "Firewall: compartir archivos") { }

        public override Resultado Diagnosticar(Contexto ctx)
        {
            bool permitido = SistemaWin.CompartirPermitidoEnFirewall(out bool activo);
            string det = "Firewall de Windows " + (activo ? "activo" : "desactivado") + ". Grupo de reglas «Compartir archivos e impresoras»: " +
                         (permitido ? "habilitado." : "deshabilitado.") +
                         "\r\nNota: un antivirus con firewall propio (ESET, Kaspersky, Norton…) puede bloquear el puerto 445 aunque aquí figure permitido.";
            if (!activo) return Resultado.Ok("El firewall de Windows está desactivado.", det);
            if (!permitido)
                return Resultado.Falla("El firewall bloquea el acceso a las carpetas compartidas (puerto 445).", det)
                    .ConReparacion("Permitir «Compartir archivos e impresoras»");
            return Resultado.Ok("Permite compartir archivos e impresoras.", det);
        }

        public override string Reparar(Contexto ctx, IInteraccion ui)
        {
            SistemaWin.PermitirCompartirEnFirewall();
            return "Firewall: habilitado el grupo «Compartir archivos e impresoras» (perfil actual, privado y dominio).";
        }
    }

    public sealed class IpDeEstaPc : Verificacion
    {
        public IpDeEstaPc() : base(Etapa.Red, "Dirección IP de esta PC") { }

        public override Resultado Diagnosticar(Contexto ctx)
        {
            var p = ctx.Equipo.Principal;
            if (p == null) return Resultado.NoAplica("Sin red.");
            string det = $"IP {p.Ip} ({(p.Dhcp ? "asignada por DHCP" : "fija")}), nombre de equipo {ctx.Equipo.Nombre}.\r\n" +
                         "La impresora guarda esta dirección en su libreta para escanear a carpeta.";
            if (p.Dhcp)
                return Resultado.Aviso($"La IP {p.Ip} es dinámica: si cambia, el escaneo deja de llegar.",
                    det + "\r\n\r\nRecomendación: reservar esta IP en el router (MAC " + p.Mac + ") o usar el nombre del equipo en la impresora.");
            return Resultado.Ok($"IP fija {p.Ip}.", det);
        }
    }
}
