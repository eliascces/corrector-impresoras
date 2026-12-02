using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CorrectorImpresoras.Infra;

namespace CorrectorImpresoras.Core
{
    /// <summary>Todo lo que las verificaciones comparten durante una visita.</summary>
    public sealed class Contexto
    {
        public InfoEquipo Equipo { get; private set; }
        public List<ImpresoraInfo> Impresoras { get; private set; } = new List<ImpresoraInfo>();
        public ConfigEscaneo Escaneo { get; set; }
        public List<Cambio> Cambios { get; } = new List<Cambio>();
        public List<string> Bitacora { get; } = new List<string>();
        public DateTime Inicio { get; } = DateTime.Now;
        public string Folio { get; }

        public Action<string> Progreso { get; set; }

        private List<DispositivoRed> _dispositivos;
        private readonly object _candado = new object();

        public Contexto()
        {
            Folio = Folios.Siguiente();
        }

        public void Recargar()
        {
            Avisar("Leyendo los datos de esta PC…");
            Equipo = InfoEquipo.Leer();
            Avisar("Leyendo las impresoras instaladas…");
            try { Impresoras = Inventario.Impresoras(); }
            catch (Exception ex) { Log("Error leyendo impresoras: " + ex); Impresoras = new List<ImpresoraInfo>(); }
            if (Escaneo == null) Escaneo = ConfigEscaneo.Cargar();
        }

        public void Avisar(string texto) => Progreso?.Invoke(texto);

        public void Log(string texto)
        {
            lock (Bitacora) Bitacora.Add(DateTime.Now.ToString("HH:mm:ss") + "  " + texto);
        }

        public void RegistrarCambio(string codigo, string descripcion)
        {
            lock (Cambios) Cambios.Add(new Cambio { Hora = DateTime.Now, Codigo = codigo, Descripcion = descripcion });
            Log($"CAMBIO {codigo}: {descripcion}");
        }

        /// <summary>Explora la red una sola vez por visita (o de nuevo si se pide).</summary>
        public List<DispositivoRed> Dispositivos(bool forzar = false)
        {
            lock (_candado)
            {
                if (_dispositivos != null && !forzar) return _dispositivos;
                var itf = Equipo?.Principal;
                if (itf == null) return _dispositivos = new List<DispositivoRed>();
                _dispositivos = Red.Explorar(itf, Avisar);
                Log($"Exploración de red {itf.Subred}: {_dispositivos.Count} equipos ({_dispositivos.Count(d => d.PareceImpresora)} impresoras).");
                return _dispositivos;
            }
        }

        public bool RedExplorada => _dispositivos != null;
    }

    /// <summary>Folio correlativo de la orden de servicio, guardado junto al .exe (en el USB).</summary>
    public static class Folios
    {
        public static string Siguiente()
        {
            int n = 1;
            foreach (var dir in Carpetas())
            {
                try
                {
                    string f = Path.Combine(dir, "folio.txt");
                    if (File.Exists(f) && int.TryParse(File.ReadAllText(f).Trim(), out var actual)) n = actual + 1;
                    Directory.CreateDirectory(dir);
                    File.WriteAllText(f, n.ToString());
                    return n.ToString("000000");
                }
                catch { }
            }
            return DateTime.Now.ToString("yyMMddHH");
        }

        public static IEnumerable<string> Carpetas()
        {
            yield return Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
            yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "CorrectorImpresoras");
        }
    }
}
