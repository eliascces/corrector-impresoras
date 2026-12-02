using System;
using System.Collections.Generic;

namespace CorrectorImpresoras.Core
{
    public enum Estado { Pendiente, OK, Aviso, Falla, Info, NoAplica }

    /// <summary>Etapas de la ruta que recorre un trabajo: la lista se ordena así.</summary>
    public enum Etapa { EstaPC = 1, Red = 2, Impresoras = 3, Escaneo = 4 }

    public static class Etapas
    {
        public static string Nombre(Etapa e)
        {
            switch (e)
            {
                case Etapa.EstaPC: return "Esta PC";
                case Etapa.Red: return "Red";
                case Etapa.Impresoras: return "Impresoras";
                case Etapa.Escaneo: return "Carpeta de escaneo";
            }
            return e.ToString();
        }

        public static string Prefijo(Etapa e)
        {
            switch (e)
            {
                case Etapa.EstaPC: return "PC";
                case Etapa.Red: return "RED";
                case Etapa.Impresoras: return "IMP";
                case Etapa.Escaneo: return "ESC";
            }
            return "X";
        }
    }

    public sealed class Resultado
    {
        public Estado Estado { get; private set; }
        /// <summary>Una línea en lenguaje simple: lo que ve el cliente.</summary>
        public string Resumen { get; private set; }
        /// <summary>Qué se verificó y cómo; lo que lee el técnico.</summary>
        public string Detalle { get; private set; }
        public bool Reparable { get; private set; }
        /// <summary>Texto del botón de reparación ("Crear la carpeta").</summary>
        public string Accion { get; private set; }
        /// <summary>Si no es null, la reparación pide confirmación con este texto.</summary>
        public string Advertencia { get; private set; }

        private Resultado(Estado e, string resumen, string detalle)
        {
            Estado = e; Resumen = resumen ?? ""; Detalle = detalle ?? "";
        }

        public static Resultado Ok(string resumen, string detalle = null) => new Resultado(Estado.OK, resumen, detalle);
        public static Resultado Aviso(string resumen, string detalle = null) => new Resultado(Estado.Aviso, resumen, detalle);
        public static Resultado Falla(string resumen, string detalle = null) => new Resultado(Estado.Falla, resumen, detalle);
        public static Resultado Info(string resumen, string detalle = null) => new Resultado(Estado.Info, resumen, detalle);
        public static Resultado NoAplica(string resumen, string detalle = null) => new Resultado(Estado.NoAplica, resumen, detalle);

        public Resultado ConReparacion(string accion, string advertencia = null)
        {
            Reparable = true; Accion = accion; Advertencia = advertencia;
            return this;
        }
    }

    /// <summary>Una verificación: diagnostica un punto y, si puede, lo repara.</summary>
    public abstract class Verificacion
    {
        public string Codigo { get; set; }
        public Etapa Etapa { get; }
        public string Nombre { get; }

        /// <summary>Resultado del primer diagnóstico de la visita (lo "encontrado").</summary>
        public Resultado Inicial { get; set; }
        public Resultado Ultimo { get; set; }
        /// <summary>Notas de reparación en tinta azul: "Reparado 14:35 · creó puerto…".</summary>
        public List<string> Reparaciones { get; } = new List<string>();

        protected Verificacion(Etapa etapa, string nombre)
        {
            Etapa = etapa; Nombre = nombre;
        }

        public abstract Resultado Diagnosticar(Contexto ctx);

        /// <summary>Aplica la reparación. Devuelve lo que hizo (para el registro). Lanza excepción si falla.</summary>
        public virtual string Reparar(Contexto ctx, IInteraccion ui)
        {
            throw new NotSupportedException("Esta verificación no tiene reparación automática.");
        }

        public Resultado Ejecutar(Contexto ctx)
        {
            Resultado r;
            try { r = Diagnosticar(ctx); }
            catch (Exception ex)
            {
                ctx.Log($"{Codigo} error al diagnosticar: {ex}");
                r = Resultado.Info("No se pudo verificar: " + ex.Message,
                    "La comprobación falló con un error inesperado. Detalle técnico:\r\n" + ex.Message);
            }
            if (Inicial == null) Inicial = r;
            Ultimo = r;
            if (r.Estado != Estado.NoAplica) ctx.Log($"{Codigo} {Nombre}: {r.Estado} — {r.Resumen}");
            return r;
        }
    }

    /// <summary>Lo que una reparación necesita preguntarle al técnico.</summary>
    public interface IInteraccion
    {
        bool Confirmar(string titulo, string mensaje);
        /// <summary>Devuelve el índice elegido o -1 si se canceló.</summary>
        int Elegir(string titulo, string mensaje, IList<string> opciones, int preseleccion);
        /// <summary>Devuelve el texto o null si se canceló.</summary>
        string PedirTexto(string titulo, string mensaje, string valorInicial, bool oculto);
        /// <summary>Abre la configuración de la carpeta de escaneo. True si se guardó.</summary>
        bool ConfigurarEscaneo();
    }

    public sealed class Cambio
    {
        public DateTime Hora { get; set; }
        public string Codigo { get; set; }
        public string Descripcion { get; set; }
    }
}
