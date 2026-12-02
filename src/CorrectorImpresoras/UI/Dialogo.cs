using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace CorrectorImpresoras.UI
{
    /// <summary>Diálogos breves del talonario: confirmar, elegir de una lista o escribir un dato.</summary>
    public sealed class Dialogo : Form
    {
        private readonly Label _titulo = new Label();
        private readonly Label _mensaje = new Label();
        private readonly Panel _advertencia = new Panel();
        private readonly Label _advTexto = new Label();
        private ListBox _lista;
        private TextBox _texto;
        private readonly Boton _aceptar, _cancelar;
        private readonly FlowLayoutPanel _botones = new FlowLayoutPanel();

        private Dialogo(string titulo, string mensaje, string advertencia, string textoAceptar)
        {
            // Sin autoescalado: todo se mide con Px() según el DPI real.
            AutoScaleMode = AutoScaleMode.None;
            Text = titulo;
            BackColor = Tema.Papel;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Font = Tema.Texto(10f);
            ClientSize = new Size(Tema.Px(this, 560), Tema.Px(this, 200));

            _titulo.Text = titulo;
            _titulo.Font = Tema.Titulo(17f);
            _titulo.ForeColor = Tema.Rojo;
            _titulo.AutoSize = true;
            _titulo.UseMnemonic = false;

            _mensaje.Text = mensaje;
            _mensaje.ForeColor = Tema.Tinta;
            _mensaje.AutoSize = true;
            _mensaje.UseMnemonic = false;
            _mensaje.MaximumSize = new Size(512, 0);

            if (!string.IsNullOrEmpty(advertencia))
            {
                _advertencia.BackColor = Tema.Amarillo;
                _advertencia.Padding = new Padding(14, 10, 14, 10);
                _advTexto.Text = advertencia;
                _advTexto.ForeColor = Tema.Tinta;
                _advTexto.AutoSize = true;
                _advTexto.UseMnemonic = false;
                _advTexto.MaximumSize = new Size(484, 0);
                _advTexto.Location = new Point(Tema.Px(this, 14), Tema.Px(this, 10));
                _advertencia.Controls.Add(_advTexto);
                _advertencia.Paint += (s, e) =>
                {
                    using (var p = new Pen(Tema.AmarilloRegla)) e.Graphics.DrawRectangle(p, 0, 0, _advertencia.Width - 1, _advertencia.Height - 1);
                };
            }

            _aceptar = new Boton(textoAceptar, true) { DialogResult = DialogResult.OK };
            _cancelar = new Boton("Cancelar") { DialogResult = DialogResult.Cancel };
            AcceptButton = _aceptar;
            CancelButton = _cancelar;
            _botones.FlowDirection = FlowDirection.RightToLeft;
            _botones.AutoSize = true;
            _botones.BackColor = Tema.Papel;
            // De derecha a izquierda: [Aceptar] [Cancelar], como en Windows.
            _botones.Controls.Add(_cancelar);
            _botones.Controls.Add(_aceptar);
        }

        private void Componer()
        {
            Controls.Add(_titulo);
            Controls.Add(_mensaje);
            if (_advTexto.Text.Length > 0) Controls.Add(_advertencia);
            if (_lista != null) Controls.Add(_lista);
            if (_texto != null) Controls.Add(_texto);
            Controls.Add(_botones);
            _aceptar.Ajustar(); _cancelar.Ajustar();
            int s(int v) => Tema.Px(this, v);
            int x = s(24), y = s(20), ancho = ClientSize.Width - s(48);
            _titulo.Location = new Point(x, y); y += _titulo.PreferredHeight + s(8);
            _mensaje.MaximumSize = new Size(ancho, 0);
            _mensaje.Location = new Point(x, y); y += _mensaje.PreferredHeight + s(14);
            if (_advTexto.Text.Length > 0)
            {
                _advTexto.MaximumSize = new Size(ancho - s(28), 0);
                _advertencia.SetBounds(x, y, ancho, _advTexto.PreferredHeight + s(20));
                y += _advertencia.Height + s(14);
            }
            if (_lista != null)
            {
                int filas = Math.Min(Math.Max(_lista.Items.Count, 2), 8);
                _lista.SetBounds(x, y, ancho, filas * _lista.ItemHeight + s(6));
                y += _lista.Height + s(14);
            }
            if (_texto != null)
            {
                _texto.SetBounds(x, y, ancho, _texto.PreferredHeight);
                y += _texto.Height + s(14);
            }
            _botones.Location = new Point(ClientSize.Width - s(24) - _botones.PreferredSize.Width, y + s(4));
            ClientSize = new Size(ClientSize.Width, _botones.Bottom + s(18));
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Componer();
            if (_lista != null) _lista.Focus(); else if (_texto != null) _texto.Focus(); else _cancelar.Focus();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var p = new Pen(Tema.Rojo, Math.Max(1, Tema.Px(this, 2))))
                e.Graphics.DrawLine(p, 0, 0, ClientSize.Width, 0);
        }

        public static bool Confirmar(IWin32Window dueño, string titulo, string mensaje, string advertencia = null, string aceptar = "Aplicar")
        {
            using (var d = new Dialogo(titulo, mensaje, advertencia, aceptar))
                return d.ShowDialog(dueño) == DialogResult.OK;
        }

        public static int Elegir(IWin32Window dueño, string titulo, string mensaje, IList<string> opciones, int pre)
        {
            using (var d = new Dialogo(titulo, mensaje, null, "Elegir"))
            {
                d._lista = new ListBox
                {
                    Font = Tema.Texto(10f),
                    BorderStyle = BorderStyle.FixedSingle,
                    BackColor = Tema.Blanco,
                    ForeColor = Tema.Azul,
                    IntegralHeight = false,
                    HorizontalScrollbar = true,
                };
                d._lista.ItemHeight = Tema.Px(d, 24);
                d._lista.DrawMode = DrawMode.OwnerDrawFixed;
                d._lista.DrawItem += (s, e) =>
                {
                    if (e.Index < 0) return;
                    bool sel = (e.State & DrawItemState.Selected) != 0;
                    using (var b = new SolidBrush(sel ? Tema.Seleccion : Tema.Blanco)) e.Graphics.FillRectangle(b, e.Bounds);
                    if (sel) using (var p = new Pen(Tema.Azul)) e.Graphics.DrawRectangle(p, e.Bounds.X, e.Bounds.Y, e.Bounds.Width - 1, e.Bounds.Height - 1);
                    TextRenderer.DrawText(e.Graphics, d._lista.Items[e.Index].ToString(), d._lista.Font,
                        new Rectangle(e.Bounds.X + 8, e.Bounds.Y, e.Bounds.Width - 12, e.Bounds.Height), Tema.Azul,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                };
                foreach (var o in opciones) d._lista.Items.Add(o);
                if (pre >= 0 && pre < opciones.Count) d._lista.SelectedIndex = pre;
                d._aceptar.Enabled = d._lista.SelectedIndex >= 0;
                d._lista.SelectedIndexChanged += (s, e) => d._aceptar.Enabled = d._lista.SelectedIndex >= 0;
                d._lista.DoubleClick += (s, e) => { if (d._lista.SelectedIndex >= 0) { d.DialogResult = DialogResult.OK; } };
                d.ClientSize = new Size(Tema.Px(d, 680), d.ClientSize.Height);
                return d.ShowDialog(dueño) == DialogResult.OK ? d._lista.SelectedIndex : -1;
            }
        }

        public static string PedirTexto(IWin32Window dueño, string titulo, string mensaje, string valor, bool oculto)
        {
            using (var d = new Dialogo(titulo, mensaje, null, "Aceptar"))
            {
                d._texto = new TextBox
                {
                    Text = valor ?? "",
                    Font = Tema.Dato(12f),
                    ForeColor = Tema.Azul,
                    BackColor = Tema.Blanco,
                    BorderStyle = BorderStyle.FixedSingle,
                    UseSystemPasswordChar = oculto,
                };
                return d.ShowDialog(dueño) == DialogResult.OK ? d._texto.Text : null;
            }
        }
    }
}
