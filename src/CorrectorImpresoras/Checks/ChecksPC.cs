using System;
using System.Linq;
using System.ServiceProcess;
using CorrectorImpresoras.Core;
using CorrectorImpresoras.Infra;

namespace CorrectorImpresoras.Checks
{
    public sealed class ServicioSpooler : Verificacion
    {
        public ServicioSpooler() : base(Etapa.EstaPC, "Servicio de cola de impresión") { }

        public override Resultado Diagnosticar(Contexto ctx)
        {
            using (var sc = ImpresionWin.Spooler())
            {
                var estado = sc.Status;
                string modo = ImpresionWin.ModoInicio("Spooler") ?? "?";
                string det = $"Servicio «Spooler»: {estado}, inicio {modo}.";
                if (estado != ServiceControllerStatus.Running)
                    return Resultado.Falla("El servicio está detenido: no se puede imprimir.", det + "\r\nSin este servicio Windows no envía nada a ninguna impresora.")
                        .ConReparacion("Iniciar el servicio y dejarlo automático");
                if (!string.Equals(modo, "Auto", StringComparison.OrdinalIgnoreCase))
                    return Resultado.Aviso("Funciona, pero no arranca solo al encender la PC.", det)
                        .ConReparacion("Poner el inicio en automático");
                return Resultado.Ok("En ejecución, inicio automático.", det);
            }
        }

        public override string Reparar(Contexto ctx, IInteraccion ui)
        {
            ImpresionWin.PonerAutomatico("Spooler");
            ImpresionWin.Iniciar("Spooler");
            return "Servicio Spooler iniciado y en inicio automático.";
        }
    }

    public sealed class ColaImpresion : Verificacion
    {
        public ColaImpresion() : base(Etapa.EstaPC, "Trabajos trabados en la cola") { }

        public override Resultado Diagnosticar(Contexto ctx)
        {
            var trabajos = ImpresionWin.Trabajos();
            var malos = trabajos.Where(t => t.ConError).ToList();
            string det = trabajos.Count == 0 ? "La cola de impresión está vacía." :
                string.Join("\r\n", trabajos.Select(t => $"• {t.Impresora}: «{t.Documento}» — {t.Estado ?? "en espera"}" +
                    (t.Enviado.HasValue ? $" (enviado {t.Enviado:dd/MM HH:mm})" : "")));
            if (malos.Count > 0)
                return Resultado.Falla($"{malos.Count} trabajo(s) trabado(s) bloquean la cola.", det +
                        "\r\n\r\nUn trabajo con error detiene todos los que vienen detrás.")
                    .ConReparacion("Vaciar la cola de impresión",
                        "Se detendrá el servicio de impresión, se borrarán TODOS los trabajos pendientes de todas las impresoras y se volverá a iniciar. Los documentos habrá que enviarlos de nuevo.");
            if (trabajos.Count > 0)
                return Resultado.Ok($"{trabajos.Count} trabajo(s) en curso, sin errores.", det);
            return Resultado.Ok("Sin trabajos pendientes.", det);
        }

        public override string Reparar(Contexto ctx, IInteraccion ui)
        {
            int n = ImpresionWin.VaciarCola();
            return $"Cola vaciada: {n} archivo(s) borrados de {ImpresionWin.CarpetaCola}; Spooler reiniciado.";
        }
    }

    public sealed class ServicioServidor : Verificacion
    {
        public ServicioServidor() : base(Etapa.EstaPC, "Servicio para compartir carpetas") { }

        public override Resultado Diagnosticar(Contexto ctx)
        {
            using (var sc = new ServiceController("LanmanServer"))
            {
                string modo = ImpresionWin.ModoInicio("LanmanServer") ?? "?";
                string det = $"Servicio «Servidor» (LanmanServer): {sc.Status}, inicio {modo}.";
                if (sc.Status != ServiceControllerStatus.Running)
                    return Resultado.Falla("Detenido: la impresora no puede dejar escaneos en esta PC.", det)
                        .ConReparacion("Iniciar el servicio Servidor");
                if (!string.Equals(modo, "Auto", StringComparison.OrdinalIgnoreCase))
                    return Resultado.Aviso("Funciona, pero no arranca solo.", det).ConReparacion("Poner el inicio en automático");
                return Resultado.Ok("En ejecución.", det);
            }
        }

        public override string Reparar(Contexto ctx, IInteraccion ui)
        {
            ImpresionWin.PonerAutomatico("LanmanServer");
            ImpresionWin.Iniciar("LanmanServer");
            return "Servicio Servidor iniciado y automático.";
        }
    }

    public sealed class Suspension : Verificacion
    {
        public Suspension() : base(Etapa.EstaPC, "Suspensión automática") { }

        public override Resultado Diagnosticar(Contexto ctx)
        {
            var min = SistemaWin.MinutosSuspensionCA();
            if (min == null) return Resultado.Info("No se pudo leer el plan de energía.");
            string det = "Plan de energía actual, enchufado a la corriente: " + (min == 0 ? "nunca se suspende." : $"se suspende tras {min} min sin uso.") +
                         "\r\nMientras la PC está suspendida, la impresora no puede dejar escaneos en su carpeta.";
            if (min > 0)
                return Resultado.Aviso($"La PC se suspende a los {min} min; el escaneo falla mientras duerme.", det)
                    .ConReparacion("No suspender con corriente");
            return Resultado.Ok("No se suspende con corriente.", det);
        }

        public override string Reparar(Contexto ctx, IInteraccion ui)
        {
            SistemaWin.DesactivarSuspensionCA();
            return "Suspensión e hibernación con corriente: nunca.";
        }
    }
}
