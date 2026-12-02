using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace CorrectorImpresoras.Infra
{
    public sealed class SalidaProceso
    {
        public int Codigo;
        public string Salida;
        public string Error;
        public bool Ok => Codigo == 0;
        public string Todo => (Salida + "\n" + Error).Trim();
    }

    /// <summary>Ejecuta herramientas de Windows (net, powercfg, powershell…) sin ventana.</summary>
    public static class Proc
    {
        public static SalidaProceso Ejecutar(string exe, string argumentos, int timeoutMs = 60000)
        {
            var psi = new ProcessStartInfo(exe, argumentos)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.GetEncoding(OemCodePage()),
                StandardErrorEncoding = Encoding.GetEncoding(OemCodePage()),
            };
            using (var p = new Process { StartInfo = psi })
            {
                var sb = new StringBuilder();
                var se = new StringBuilder();
                p.OutputDataReceived += (s, e) => { if (e.Data != null) lock (sb) sb.AppendLine(e.Data); };
                p.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (se) se.AppendLine(e.Data); };
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                if (!p.WaitForExit(timeoutMs))
                {
                    try { p.Kill(); } catch { }
                    return new SalidaProceso { Codigo = -1, Salida = sb.ToString(), Error = "Tiempo de espera agotado ejecutando " + exe };
                }
                p.WaitForExit();
                return new SalidaProceso { Codigo = p.ExitCode, Salida = sb.ToString(), Error = se.ToString() };
            }
        }

        public static string Sistema(string exe) => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), exe);

        /// <summary>PowerShell 2+ (Windows 7 trae 2.0). El script se pasa codificado para evitar problemas de comillas.</summary>
        public static SalidaProceso PowerShell(string script, int timeoutMs = 90000)
        {
            string ps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"WindowsPowerShell\v1.0\powershell.exe");
            string b64 = Convert.ToBase64String(Encoding.Unicode.GetBytes("$ProgressPreference='SilentlyContinue';" + script));
            var r = Ejecutar(ps, "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + b64, timeoutMs);
            return r;
        }

        private static int OemCodePage()
        {
            try { return System.Globalization.CultureInfo.CurrentCulture.TextInfo.OEMCodePage; }
            catch { return 850; }
        }
    }
}
