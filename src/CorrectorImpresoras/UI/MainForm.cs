using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using CorrectorImpresoras.Checks;
using CorrectorImpresoras.Core;
using CorrectorImpresoras.Report;

namespace CorrectorImpresoras.UI
{
    /// <summary>La orden de servicio: encabezado con folio, tabla de hallazgos y panel «Trabajo a realizar».</summary>
    public sealed class MainForm : Form, IInteraccion
    {
        private readonly Contexto _ctx = new Contexto();
        private List<Verificacion> _verifs = new List<Verificacion>();
        private bool _ocupado;

        private readonly Panel _barra = new Panel();
        private readonly Panel _datos = new Panel();
        private readonly Panel _estado = new Panel();
        private readonly Panel _trabajo = new Panel();
        private readonly TablaVerificaciones _tabla = new TablaVerificaciones();
        private readonly Boton _bDiagnosticar = new Boton("Diagnosticar", true);
        private readonly Boton _bRepararTodo = new Boton("Reparar todo");
        private readonly Boton _bCarpeta = new Boton("Carpeta de escaneo");
        private readonly Boton _bReporte = new Boton("Reporte de la visita");

        // Panel de trabajo
        private readonly Label _tCodigo = new Label();
        private readonly Label _tTitulo = new Label();
        private readonly Label _tResumen = new Label();
        private readonly TextBox _tDetalle = new TextBox();
        private readonly Boton _bReparar = new Boton("Reparar", true);
        private readonly Label _tNotas = new Label();
        private readonly Panel _tDatos = new Panel();
        private readonly List<(string Rotulo, string Valor)> _datosImpresora = new List<(string, string)>();
        private readonly List<Boton> _copiar = new List<Boton>();

        private string _textoEstado = "Preparando…";
        private Font _fTitulo, _fFolio, _fRotulo, _fValor, _fEstado, _fRotuloPanel, _fDato, _fDatoFranja;

        public MainForm()
        {
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96f, 96f);
            Text = "Corrector de Impresoras";
            BackColor = Tema.Papel;
            Font = Tema.Texto(10f);
            MinimumSize = new Size(1100, 680);
            Size = new Size(1360, 860);
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            CrearFuentes();

            // Barra superior
            _barra.Dock = DockStyle.Top;
            _barra.Height = 68;
            _barra.BackColor = Tema.Blanco;
            _barra.Paint += PintarBarra;
            _barra.Resize += (s, e) => UbicarBotones();
            foreach (var b in new[] { _bDiagnosticar, _bRepararTodo, _bCarpeta, _bReporte }) _barra.Controls.Add(b);
            _bDiagnosticar.Click += async (s, e) => await Diagnosticar();
            _bRepararTodo.Click += async (s, e) => await RepararTodo();
            _bCarpeta.Click += async (s, e) => { if (ConfigurarEscaneo()) await Diagnosticar(); };
            _bReporte.Click += (s, e) => GenerarReporte();

            // Datos del equipo
            _datos.Dock = DockStyle.Top;
            _datos.Height = 54;
            _datos.BackColor = Tema.Papel;
            _datos.Paint += PintarDatos;

            // Barra de estado
            _estado.Dock = DockStyle.Bottom;
            _estado.Height = 30;
            _estado.BackColor = Tema.Blanco;
            _estado.Paint += PintarEstado;

            // Panel de trabajo (copia amarilla)
            _trabajo.Dock = DockStyle.Right;
            _trabajo.Width = 450;
            _trabajo.BackColor = Tema.Amarillo;
            _trabajo.Paint += PintarTrabajo;
            _trabajo.Resize += (s, e) => ComponerTrabajo();
            ConstruirPanelTrabajo();

            _tabla.Dock = DockStyle.Fill;
            _tabla.TextoVacio = "Leyendo esta PC, la red y las impresoras…";
            _tabla.SeleccionCambiada += (s, e) => MostrarSeleccion();
            _tabla.RepararSolicitado += async (s, e) => await RepararSeleccionada();

            Controls.Add(_tabla);
            Controls.Add(_trabajo);
            Controls.Add(_estado);
            Controls.Add(_datos);
            Controls.Add(_barra);

            _ctx.Progreso = t => Ui(() => { _textoEstado = t; _estado.Invalidate(); });
        }

        private void CrearFuentes()
        {
            _fTitulo = Tema.Titulo(22f);
            _fFolio = Tema.Dato(15f, FontStyle.Bold);
            _fRotulo = Tema.Rotulo(9.5f);
            _fValor = Tema.Texto(11f);
            _fEstado = Tema.Texto(9f);
            _fRotuloPanel = Tema.Rotulo(10.5f);
            _fDato = Tema.Dato(10.5f);
            _fDatoFranja = Tema.Dato(11.5f);
        }

        private int Px(int v) => Tema.Px(this, v);

        protected override async void OnShown(EventArgs e)
        {
            base.OnShown(e);
            await Diagnosticar();
            // Para capturas de revisión: --seleccionar=RED-03
            var arg = Environment.GetCommandLineArgs().FirstOrDefault(a => a.StartsWith("--seleccionar="));
            var v = arg == null ? null : _verifs.FirstOrDefault(x => x.Codigo == arg.Substring(14));
            if (v != null) { _tabla.Focus(); _tabla.Seleccionar(v); }
            if (Environment.GetCommandLineArgs().Contains("--reporte"))
            {
                try { Estado("Reporte guardado en " + ReporteHtml.Guardar(_ctx, _verifs)); } catch (Exception ex) { Estado(ex.Message); }
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.F5 && !_ocupado) { e.Handled = true; _ = Diagnosticar(); }
            base.OnKeyDown(e);
        }

        // ---------- Pintado del formulario impreso ----------

        private void PintarBarra(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            TextRenderer.DrawText(g, "Orden de servicio", _fTitulo, new Point(Px(22), (_barra.Height - _fTitulo.Height) / 2), Tema.Rojo, TextFormatFlags.NoPadding);
            string folio = "N.º " + _ctx.Folio;
            var tf = TextRenderer.MeasureText(g, folio, _fFolio);
            TextRenderer.DrawText(g, folio, _fFolio, new Point(_barra.Width - tf.Width - Px(18), (_barra.Height - tf.Height) / 2), Tema.Rojo);
            using (var p = new Pen(Tema.Rojo, Px(2)))
                g.DrawLine(p, 0, _barra.Height - Px(1), _barra.Width, _barra.Height - Px(1));
        }

        private void UbicarBotones()
        {
            int x;
            using (var g = _barra.CreateGraphics()) x = Px(22) + TextRenderer.MeasureText(g, "Orden de servicio", _fTitulo).Width + Px(24);
            foreach (var b in new[] { _bDiagnosticar, _bRepararTodo, _bCarpeta })
            {
                b.Ajustar();
                b.Location = new Point(x, (_barra.Height - b.Height) / 2);
                x += b.Width + Px(10);
            }
            _bReporte.Ajustar();
            int folioAncho;
            using (var g = _barra.CreateGraphics()) folioAncho = TextRenderer.MeasureText(g, "N.º " + _ctx.Folio, _fFolio).Width;
            _bReporte.Location = new Point(Math.Max(x + Px(10), _barra.Width - folioAncho - Px(36) - _bReporte.Width), (_barra.Height - _bReporte.Height) / 2);
        }

        private void PintarDatos(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            var eq = _ctx.Equipo;
            var campos = new[]
            {
                ("Equipo", eq?.Nombre ?? "…"),
                ("IP", eq == null ? "…" : eq.IpPrincipal + (eq.Principal?.Dhcp == true ? " (DHCP)" : "")),
                ("Sistema", eq?.Sistema ?? "…"),
                ("Fecha", _ctx.Inicio.ToString("dd/MM/yyyy HH:mm")),
            };
            float[] proporciones = { 0.24f, 0.22f, 0.34f, 0.20f };
            int x = 0;
            for (int i = 0; i < campos.Length; i++)
            {
                int w = (int)(_datos.Width * proporciones[i]);
                Tema.DibujarEspaciado(g, campos[i].Item1, _fRotulo, Tema.Rojo, x + Px(22), Px(6), Px(1) * 1.4f);
                TextRenderer.DrawText(g, campos[i].Item2, i == 1 ? _fDatoFranja : _fValor, new Rectangle(x + Px(22), Px(23), w - Px(30), Px(24)), Tema.Azul,
                    TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                if (i > 0) using (var p = new Pen(Tema.RojoRegla)) g.DrawLine(p, x, Px(8), x, _datos.Height - Px(8));
                x += w;
            }
            using (var p = new Pen(Tema.Rojo, Px(1))) g.DrawLine(p, 0, _datos.Height - 1, _datos.Width, _datos.Height - 1);
        }

        private void PintarEstado(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            using (var p = new Pen(Tema.Rojo, Px(1))) g.DrawLine(p, 0, 0, _estado.Width, 0);
            var r = new Rectangle(Px(22), 0, _estado.Width - Px(44), _estado.Height);
            string der = $"Cambios realizados: {_ctx.Cambios.Count}" + (_ctx.Equipo != null && !_ctx.Equipo.EsAdmin ? "   ·   SIN PERMISOS DE ADMINISTRADOR" : "");
            int anchoDer = TextRenderer.MeasureText(g, der, _fEstado).Width;
            TextRenderer.DrawText(g, der, _fEstado, r, _ctx.Equipo != null && !_ctx.Equipo.EsAdmin ? Tema.Rojo : Tema.Azul, TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPrefix);
            // Conteo vivo: lo primero que se lee son las fallas y avisos.
            int xc = r.X;
            if (_verifs.Count > 0)
            {
                var partes = new[]
                {
                    (Plural(_verifs.Count(v => v.Ultimo?.Estado == Core.Estado.Falla), "falla", "fallas"), Tema.Rojo),
                    (Plural(_verifs.Count(v => v.Ultimo?.Estado == Core.Estado.Aviso), "aviso", "avisos"), Tema.Ambar),
                    (Plural(_verifs.Count(v => v.Ultimo?.Estado == Core.Estado.OK), "correcto", "correctos"), Tema.Verde),
                };
                using (var negrita = Tema.TextoSemi(9f))
                {
                    foreach (var (texto, color) in partes)
                    {
                        TextRenderer.DrawText(g, texto, negrita, new Point(xc, (r.Height - negrita.Height) / 2), color, TextFormatFlags.NoPrefix);
                        xc += TextRenderer.MeasureText(g, texto, negrita).Width + Px(6);
                    }
                }
                using (var p = new Pen(Tema.RojoRegla)) g.DrawLine(p, xc + Px(6), Px(8), xc + Px(6), r.Height - Px(8));
                xc += Px(18);
            }
            var izq = new Rectangle(xc, r.Y, Math.Max(0, r.Right - anchoDer - Px(28) - xc), r.Height);
            TextRenderer.DrawText(g, _textoEstado, _fEstado, izq, Tema.Tinta, TextFormatFlags.VerticalCenter | TextFormatFlags.PathEllipsis | TextFormatFlags.NoPrefix);
        }

        // ---------- Panel «Trabajo a realizar» ----------

        private void ConstruirPanelTrabajo()
        {
            _tCodigo.Font = Tema.Dato(12f);
            _tCodigo.ForeColor = Tema.Rojo;
            _tCodigo.AutoSize = true;
            _tCodigo.BackColor = Tema.Amarillo;
            _tCodigo.UseMnemonic = false;

            _tTitulo.Font = Tema.TextoSemi(13f);
            _tTitulo.ForeColor = Tema.Tinta;
            _tTitulo.AutoSize = true;
            _tTitulo.UseMnemonic = false;
            _tTitulo.BackColor = Tema.Amarillo;

            _tResumen.Font = Tema.Texto(10.5f);
            _tResumen.ForeColor = Tema.Azul;
            _tResumen.AutoSize = true;
            _tResumen.UseMnemonic = false;
            _tResumen.BackColor = Tema.Amarillo;

            _tDetalle.Multiline = true;
            _tDetalle.ReadOnly = true;
            _tDetalle.BorderStyle = BorderStyle.None;
            _tDetalle.BackColor = Tema.Amarillo;
            _tDetalle.ForeColor = Tema.Tinta;
            _tDetalle.Font = Tema.Texto(9.5f);
            _tDetalle.ScrollBars = ScrollBars.Vertical;
            _tDetalle.TabStop = false;

            _bReparar.Click += async (s, e) => await RepararSeleccionada();

            _tNotas.Font = Tema.Texto(9.5f, FontStyle.Italic);
            _tNotas.ForeColor = Tema.Azul;
            _tNotas.AutoSize = true;
            _tNotas.BackColor = Tema.Amarillo;
            _tNotas.UseMnemonic = false;

            _tDatos.BackColor = Tema.Amarillo;
            _tDatos.Paint += PintarDatosImpresora;

            _trabajo.Controls.AddRange(new Control[] { _tCodigo, _tTitulo, _tResumen, _tDetalle, _bReparar, _tNotas, _tDatos });
        }

        private int _finContenido;

        private void PintarTrabajo(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            using (var p = new Pen(Tema.Rojo, Px(1))) g.DrawLine(p, 0, 0, 0, _trabajo.Height);
            Tema.DibujarEspaciado(g, "Trabajo a realizar", _fRotuloPanel, Tema.Rojo, Px(24), Px(16), Px(1) * 1.6f);
            using (var p = new Pen(Tema.Rojo, Px(1)))
                g.DrawLine(p, Px(20), Px(42), _trabajo.Width - Px(20), Px(42));
            // Renglones de la copia amarilla: el espacio libre queda pautado para lo que se escriba a mano.
            using (var p = new Pen(Tema.AmarilloRegla, Px(1)))
            {
                int paso = Px(30);
                for (int ry = _finContenido + paso; ry < _tDatos.Top - Px(18); ry += paso)
                    g.DrawLine(p, Px(24), ry, _trabajo.Width - Px(24), ry);
                g.DrawLine(p, Px(20), _tDatos.Top - Px(8), _trabajo.Width - Px(20), _tDatos.Top - Px(8));
            }
        }

        private void ComponerTrabajo()
        {
            int x = Px(24), ancho = _trabajo.Width - Px(48);
            int y = Px(60);
            int xt = x;
            _tCodigo.Visible = _tCodigo.Text.Length > 0;
            if (_tCodigo.Visible) { _tCodigo.Location = new Point(x, y + Px(3)); xt = x + _tCodigo.PreferredWidth + Px(6); }
            _tTitulo.MaximumSize = new Size(ancho - (xt - x), 0);
            _tTitulo.Location = new Point(xt, y); y += _tTitulo.PreferredHeight + Px(6);
            _tResumen.MaximumSize = new Size(ancho, 0);
            _tResumen.Location = new Point(x, y); y += _tResumen.PreferredHeight + Px(12);

            int altoDatos = Px(30) + _datosImpresora.Count * Px(46) + Px(10);
            _tDatos.SetBounds(0, _trabajo.Height - altoDatos - Px(8), _trabajo.Width, altoDatos);
            ColocarBotonesCopiar();

            int abajo = _tDatos.Top - Px(30);
            int altoBoton = _bReparar.Visible ? _bReparar.Height + Px(14) : 0;
            int altoNotas = _tNotas.Visible ? _tNotas.PreferredHeight + Px(10) : 0;
            int disponible = Math.Max(Px(40), abajo - y - altoBoton - altoNotas);
            int necesario = _tDetalle.Text.Length == 0 ? 0 :
                TextRenderer.MeasureText(_tDetalle.Text, _tDetalle.Font, new Size(ancho - Px(22), int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl).Height + Px(8);
            _tDetalle.Visible = necesario > 0;
            _tDetalle.ScrollBars = necesario > disponible ? ScrollBars.Vertical : ScrollBars.None;
            int altoDetalle = Math.Min(necesario, disponible);
            _tDetalle.SetBounds(x, y, ancho, altoDetalle); y += altoDetalle + (necesario > 0 ? Px(14) : 0);
            if (_bReparar.Visible)
            {
                _bReparar.Ajustar();
                _bReparar.Width = Math.Min(Math.Max(_bReparar.Width, Px(200)), ancho);
                _bReparar.Location = new Point(x, y); y += _bReparar.Height + Px(10);
            }
            _tNotas.MaximumSize = new Size(ancho, 0);
            _tNotas.Location = new Point(x, y);
            _finContenido = _tNotas.Visible ? _tNotas.Bottom : y - Px(10);
            _trabajo.Invalidate();
        }

        private void PintarDatosImpresora(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            Tema.DibujarEspaciado(g, "Datos para cargar en la impresora", _fRotuloPanel, Tema.Rojo, Px(24), Px(2), Px(1) * 1.6f);
            int y = Px(30);
            foreach (var (rot, val) in _datosImpresora)
            {
                TextRenderer.DrawText(g, rot, Tema.Texto(8.5f), new Point(Px(24), y), Tema.TintaSuave, TextFormatFlags.NoPrefix);
                if (val == SinConfigurar)
                {
                    TextRenderer.DrawText(g, "Sin configurar todavía.", Tema.Texto(10f), new Rectangle(Px(24), y + Px(17), _tDatos.Width - Px(150), Px(22)), Tema.TintaSuave, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                    y += Px(46); continue;
                }
                TextRenderer.DrawText(g, val, _fDato, new Rectangle(Px(24), y + Px(17), _tDatos.Width - Px(120), Px(22)), Tema.Azul,
                    TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                y += Px(46);
            }
        }

        private void ActualizarDatosImpresora()
        {
            _datosImpresora.Clear();
            var c = _ctx.Escaneo;
            var eq = _ctx.Equipo;
            if (c != null && eq != null)
            {
                _datosImpresora.Add(("Ruta (por IP)", $@"\\{eq.IpPrincipal}\{c.Recurso}"));
                _datosImpresora.Add(("Ruta (por nombre)", $@"\\{eq.Nombre}\{c.Recurso}"));
                _datosImpresora.Add(("Host · Carpeta (bizhub: «Dirección del host» y «Ruta de archivo»)", $"{eq.IpPrincipal}  ·  {c.Recurso}"));
                _datosImpresora.Add(("Usuario", $@"{eq.Nombre}\{c.Usuario}"));
            }
            else
            {
                _datosImpresora.Add(("Carpeta de escaneo", SinConfigurar));
            }
            foreach (var b in _copiar) { _tDatos.Controls.Remove(b); b.Dispose(); }
            _copiar.Clear();
            foreach (var (rot, val) in _datosImpresora)
            {
                if (val == SinConfigurar)
                {
                    var bc = new Boton("Configurar") { Font = Tema.Texto(8.5f) };
                    bc.Click += async (s, e) => { if (!_ocupado && ConfigurarEscaneo()) await Diagnosticar(); };
                    _copiar.Add(bc); _tDatos.Controls.Add(bc);
                    continue;
                }
                var b = new Boton("Copiar") { Font = Tema.Texto(8.5f), TabStop = true };
                string copia = val.Contains("  ·  ") ? val.Replace("  ·  ", " ") : val;
                b.Click += (s, e) =>
                {
                    try { Clipboard.SetText(copia); Estado($"Copiado: {copia}"); } catch { }
                };
                _copiar.Add(b);
                _tDatos.Controls.Add(b);
            }
            ComponerTrabajo();
            _tDatos.Invalidate();
        }

        private const string SinConfigurar = "(sin configurar)";

        private void ColocarBotonesCopiar()
        {
            int y = Px(30);
            foreach (var b in _copiar)
            {
                b.Size = new Size(b.Text == "Configurar" ? Px(96) : Px(66), Px(26));
                b.Location = new Point(_tDatos.Width - Px(24) - b.Width, y + Px(12));
                y += Px(46);
            }
        }

        private void MostrarSeleccion()
        {
            var v = _tabla.Seleccionada;
            if (v == null)
            {
                int fallas = _verifs.Count(x => x.Ultimo?.Estado == Core.Estado.Falla);
                int avisos = _verifs.Count(x => x.Ultimo?.Estado == Core.Estado.Aviso);
                int reparables = Reparables().Count;
                _tCodigo.Text = "";
                _tTitulo.Text = _verifs.Count == 0 ? "Diagnóstico en curso" :
                    fallas + avisos == 0 ? "Todo en orden" : $"{Plural(fallas, "falla", "fallas")} · {Plural(avisos, "aviso", "avisos")}";
                _tResumen.Text = _verifs.Count == 0 ? "Revisando esta PC, la red, las impresoras y la carpeta de escaneo." :
                    reparables > 0 ? $"{Plural(reparables, "punto se puede reparar", "puntos se pueden reparar")} desde aquí. Seleccione una fila para ver el detalle, o use «Reparar todo»." :
                    fallas + avisos > 0 ? "Seleccione una fila para ver qué revisar." : "No se encontraron problemas en esta PC.";
                _tDetalle.Text = "";
                _bReparar.Visible = false;
                _tNotas.Visible = false;
            }
            else
            {
                var r = v.Ultimo;
                _tCodigo.Text = v.Codigo;
                _tTitulo.Text = v.Nombre;
                _tResumen.Text = r?.Resumen ?? "Sin diagnosticar todavía.";
                _tDetalle.Text = (r?.Detalle ?? "").Replace("\r\n", "\n").Replace("\n", "\r\n");
                _bReparar.Visible = r != null && r.Reparable;
                _bReparar.Text = r?.Accion ?? "Reparar";
                _bReparar.Enabled = !_ocupado && EsAdmin;
                _tNotas.Visible = v.Reparaciones.Count > 0;
                _tNotas.Text = string.Join("\n", v.Reparaciones);
                if (!EsAdmin && _bReparar.Visible) { _tNotas.Visible = true; _tNotas.Text = "Para reparar, abra la app como administrador (clic derecho > Ejecutar como administrador)."; }
            }
            ComponerTrabajo();
        }

        private bool EsAdmin => _ctx.Equipo == null || _ctx.Equipo.EsAdmin;

        private string Conteo(Etapa etapa)
        {
            var l = _verifs.Where(v => v.Etapa == etapa && v.Ultimo != null && v.Ultimo.Estado != Core.Estado.NoAplica).ToList();
            if (l.Count == 0) return "";
            int f = l.Count(v => v.Ultimo.Estado == Core.Estado.Falla), a = l.Count(v => v.Ultimo.Estado == Core.Estado.Aviso), ok = l.Count(v => v.Ultimo.Estado == Core.Estado.OK);
            var partes = new List<string>();
            if (f > 0) partes.Add(Plural(f, "falla", "fallas"));
            if (a > 0) partes.Add(Plural(a, "aviso", "avisos"));
            if (ok > 0) partes.Add(Plural(ok, "correcto", "correctos"));
            return string.Join(" · ", partes);
        }

        private static string Plural(int n, string uno, string varios) => n == 1 ? "1 " + uno : n + " " + varios;

        // ---------- Acciones ----------

        private List<Verificacion> Reparables() => _verifs.Where(v => v.Ultimo != null && v.Ultimo.Reparable &&
            (v.Ultimo.Estado == Core.Estado.Falla || v.Ultimo.Estado == Core.Estado.Aviso)).ToList();

        private void Ocupado(bool si)
        {
            _ocupado = si;
            UseWaitCursor = si;
            foreach (var b in new[] { _bDiagnosticar, _bRepararTodo, _bCarpeta, _bReporte, _bReparar }) b.Enabled = !si;
            if (!si) _bReparar.Enabled = EsAdmin;
            if (!si) ActualizarBotones();
        }

        private void ActualizarBotones()
        {
            int n = Reparables().Count;
            _bRepararTodo.Text = n > 0 ? $"Reparar todo ({n})" : "Reparar todo";
            _bRepararTodo.Enabled = n > 0 && !_ocupado && EsAdmin;
            UbicarBotones();
            _barra.Invalidate();
        }

        private void Estado(string t) { _textoEstado = t; _estado.Invalidate(); }

        private void ActualizarMetas()
        {
            var eq = _ctx.Equipo;
            _tabla.Metas[Etapa.EstaPC] = Conteo(Etapa.EstaPC);
            _tabla.Metas[Etapa.Red] = eq?.Principal == null ? "sin red" : $"{eq.Principal.Subred} · puerta {eq.Principal.Puerta?.ToString() ?? "—"}";
            int fisicas = _ctx.Impresoras.Count(i => i.Tipo != TipoPuerto.Virtual);
            _tabla.Metas[Etapa.Impresoras] = $"{fisicas} instalada{(fisicas == 1 ? "" : "s")}";
            _tabla.Metas[Etapa.Escaneo] = _ctx.Escaneo == null ? "sin configurar" : $"{_ctx.Escaneo.Ruta} → «{_ctx.Escaneo.Recurso}»";
        }

        private async Task Diagnosticar()
        {
            if (_ocupado) return;
            Ocupado(true);
            try
            {
                await Task.Run(() => _ctx.Recargar());
                _verifs = Fabrica.Crear(_ctx);
                ActualizarMetas();
                _datos.Invalidate();
                ActualizarDatosImpresora();
                // Conserva lo encontrado al inicio de la visita (para el reporte).
                foreach (var v in _verifs)
                {
                    var previa = _historial.FirstOrDefault(h => h.Clave == Clave(v));
                    if (previa != null) { v.Inicial = previa.Inicial; v.Reparaciones.AddRange(previa.Reparaciones); }
                }
                _tabla.Cargar(_verifs);
                MostrarSeleccion();
                int i = 0;
                foreach (var v in _verifs)
                {
                    i++;
                    Estado($"Verificando {i} de {_verifs.Count}: {v.Nombre}…");
                    await Task.Run(() => v.Ejecutar(_ctx));
                    _tabla.Refrescar();
                }
                Recordar();
                int f = _verifs.Count(x => x.Ultimo.Estado == Core.Estado.Falla), a = _verifs.Count(x => x.Ultimo.Estado == Core.Estado.Aviso);
                Estado($"Diagnóstico {DateTime.Now:HH:mm} · {_verifs.Count(x => x.Ultimo.Estado != Core.Estado.NoAplica)} verificaciones revisadas");
                ActualizarMetas();
                _tabla.TextoVacio = "No hay nada que verificar.";
            }
            catch (Exception ex)
            {
                _ctx.Log("Error en diagnóstico: " + ex);
                Estado("Error durante el diagnóstico: " + ex.Message);
            }
            finally
            {
                Ocupado(false);
                _tabla.Refrescar();
                MostrarSeleccion();
            }
        }

        private async Task RepararSeleccionada()
        {
            var v = _tabla.Seleccionada;
            if (v?.Ultimo == null || !v.Ultimo.Reparable || _ocupado) return;
            Ocupado(true);
            try { await Reparar(v); }
            finally { Ocupado(false); _tabla.Refrescar(); MostrarSeleccion(); }
        }

        private async Task<bool> Reparar(Verificacion v)
        {
            var r = v.Ultimo;
            if (r.Advertencia != null && !Confirmar(r.Accion, r.Advertencia)) return false;
            Estado($"Reparando {v.Codigo}: {r.Accion}…");
            _tabla.Seleccionar(v);
            try
            {
                string hecho = await Task.Run(() => v.Reparar(_ctx, this));
                if (!string.IsNullOrEmpty(hecho))
                {
                    _ctx.RegistrarCambio(v.Codigo, hecho);
                    v.Reparaciones.Add($"Reparado {DateTime.Now:HH:mm} · {hecho}");
                }
                bool cambiaInventario = v is ConexionImpresora || v is EscaneoSinConfigurar || v is CarpetaFueraDeOneDrive || v is RecursoCompartido;
                await Task.Run(() => v.Ejecutar(_ctx));
                Recordar();
                Estado(string.IsNullOrEmpty(hecho) ? $"{v.Codigo}: listo." : $"{v.Codigo}: {hecho}");
                if (cambiaInventario) { Ocupado(false); await Diagnosticar(); Ocupado(true); }
                else await RevisarDependientes(v);
                return true;
            }
            catch (OperationCanceledException)
            {
                Estado($"{v.Codigo}: cancelado.");
                return false;
            }
            catch (Exception ex)
            {
                _ctx.Log($"Error reparando {v.Codigo}: {ex}");
                Estado($"{v.Codigo}: no se pudo reparar.");
                Dialogo.Confirmar(this, "No se pudo reparar", $"{v.Codigo} · {v.Nombre}\r\n\r\n{ex.Message}", null, "Entendido");
                return false;
            }
        }

        /// <summary>Tras reparar algo de la carpeta, vuelve a verificar lo que depende de ello.</summary>
        private async Task RevisarDependientes(Verificacion v)
        {
            var mismas = _verifs.Where(x => x != v && x.Etapa == v.Etapa).ToList();
            foreach (var x in mismas) await Task.Run(() => x.Ejecutar(_ctx));
            Recordar();
            _tabla.Refrescar();
        }

        private async Task RepararTodo()
        {
            var lista = Reparables();
            if (lista.Count == 0 || _ocupado) return;
            if (!Dialogo.Confirmar(this, "Reparar todo",
                    $"Se aplicarán {lista.Count} reparaciones en orden:\r\n\r\n" + string.Join("\r\n", lista.Select(v => $"{v.Codigo}  {v.Ultimo.Accion}")) +
                    "\r\n\r\nLas que tienen riesgo se confirman una por una.", null, "Reparar"))
                return;
            Ocupado(true);
            int ok = 0, intentos = 0;
            var intentadas = new HashSet<string>();
            try
            {
                while (true)
                {
                    var v = Reparables().FirstOrDefault(x => !intentadas.Contains(Clave(x)));
                    if (v == null) break;
                    intentadas.Add(Clave(v));
                    intentos++;
                    if (await Reparar(v)) ok++;
                    _tabla.Refrescar();
                }
            }
            finally
            {
                Ocupado(false);
            }
            await Diagnosticar();
            Estado($"Reparar todo: {ok} de {intentos} aplicadas. " + _textoEstado);
        }

        private void GenerarReporte()
        {
            try
            {
                string ruta = ReporteHtml.Guardar(_ctx, _verifs);
                Estado("Reporte guardado en " + ruta);
                System.Diagnostics.Process.Start(ruta);
            }
            catch (Exception ex)
            {
                Dialogo.Confirmar(this, "No se pudo crear el reporte", ex.Message, null, "Entendido");
            }
        }

        // ---------- Historial de la visita (sobrevive a cada nuevo diagnóstico) ----------

        private sealed class Huella { public string Clave; public Resultado Inicial; public List<string> Reparaciones = new List<string>(); }
        private readonly List<Huella> _historial = new List<Huella>();
        private static string Clave(Verificacion v) => v.GetType().Name + "|" + v.Nombre;

        private void Recordar()
        {
            foreach (var v in _verifs)
            {
                var h = _historial.FirstOrDefault(x => x.Clave == Clave(v));
                if (h == null) _historial.Add(h = new Huella { Clave = Clave(v), Inicial = v.Inicial });
                h.Reparaciones = v.Reparaciones.ToList();
            }
            ActualizarMetas();
            _estado.Invalidate();
        }

        // ---------- IInteraccion (las reparaciones corren en otro hilo) ----------

        private T Ui<T>(Func<T> f) => InvokeRequired ? (T)Invoke(f) : f();
        private void Ui(Action a) { if (IsDisposed) return; if (InvokeRequired) BeginInvoke(a); else a(); }

        public bool Confirmar(string titulo, string mensaje) => Ui(() => Dialogo.Confirmar(this, titulo, mensaje, null));
        public int Elegir(string titulo, string mensaje, IList<string> opciones, int pre) => Ui(() => Dialogo.Elegir(this, titulo, mensaje, opciones, pre));
        public string PedirTexto(string titulo, string mensaje, string valor, bool oculto) => Ui(() => Dialogo.PedirTexto(this, titulo, mensaje, valor, oculto));

        public bool ConfigurarEscaneo()
        {
            return Ui(() =>
            {
                using (var f = new ConfigEscaneoForm(_ctx.Escaneo))
                {
                    if (f.ShowDialog(this) != DialogResult.OK) return false;
                    _ctx.Escaneo = f.Resultado;
                    _ctx.Log($"Carpeta de escaneo configurada: {f.Resultado.Ruta} → {f.Resultado.Recurso} ({f.Resultado.Usuario})");
                    ActualizarMetas();
                    ActualizarDatosImpresora();
                    return true;
                }
            });
        }
    }
}
