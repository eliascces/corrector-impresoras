using System.Collections.Generic;
using System.Linq;
using CorrectorImpresoras.Core;

namespace CorrectorImpresoras.Checks
{
    /// <summary>Arma la lista de verificaciones según lo que tiene esta PC, en el orden de la ruta del trabajo.</summary>
    public static class Fabrica
    {
        public static List<Verificacion> Crear(Contexto ctx)
        {
            var l = new List<Verificacion>
            {
                new ServicioSpooler(),
                new ColaImpresion(),
                new ServicioServidor(),
                new Suspension(),

                new ConexionRed(),
                new PerfilDeRed(),
                new FirewallCompartir(),
                new IpDeEstaPc(),
            };

            foreach (var imp in ctx.Impresoras.Where(i => i.Tipo != TipoPuerto.Virtual)
                                               .OrderByDescending(i => i.Predeterminada).ThenBy(i => i.Nombre))
            {
                if (imp.Tipo == TipoPuerto.Conexion)
                {
                    l.Add(new ServidorDeImpresora(imp));
                    l.Add(new EstadoCola(imp));
                    continue;
                }
                l.Add(new ConexionImpresora(imp));
                l.Add(new EstadoCola(imp));
                if (imp.Tipo == TipoPuerto.TcpIp) l.Add(new SnmpDelPuerto(imp));
                if (imp.EsRed) l.Add(new EstadoEquipo(imp));
                if (imp.Marca == Marca.KonicaMinolta) l.Add(new CuentaKonica(imp));
            }
            if (!ctx.Impresoras.Any(i => i.Tipo != TipoPuerto.Virtual)) l.Add(new SinImpresoras());
            if (ctx.Impresoras.Any(i => i.Tipo == TipoPuerto.Conexion)) l.Add(new AjustesRpcCliente());
            if (ctx.Impresoras.Any(i => i.Compartida && i.Tipo != TipoPuerto.Conexion)) l.Add(new AjustesRpcServidor());

            if (ctx.Escaneo == null)
                l.Add(new EscaneoSinConfigurar());
            else
            {
                l.Add(new CarpetaExiste());
                l.Add(new CarpetaFueraDeOneDrive());
                l.Add(new UsuarioEscaneo());
                l.Add(new RecursoCompartido());
                l.Add(new PermisoRecurso());
                l.Add(new PermisoCarpeta());
                l.Add(new FirmaSmb());
                l.Add(new NivelNtlm());
                l.Add(new ProtocoloSmb1());
                l.Add(new PruebaEscritura());
            }
            l.Add(new EpsonScan2());

            // Códigos de catálogo por etapa: PC-01, RED-02, IMP-07…
            foreach (var g in l.GroupBy(v => v.Etapa))
            {
                int n = 1;
                foreach (var v in g) v.Codigo = $"{Etapas.Prefijo(g.Key)}-{n++:00}";
            }
            return l.OrderBy(v => v.Etapa).ToList();
        }
    }
}
