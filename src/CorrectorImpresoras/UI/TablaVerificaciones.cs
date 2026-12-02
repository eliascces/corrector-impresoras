using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CorrectorImpresoras.Core;

namespace CorrectorImpresoras.UI
{
    /// <summary>
    /// Tabla de verificaciones agrupada por la ruta del trabajo (PC → Red → Impresoras → Carpeta).
    /// Estructura impresa en rojo; resultados escritos en tinta azul.
    /// </summary>
    public sealed class TablaVerificaciones : Control
    {
        private sealed class Fila
        {
            public bool EsSeccion;
            public Etapa Etapa;
            public Verificacion V;
            public int Y, Alto;
        }

        private readonly VScrollBar _scroll = new VScrollBar();
        private List<Verificacion> _items = new List<Verificacion>();
        private readonly List<Fila> _filas = new List<Fila>();
        private int _sel = -1, _hover = -1, _altoTotal;
        private Font _fRotulo, _fCodigo, _fNombre, _fResumen, _fEstado, _fNota, _fMeta, _fVacio;

        public Dictionary<Etapa, string> Metas { get; } = new Dictionary<Etapa, string>();
        public string TextoVacio { get; set; } = "";

        public event EventHandler SeleccionCambiada;
        public event EventHandler RepararSolicitado;

        public TablaVerificaciones()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = Tema.Papel;
            TabStop = true;
            _scroll.Dock = DockStyle.Right;
            _scroll.Scroll += (s, e) => Invalidate();
            _scroll.Visible = false;
            Controls.Add(_scroll);
            CrearFuentes();
        }

        private void CrearFuentes()
        {
            _fRotulo = Tema.Rotulo(10.5f);
            _fMeta = Tema.Dato(8.5f);
            _fCodigo = Tema.Dato(9f);
            _fNombre = Tema.TextoSemi(10f);
            _fResumen = Tema.Texto(9.5f);
            _fEstado = Tema.Rotulo(10.5f);
            _fNota = Tema.Texto(8.5f, FontStyle.Italic);
            _fVacio = Tema.Texto(11f);
        }

        public Verificacion Seleccionada => _sel >= 0 && _sel < _filas.Count ? _filas[_sel].V : null;

        public void Cargar(List<Verificacion> items)
        {
            var antes = Seleccionada;
            _items = items ?? new List<Verificacion>();
            Reconstruir();
            int idx = antes == null ? -1 : _filas.FindIndex(f => f.V == antes);
            _sel = idx;
            Invalidate();
            SeleccionCambiada?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Redibuja tras un cambio de estado (sin perder la selección).</summary>
        public void Refrescar()
        {
            var antes = Seleccionada;
            Reconstruir();
            if (antes != null) _sel = _filas.FindIndex(f => f.V == antes);
            Invalidate();
        }

        public void Seleccionar(Verificacion v)
        {
            int i = _filas.FindIndex(f => f.V == v);
            if (i >= 0) CambiarSeleccion(i);
        }

        private int Px(int v) => Tema.Px(this, v);

        private void Reconstruir()
        {
            _filas.Clear();
            int y = 0;
            foreach (var g in _items.Where(v => v.Ultimo == null || v.Ultimo.Estado != Estado.NoAplica).GroupBy(v => v.Etapa).OrderBy(g => g.Key))
            {
                _filas.Add(new Fila { EsSeccion = true, Etapa = g.Key, Y = y, Alto = Px(y == 0 ? 40 : 52) });
                y += _filas[_filas.Count - 1].Alto;
                foreach (var v in g)
                {
                    int alto = Px(56) + (v.Reparaciones.Count > 0 ? Px(18) : 0);
                    _filas.Add(new Fila { V = v, Etapa = g.Key, Y = y, Alto = alto });
                    y += alto;
                }
            }
            _altoTotal = y + Px(16);
            ActualizarScroll();
        }

        private void ActualizarScroll()
        {
            bool necesita = _altoTotal > Height;
            _scroll.Visible = necesita;
            if (necesita)
            {
                _scroll.Minimum = 0;
                _scroll.Maximum = _altoTotal;
                _scroll.LargeChange = Math.Max(1, Height);
                _scroll.SmallChange = Px(56);
                if (_scroll.Value > _altoTotal - Height) _scroll.Value = Math.Max(0, _altoTotal - Height);
            }
            else _scroll.Value = 0;
        }

        private int Desplaz => _scroll.Visible ? _scroll.Value : 0;
        private int Ancho => Width - (_scroll.Visible ? _scroll.Width : 0);

        protected override void OnResize(EventArgs e) { base.OnResize(e); ActualizarScroll(); }

        protected override void OnDpiChangedAfterParent(EventArgs e) { base.OnDpiChangedAfterParent(e); CrearFuentes(); Reconstruir(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            if (_filas.Count == 0)
            {
                TextRenderer.DrawText(g, TextoVacio, _fVacio, new Rectangle(Px(40), 0, Width - Px(80), Height), Tema.TintaSuave,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
                return;
            }
            int top = -Desplaz;
            int w = Ancho;
            for (int i = 0; i < _filas.Count; i++)
            {
                var f = _filas[i];
                var r = new Rectangle(0, f.Y + top, w, f.Alto);
                if (r.Bottom < 0 || r.Top > Height) continue;
                if (f.EsSeccion) PintarSeccion(g, f, r); else PintarFila(g, f, r, i);
            }
        }

        private void PintarSeccion(Graphics g, Fila f, Rectangle r)
        {
            int x = Px(16);
            int baseY = r.Bottom - Px(10) - _fRotulo.Height;
            Tema.DibujarEspaciado(g, Etapas.Nombre(f.Etapa), _fRotulo, Tema.Rojo, x, baseY, Px(1) * 1.6f);
            if (Metas.TryGetValue(f.Etapa, out var meta) && !string.IsNullOrEmpty(meta))
            {
                var tr = new Rectangle(x, baseY + Px(1), r.Width - x - Px(16), _fRotulo.Height);
                TextRenderer.DrawText(g, meta, _fMeta, tr, Tema.TintaSuave, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
            using (var p = new Pen(Tema.Rojo, Math.Max(1, Px(1))))
                g.DrawLine(p, Px(12), r.Bottom - 1, r.Right - Px(12), r.Bottom - 1);
        }

        private void PintarFila(Graphics g, Fila f, Rectangle r, int idx)
        {
            var v = f.V;
            var res = v.Ultimo;
            var estado = res?.Estado ?? Estado.Pendiente;
            bool sel = idx == _sel;
            if (sel || idx == _hover)
            {
                using (var b = new SolidBrush(sel ? Tema.Seleccion : Tema.Hover))
                    g.FillRectangle(b, new Rectangle(Px(4), r.Y, r.Width - Px(8), r.Height - 1));
            }

            int x0 = Px(16);
            int caja = Px(20);
            Tema.DibujarCasilla(g, new Rectangle(x0, r.Y + Px(18), caja, caja), estado, Tema.Escala(this));

            int xCod = x0 + caja + Px(14);
            TextRenderer.DrawText(g, v.Codigo, _fCodigo, new Point(xCod, r.Y + Px(11)), Tema.Rojo, TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

            int xTxt = xCod + Px(62);
            int anchoEstado = Px(96);
            int anchoTxt = r.Width - xTxt - anchoEstado - Px(20);
            TextRenderer.DrawText(g, v.Nombre, _fNombre, new Rectangle(xTxt, r.Y + Px(8), anchoTxt, Px(20)), Tema.Tinta,
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            string resumen = res?.Resumen ?? "…";
            TextRenderer.DrawText(g, resumen, _fResumen, new Rectangle(xTxt, r.Y + Px(29), anchoTxt, Px(20)), res == null ? Tema.TintaSuave : Tema.Azul,
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            if (v.Reparaciones.Count > 0)
            {
                TextRenderer.DrawText(g, v.Reparaciones[v.Reparaciones.Count - 1], _fNota, new Rectangle(xTxt, r.Y + Px(50), anchoTxt + anchoEstado, Px(18)), Tema.Azul,
                    TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }

            var rEstado = new Rectangle(r.Right - anchoEstado - Px(16), r.Y + Px(8), anchoEstado, Px(40));
            string txtEstado = res == null ? "" : Tema.TextoEstado(estado);
            int we = Tema.AnchoEspaciado(g, txtEstado, _fEstado, Px(1));
            Tema.DibujarEspaciado(g, txtEstado, _fEstado, Tema.ColorEstado(estado), rEstado.Right - we, rEstado.Y + Px(3), Px(1));
            if (res != null && res.Reparable && (estado == Estado.Falla || estado == Estado.Aviso))
            {
                TextRenderer.DrawText(g, "reparable", _fNota, new Rectangle(rEstado.X - Px(20), rEstado.Y + Px(25), anchoEstado + Px(20), Px(16)), Tema.TintaSuave,
                    TextFormatFlags.Right | TextFormatFlags.NoPrefix);
            }

            using (var p = new Pen(Tema.RojoRegla, Math.Max(1, Px(1))))
                g.DrawLine(p, Px(12), r.Bottom - 1, r.Right - Px(12), r.Bottom - 1);

            if (sel)
            {
                using (var p = new Pen(Focused ? Tema.Azul : Tema.Rojo, Math.Max(1.5f, Px(2) * 0.75f)))
                    g.DrawRectangle(p, new Rectangle(Px(4), r.Y, r.Width - Px(9), r.Height - 2));
            }
        }

        private int FilaEn(Point p)
        {
            int y = p.Y + Desplaz;
            for (int i = 0; i < _filas.Count; i++)
                if (y >= _filas[i].Y && y < _filas[i].Y + _filas[i].Alto) return _filas[i].EsSeccion ? -1 : i;
            return -1;
        }

        private void CambiarSeleccion(int i)
        {
            if (i < 0 || i >= _filas.Count || _filas[i].EsSeccion) return;
            _sel = i;
            AsegurarVisible(i);
            Invalidate();
            SeleccionCambiada?.Invoke(this, EventArgs.Empty);
        }

        private void AsegurarVisible(int i)
        {
            if (!_scroll.Visible) return;
            var f = _filas[i];
            int maxV = Math.Max(0, _altoTotal - Height);
            int top = f.Y;
            if (i > 0 && _filas[i - 1].EsSeccion) top = _filas[i - 1].Y;
            if (top < _scroll.Value) _scroll.Value = Math.Min(maxV, Math.Max(0, top));
            else if (f.Y + f.Alto > _scroll.Value + Height) _scroll.Value = Math.Min(maxV, f.Y + f.Alto - Height);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int i = FilaEn(e.Location);
            if (i != _hover) { _hover = i; Invalidate(); }
            Cursor = i >= 0 ? Cursors.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { _hover = -1; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            int i = FilaEn(e.Location);
            if (i >= 0) CambiarSeleccion(i);
            base.OnMouseDown(e);
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            if (FilaEn(e.Location) >= 0) RepararSolicitado?.Invoke(this, EventArgs.Empty);
            base.OnMouseDoubleClick(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (_scroll.Visible)
            {
                int maxV = Math.Max(0, _altoTotal - Height);
                _scroll.Value = Math.Max(0, Math.Min(maxV, _scroll.Value - e.Delta / 120 * Px(56) * SystemInformation.MouseWheelScrollLines / 3));
                Invalidate();
            }
            base.OnMouseWheel(e);
        }

        protected override bool IsInputKey(Keys k)
        {
            switch (k & Keys.KeyCode)
            {
                case Keys.Up: case Keys.Down: case Keys.Home: case Keys.End: case Keys.PageUp: case Keys.PageDown: return true;
            }
            return base.IsInputKey(k);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            int i = _sel;
            switch (e.KeyCode)
            {
                case Keys.Down: i = Siguiente(_sel, +1); break;
                case Keys.Up: i = Siguiente(_sel, -1); break;
                case Keys.Home: i = Siguiente(-1, +1); break;
                case Keys.End: i = Siguiente(_filas.Count, -1); break;
                case Keys.PageDown: for (int k = 0; k < 6; k++) i = Siguiente(i, +1); break;
                case Keys.PageUp: for (int k = 0; k < 6; k++) i = Siguiente(i, -1); break;
                case Keys.Enter: RepararSolicitado?.Invoke(this, EventArgs.Empty); e.Handled = true; return;
                default: base.OnKeyDown(e); return;
            }
            if (i != _sel && i >= 0) CambiarSeleccion(i);
            e.Handled = true;
        }

        private int Siguiente(int desde, int paso)
        {
            int i = desde + paso;
            while (i >= 0 && i < _filas.Count && _filas[i].EsSeccion) i += paso;
            return i >= 0 && i < _filas.Count ? i : desde;
        }

        protected override void OnGotFocus(EventArgs e)
        {
            if (_sel < 0) { int i = Siguiente(-1, +1); if (i >= 0) CambiarSeleccion(i); }
            Invalidate(); base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    }
}
