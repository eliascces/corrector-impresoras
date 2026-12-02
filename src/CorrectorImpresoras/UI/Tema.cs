using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using CorrectorImpresoras.Core;

namespace CorrectorImpresoras.UI
{
    /// <summary>
    /// Mundo «orden de servicio autocopiativa»: papel, rojo de imprenta para lo impreso,
    /// tinta azul para lo que la app escribe, amarillo de la copia para el trabajo a realizar.
    /// </summary>
    public static class Tema
    {
        public static readonly Color Papel = Color.FromArgb(0xFB, 0xF8, 0xEF);
        public static readonly Color Blanco = Color.FromArgb(0xFF, 0xFE, 0xFA);
        public static readonly Color Rojo = Color.FromArgb(0xC8, 0x10, 0x2E);
        public static readonly Color RojoOscuro = Color.FromArgb(0xA0, 0x0C, 0x24);
        public static readonly Color RojoRegla = Color.FromArgb(0xE9, 0xA3, 0xAD);
        public static readonly Color RojoApagado = Color.FromArgb(0xB0, 0x6A, 0x74); // texto deshabilitado, ~4:1 sobre papel
        public static readonly Color RojoTenue = Color.FromArgb(0xF6, 0xDD, 0xE1);
        public static readonly Color Azul = Color.FromArgb(0x1F, 0x3A, 0x93);
        public static readonly Color Amarillo = Color.FromArgb(0xFF, 0xF3, 0xB0);
        public static readonly Color AmarilloRegla = Color.FromArgb(0xE3, 0xC9, 0x6A);
        public static readonly Color Tinta = Color.FromArgb(0x2B, 0x2B, 0x2B);
        public static readonly Color TintaSuave = Color.FromArgb(0x6A, 0x5F, 0x58);
        public static readonly Color Verde = Color.FromArgb(0x1E, 0x7B, 0x34);
        public static readonly Color Ambar = Color.FromArgb(0x8A, 0x5D, 0x00);
        public static readonly Color AmbarTrazo = Color.FromArgb(0xC9, 0x8A, 0x00);
        public static readonly Color Seleccion = Color.FromArgb(0xFF, 0xF8, 0xD8);
        public static readonly Color Hover = Color.FromArgb(0xF5, 0xEF, 0xE0);

        private static PrivateFontCollection _fuentes;
        private static FontFamily _barlow, _barlowSemi;

        [DllImport("gdi32.dll")]
        private static extern IntPtr AddFontMemResourceEx(IntPtr pbFont, uint cbFont, IntPtr pdv, ref uint pcFonts);

        public static void CargarFuentes()
        {
            _fuentes = new PrivateFontCollection();
            foreach (var nombre in new[] { "Fuentes.BarlowCondensed-Bold.ttf", "Fuentes.BarlowCondensed-SemiBold.ttf" })
            {
                try
                {
                    using (var s = typeof(Tema).Assembly.GetManifestResourceStream(nombre))
                    {
                        if (s == null) continue;
                        var datos = new byte[s.Length];
                        s.Read(datos, 0, datos.Length);
                        IntPtr p = Marshal.AllocCoTaskMem(datos.Length);
                        Marshal.Copy(datos, 0, p, datos.Length);
                        _fuentes.AddMemoryFont(p, datos.Length);
                        uint n = 0;
                        AddFontMemResourceEx(p, (uint)datos.Length, IntPtr.Zero, ref n); // para GDI (TextRenderer)
                    }
                }
                catch { }
            }
            foreach (var f in _fuentes.Families)
            {
                if (f.Name.IndexOf("SemiBold", StringComparison.OrdinalIgnoreCase) >= 0) _barlowSemi = f;
                else if (f.Name.StartsWith("Barlow", StringComparison.OrdinalIgnoreCase)) _barlow = f;
            }
        }

        /// <summary>Rótulos impresos del formulario (Barlow Condensed SemiBold).</summary>
        public static Font Rotulo(float pt)
        {
            if (_barlowSemi != null) return new Font(_barlowSemi, pt, FontStyle.Regular);
            if (_barlow != null) return new Font(_barlow, pt, FontStyle.Bold);
            return new Font("Segoe UI Semibold", pt * 0.85f);
        }

        /// <summary>Títulos impresos (Barlow Condensed Bold).</summary>
        public static Font Titulo(float pt)
        {
            if (_barlow != null) return new Font(_barlow, pt, FontStyle.Bold);
            return new Font("Segoe UI", pt * 0.85f, FontStyle.Bold);
        }

        public static Font Texto(float pt, FontStyle estilo = FontStyle.Regular) => new Font("Segoe UI", pt, estilo);
        public static Font TextoSemi(float pt) => new Font("Segoe UI Semibold", pt);
        public static Font Dato(float pt, FontStyle estilo = FontStyle.Regular) => new Font("Consolas", pt, estilo);

        public static float Escala(Control c) => c.DeviceDpi / 96f;
        public static int Px(Control c, int v) => (int)Math.Round(v * Escala(c));

        public static Color ColorEstado(Estado e)
        {
            switch (e)
            {
                case Estado.OK: return Verde;
                case Estado.Aviso: return Ambar;
                case Estado.Falla: return Rojo;
                case Estado.Info: return Azul;
                default: return TintaSuave;
            }
        }

        public static string TextoEstado(Estado e)
        {
            switch (e)
            {
                case Estado.OK: return "CORRECTO";
                case Estado.Aviso: return "AVISO";
                case Estado.Falla: return "FALLA";
                case Estado.Info: return "REVISAR";
                case Estado.NoAplica: return "NO APLICA";
                default: return "PENDIENTE";
            }
        }

        /// <summary>Texto en versalitas con espaciado (los rótulos impresos del talonario).</summary>
        public static void DibujarEspaciado(Graphics g, string texto, Font f, Color c, int x, int y, float tracking)
        {
            float cx = x;
            const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
            foreach (char ch in texto.ToUpperInvariant())
            {
                string s = ch.ToString();
                TextRenderer.DrawText(g, s, f, new Point((int)cx, y), c, flags);
                cx += (ch == ' ' ? TextRenderer.MeasureText(g, "n", f, Size.Empty, flags).Width * 0.7f : TextRenderer.MeasureText(g, s, f, Size.Empty, flags).Width) + tracking;
            }
        }

        public static int AnchoEspaciado(Graphics g, string texto, Font f, float tracking)
        {
            float w = 0;
            const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
            foreach (char ch in texto.ToUpperInvariant())
                w += (ch == ' ' ? TextRenderer.MeasureText(g, "n", f, Size.Empty, flags).Width * 0.7f : TextRenderer.MeasureText(g, ch.ToString(), f, Size.Empty, flags).Width) + tracking;
            return (int)Math.Ceiling(w);
        }

        /// <summary>Casilla impresa en rojo con la marca del técnico (✓ ! ✗) trazada en vectores.</summary>
        public static void DibujarCasilla(Graphics g, Rectangle r, Estado e, float esc)
        {
            var modo = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var borde = new Pen(Rojo, Math.Max(1f, 1.5f * esc)))
                g.DrawRectangle(borde, r);
            float w = Math.Max(1.6f, 2.4f * esc);
            float x = r.X, y = r.Y, s = r.Width;
            switch (e)
            {
                case Estado.OK:
                    using (var p = Pluma(Verde, w))
                        g.DrawLines(p, new[] { new PointF(x + s * .2f, y + s * .52f), new PointF(x + s * .42f, y + s * .74f), new PointF(x + s * .84f, y + s * .22f) });
                    break;
                case Estado.Falla:
                    using (var p = Pluma(Rojo, w))
                    {
                        g.DrawLine(p, x + s * .24f, y + s * .24f, x + s * .76f, y + s * .76f);
                        g.DrawLine(p, x + s * .76f, y + s * .24f, x + s * .24f, y + s * .76f);
                    }
                    break;
                case Estado.Aviso:
                    using (var p = Pluma(AmbarTrazo, w))
                        g.DrawLine(p, x + s * .5f, y + s * .2f, x + s * .5f, y + s * .58f);
                    using (var b = new SolidBrush(AmbarTrazo))
                        g.FillEllipse(b, x + s * .5f - w * .7f, y + s * .74f - w * .7f, w * 1.4f, w * 1.4f);
                    break;
                case Estado.Info:
                    using (var b = new SolidBrush(Azul))
                    {
                        g.FillEllipse(b, x + s * .5f - w * .7f, y + s * .24f - w * .7f, w * 1.4f, w * 1.4f);
                    }
                    using (var p = Pluma(Azul, w))
                        g.DrawLine(p, x + s * .5f, y + s * .44f, x + s * .5f, y + s * .8f);
                    break;
                case Estado.Pendiente:
                    using (var b = new SolidBrush(RojoRegla))
                        g.FillEllipse(b, x + s * .5f - w * .6f, y + s * .5f - w * .6f, w * 1.2f, w * 1.2f);
                    break;
            }
            g.SmoothingMode = modo;
        }

        private static Pen Pluma(Color c, float w) => new Pen(c, w) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };

        public static byte[] Recurso(string nombre)
        {
            using (var s = typeof(Tema).Assembly.GetManifestResourceStream("Fuentes." + nombre))
            {
                if (s == null) return null;
                var ms = new MemoryStream();
                s.CopyTo(ms);
                return ms.ToArray();
            }
        }
    }
}
