using System;
using System.Drawing;
using System.Windows.Forms;

namespace CorrectorImpresoras.UI
{
    /// <summary>Botón del talonario: relleno rojo (acción principal) o contorno rojo. Foco en tinta azul.</summary>
    public sealed class Boton : Button
    {
        private bool _encima, _presionado;
        public bool Principal { get; set; }

        public Boton(string texto, bool principal = false)
        {
            Text = texto;
            Principal = principal;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Font = Tema.TextoSemi(10f);
            Cursor = Cursors.Hand;
            AutoSize = false;
        }

        public void Ajustar()
        {
            using (var g = CreateGraphics())
            {
                var s = TextRenderer.MeasureText(g, Text, Font);
                Size = new Size(s.Width + Tema.Px(this, 32), Tema.Px(this, 36));
            }
        }

        protected override void OnMouseEnter(EventArgs e) { _encima = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _encima = false; _presionado = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { _presionado = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _presionado = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color fondo, texto, borde;
            if (!Enabled)
            {
                fondo = Parent?.BackColor ?? Tema.Papel; texto = Tema.RojoApagado; borde = Tema.RojoRegla;
            }
            else if (Principal)
            {
                fondo = _presionado ? Tema.RojoOscuro : _encima ? Color.FromArgb(0xB0, 0x0E, 0x29) : Tema.Rojo;
                texto = Color.White; borde = fondo;
            }
            else
            {
                fondo = _presionado ? Tema.RojoRegla : _encima ? Tema.RojoTenue : Tema.Blanco;
                texto = Tema.Rojo; borde = Tema.Rojo;
            }
            g.Clear(Parent?.BackColor ?? Tema.Papel);
            using (var b = new SolidBrush(fondo)) g.FillRectangle(b, r);
            using (var p = new Pen(borde, Math.Max(1, Tema.Px(this, 1)))) g.DrawRectangle(p, r);
            TextRenderer.DrawText(g, Text, Font, r, texto, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            if (Focused && ShowFocusCues)
            {
                int o = Tema.Px(this, 3);
                using (var p = new Pen(Principal ? Color.White : Tema.Azul, Math.Max(1.5f, Tema.Px(this, 2))))
                    g.DrawRectangle(p, new Rectangle(o, o, Width - 1 - o * 2, Height - 1 - o * 2));
            }
        }
    }
}
