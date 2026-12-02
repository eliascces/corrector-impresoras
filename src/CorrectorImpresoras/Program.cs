using System;
using System.Threading;
using System.Windows.Forms;
using CorrectorImpresoras.UI;

namespace CorrectorImpresoras
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            using (var unico = new Mutex(true, "CorrectorImpresoras.Instancia", out bool primero))
            {
                if (!primero) return;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += (s, e) => Fallo(e.Exception);
                AppDomain.CurrentDomain.UnhandledException += (s, e) => Fallo(e.ExceptionObject as Exception);
                Tema.CargarFuentes();
                Application.Run(new MainForm());
            }
        }

        private static void Fallo(Exception ex)
        {
            try
            {
                Dialogo.Confirmar(null, "Error inesperado",
                    "La aplicación encontró un error, pero puede seguir usándola.\r\n\r\n" + (ex?.Message ?? "Error desconocido"), null, "Continuar");
            }
            catch { }
        }
    }
}
