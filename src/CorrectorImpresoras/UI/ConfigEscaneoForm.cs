using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using CorrectorImpresoras.Core;
using CorrectorImpresoras.Infra;

namespace CorrectorImpresoras.UI
{
    /// <summary>Datos de la carpeta de escaneo: ruta local, nombre del recurso, usuario y contraseña.</summary>
    public sealed class ConfigEscaneoForm : Form
    {
        private readonly TextBox _ruta = Campo(), _recurso = Campo(), _usuario = Campo(), _clave = Campo();
        private readonly CheckBox _mostrar = new CheckBox { Text = "Mostrar", AutoSize = true, ForeColor = Tema.Tinta };
        private readonly ListBox _existentes = new ListBox();
        private readonly Label _error = new Label { ForeColor = Tema.Rojo, AutoSize = true };
        public ConfigEscaneo Resultado { get; private set; }

        private static TextBox Campo() => new TextBox { Font = Tema.Dato(11f), ForeColor = Tema.Azul, BackColor = Tema.Blanco, BorderStyle = BorderStyle.FixedSingle };

        public ConfigEscaneoForm(ConfigEscaneo actual)
        {
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96f, 96f);
            Text = "Carpeta de escaneo";
            BackColor = Tema.Papel;
            Font = Tema.Texto(10f);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(640, 560);

            var c = actual ?? new ConfigEscaneo { Ruta = @"C:\Escaneos", Recurso = "Escaneos", Usuario = "escaner" };
            _ruta.Text = c.Ruta; _recurso.Text = c.Recurso; _usuario.Text = c.Usuario; _clave.Text = c.Contrasena ?? "";
            _clave.UseSystemPasswordChar = true;
            _mostrar.CheckedChanged += (s, e) => _clave.UseSystemPasswordChar = !_mostrar.Checked;

            int y = 20;
            var titulo = new Label { Text = "Carpeta de escaneo", Font = Tema.Titulo(17f), ForeColor = Tema.Rojo, AutoSize = true, Location = new Point(24, y) };
            Controls.Add(titulo); y += 40;
            var intro = new Label
            {
                Text = "Dónde deja la impresora los escaneos en esta PC. Elija un recurso que ya exista o escriba uno nuevo; las verificaciones crean lo que falte.",
                AutoSize = true, MaximumSize = new Size(592, 0), ForeColor = Tema.Tinta, Location = new Point(24, y)
            };
            Controls.Add(intro); y += 50;

            var existentes = Compartidos.Listar();
            if (existentes.Count > 0)
            {
                Controls.Add(Rotulo("Recursos compartidos en esta PC", 24, y)); y += 24;
                _existentes.SetBounds(24, y, 592, Math.Min(4, existentes.Count) * 22 + 6);
                _existentes.Font = Tema.Dato(10f);
                _existentes.ForeColor = Tema.Azul;
                _existentes.BackColor = Tema.Blanco;
                _existentes.BorderStyle = BorderStyle.FixedSingle;
                _existentes.IntegralHeight = false;
                foreach (var r in existentes) _existentes.Items.Add($"{r.Nombre}  →  {r.Ruta}");
                _existentes.SelectedIndexChanged += (s, e) =>
                {
                    if (_existentes.SelectedIndex < 0) return;
                    var r = existentes[_existentes.SelectedIndex];
                    _recurso.Text = r.Nombre; _ruta.Text = r.Ruta;
                };
                Controls.Add(_existentes); y += _existentes.Height + 18;
            }

            Controls.Add(Rotulo("Carpeta en esta PC", 24, y)); y += 24;
            _ruta.SetBounds(24, y, 480, 28);
            var examinar = new Boton("Examinar…") { Size = new Size(110, 34) };
            examinar.Location = new Point(616 - examinar.Width, y - 3);
            examinar.Click += (s, e) =>
            {
                using (var f = new FolderBrowserDialog { Description = "Carpeta donde la impresora deja los escaneos", SelectedPath = Directory.Exists(_ruta.Text) ? _ruta.Text : "" })
                    if (f.ShowDialog(this) == DialogResult.OK) _ruta.Text = f.SelectedPath;
            };
            Controls.Add(_ruta); Controls.Add(examinar); y += 46;

            Controls.Add(Rotulo("Nombre del recurso compartido", 24, y));
            Controls.Add(Rotulo("Usuario de escaneo", 330, y)); y += 24;
            _recurso.SetBounds(24, y, 286, 28);
            _usuario.SetBounds(330, y, 286, 28);
            Controls.Add(_recurso); Controls.Add(_usuario); y += 46;

            Controls.Add(Rotulo("Contraseña del usuario (opcional, no se guarda)", 24, y)); y += 24;
            _clave.SetBounds(24, y, 480, 28);
            _mostrar.Location = new Point(520, y + 4);
            Controls.Add(_clave); Controls.Add(_mostrar); y += 40;

            _error.Location = new Point(24, y);
            _error.MaximumSize = new Size(592, 0);
            Controls.Add(_error); y += 30;

            var guardar = new Boton("Guardar", true);
            var cancelar = new Boton("Cancelar") { DialogResult = DialogResult.Cancel };
            // Tamaños en unidades de 96 ppp: el autoescalado del formulario los ajusta al DPI real.
            guardar.Size = new Size(110, 36); cancelar.Size = new Size(110, 36);
            cancelar.Location = new Point(616 - cancelar.Width, y);
            guardar.Location = new Point(cancelar.Left - 10 - guardar.Width, y);
            guardar.Click += (s, e) => Guardar();
            Controls.Add(guardar); Controls.Add(cancelar);
            AcceptButton = guardar; CancelButton = cancelar;
            ClientSize = new Size(640, y + 56);
        }

        private Label Rotulo(string texto, int x, int y) => new Label
        {
            Text = texto.ToUpperInvariant(), Font = Tema.Rotulo(10f), ForeColor = Tema.Rojo, AutoSize = true, Location = new Point(x, y)
        };

        private void Guardar()
        {
            string ruta = _ruta.Text.Trim(), rec = _recurso.Text.Trim(), usu = _usuario.Text.Trim();
            if (!Regex.IsMatch(ruta, @"^[A-Za-z]:\\")) { _error.Text = "La carpeta debe ser una ruta local, por ejemplo C:\\Escaneos."; return; }
            if (rec.Length == 0 || Regex.IsMatch(rec, @"[\\/:*?""<>|\[\]=;,+]")) { _error.Text = "El nombre del recurso no puede estar vacío ni tener \\ / : * ? \" < > | [ ] = ; , +"; return; }
            if (usu.Length == 0 || usu.Length > 20 || Regex.IsMatch(usu, @"[\\/""\[\]:|<>+=;,?*@ ]")) { _error.Text = "Usuario inválido (máximo 20 caracteres, sin espacios ni símbolos)."; return; }
            Resultado = new ConfigEscaneo { Ruta = ruta, Recurso = rec, Usuario = usu, Contrasena = _clave.Text.Length > 0 ? _clave.Text : null };
            try { Resultado.Guardar(); } catch (Exception ex) { _error.Text = "No se pudo guardar: " + ex.Message; return; }
            DialogResult = DialogResult.OK;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var p = new Pen(Tema.Rojo, Math.Max(1, Tema.Px(this, 2)))) e.Graphics.DrawLine(p, 0, 0, ClientSize.Width, 0);
        }
    }
}
