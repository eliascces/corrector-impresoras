using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text;
using CorrectorImpresoras.Core;
using CorrectorImpresoras.UI;

namespace CorrectorImpresoras.Report
{
    /// <summary>El «original blanco» de la orden de servicio: un HTML autocontenido para entregar o imprimir.</summary>
    public static class ReporteHtml
    {
        public static string Guardar(Contexto ctx, List<Verificacion> verifs)
        {
            string html = Generar(ctx, verifs);
            string nombre = $"Orden_{ctx.Folio}_{Limpio(ctx.Equipo?.Nombre ?? "PC")}_{ctx.Inicio:yyyyMMdd-HHmm}";
            foreach (var dir in Carpetas())
            {
                try
                {
                    Directory.CreateDirectory(dir);
                    string ruta = Path.Combine(dir, nombre + ".html");
                    File.WriteAllText(ruta, html, new UTF8Encoding(true));
                    try { File.WriteAllLines(Path.Combine(dir, nombre + "_registro.txt"), ctx.Bitacora.ToArray(), new UTF8Encoding(true)); } catch { }
                    return ruta;
                }
                catch { }
            }
            throw new IOException("No se encontró una carpeta con permiso de escritura para guardar el reporte.");
        }

        private static IEnumerable<string> Carpetas()
        {
            yield return Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "Reportes");
            yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Corrector de Impresoras");
            yield return Path.Combine(Path.GetTempPath(), "Corrector de Impresoras");
        }

        private static string Limpio(string s) => new string(s.Select(c => char.IsLetterOrDigit(c) || c == '-' ? c : '_').ToArray());

        private static string H(string s) => WebUtility.HtmlEncode(s ?? "");

        private static string Fuente(string archivo)
        {
            var b = Tema.Recurso(archivo);
            return b == null ? "" : "data:font/woff2;base64," + Convert.ToBase64String(b);
        }

        private static string Marca(Estado e)
        {
            string trazo;
            switch (e)
            {
                case Estado.OK: trazo = "<path d='M4 10.5 8.4 15 16.8 4.5' stroke='#1e7b34'/>"; break;
                case Estado.Falla: trazo = "<path d='M5 5 15 15M15 5 5 15' stroke='#c8102e'/>"; break;
                case Estado.Aviso: trazo = "<path d='M10 4v7.5' stroke='#c98a00'/><circle cx='10' cy='15' r='1.3' fill='#c98a00' stroke='none'/>"; break;
                case Estado.Info: trazo = "<circle cx='10' cy='5' r='1.3' fill='#1f3a93' stroke='none'/><path d='M10 9v7' stroke='#1f3a93'/>"; break;
                default: trazo = ""; break;
            }
            return "<svg class='casilla' viewBox='0 0 20 20' aria-hidden='true'><rect x='.75' y='.75' width='18.5' height='18.5' fill='none' stroke='#c8102e' stroke-width='1.5'/>" +
                   $"<g fill='none' stroke-width='2.4' stroke-linecap='round' stroke-linejoin='round'>{trazo}</g></svg>";
        }

        private static string Generar(Contexto ctx, List<Verificacion> verifs)
        {
            var eq = ctx.Equipo;
            var visibles = verifs.Where(v => v.Ultimo != null && v.Ultimo.Estado != Estado.NoAplica).ToList();
            int fallasIni = visibles.Count(v => v.Inicial?.Estado == Estado.Falla);
            int avisosIni = visibles.Count(v => v.Inicial?.Estado == Estado.Aviso);
            int fallas = visibles.Count(v => v.Ultimo.Estado == Estado.Falla);
            int avisos = visibles.Count(v => v.Ultimo.Estado == Estado.Aviso);
            var sb = new StringBuilder();

            sb.Append(@"<!DOCTYPE html><html lang='es'><head><meta charset='utf-8'><meta name='viewport' content='width=device-width,initial-scale=1'>");
            sb.Append($"<title>Orden de servicio N.º {H(ctx.Folio)} · {H(eq?.Nombre)}</title><style>");
            sb.Append("@font-face{font-family:'Barlow Condensed';font-weight:700;src:url(" + Fuente("barlow-condensed-700-latin.woff2") + ") format('woff2')}");
            sb.Append("@font-face{font-family:'Barlow Condensed';font-weight:400;src:url(" + Fuente("barlow-condensed-400-latin.woff2") + ") format('woff2')}");
            sb.Append(@"
:root{--papel:#fbf8ef;--rojo:#c8102e;--regla:#e9a3ad;--azul:#1f3a93;--tinta:#2b2b2b;--suave:#6a5f58;--amarillo:#fff3b0;--verde:#1e7b34;--ambar:#8a5d00}
*{box-sizing:border-box}
html{background:#e9e4d6}
body{margin:0 auto;max-width:900px;background:var(--papel);color:var(--tinta);font:15px/1.5 'Segoe UI',system-ui,sans-serif;padding:40px 48px 56px}
::selection{background:var(--amarillo);color:var(--azul)}
.cab{display:flex;flex-wrap:wrap;gap:6px 24px;align-items:baseline;justify-content:space-between;border-bottom:2px solid var(--rojo);padding-bottom:10px}
h1{font:700 40px/1 'Barlow Condensed',sans-serif;color:var(--rojo);margin:0;letter-spacing:-.01em}
.folio{font:700 22px Consolas,monospace;color:var(--rojo)}
.sub{color:var(--suave);font-size:13px;margin:6px 0 0}
.rot{font:700 13px 'Barlow Condensed',sans-serif;letter-spacing:.12em;text-transform:uppercase;color:var(--rojo)}
.datos{display:grid;grid-template-columns:1.1fr 1fr 1.6fr 1fr;border-bottom:1px solid var(--rojo)}
.datos div{padding:10px 14px 10px 0}
.datos div+div{border-left:1px solid var(--regla);padding-left:14px}
.datos b{display:block;font-weight:400;color:var(--azul);font-size:15px;margin-top:2px}
h2{font:700 15px 'Barlow Condensed',sans-serif;letter-spacing:.12em;text-transform:uppercase;color:var(--rojo);margin:36px 0 8px;padding-bottom:6px;border-bottom:1px solid var(--rojo)}
.resumen{font-size:17px;color:var(--azul);margin:22px 0 0;max-width:68ch}
table{width:100%;border-collapse:collapse;font-size:14px}
th{text-align:left;font:700 12px 'Barlow Condensed',sans-serif;letter-spacing:.1em;text-transform:uppercase;color:var(--rojo);padding:6px 8px;border-bottom:1px solid var(--rojo)}
td{padding:9px 8px;border-bottom:1px solid var(--regla);vertical-align:top}
tr.sec td{font:700 13px 'Barlow Condensed',sans-serif;letter-spacing:.12em;text-transform:uppercase;color:var(--rojo);padding-top:18px;border-bottom:1px solid var(--rojo)}
.casilla{width:18px;height:18px;display:block;margin-top:2px}
.cod{font:13px Consolas,monospace;color:var(--rojo);white-space:nowrap}
.nom{font-weight:600}
.azul{color:var(--azul)}
.suave{color:var(--suave)}
.est{font:700 13px 'Barlow Condensed',sans-serif;letter-spacing:.1em;white-space:nowrap}
.OK{color:var(--verde)}.Aviso{color:var(--ambar)}.Falla{color:var(--rojo)}.Info{color:var(--azul)}
.trabajo{background:var(--amarillo);padding:14px 18px;border:1px solid #e3c96a}
.trabajo li{color:var(--azul);margin:4px 0}
.trabajo .h{font:13px Consolas,monospace;color:var(--rojo);margin-right:8px}
.dato{font:15px Consolas,monospace;color:var(--azul)}
dl.para{display:grid;grid-template-columns:220px 1fr;gap:6px 16px;margin:0}
dl.para dt{color:var(--suave);font-size:13px;padding-top:2px}
dl.para dd{margin:0}
.pend li{margin:6px 0}
.firmas{display:grid;grid-template-columns:1fr 1fr;gap:56px;margin-top:64px}
.firmas div{border-top:1px solid var(--tinta);padding-top:6px;font-size:13px;color:var(--suave)}
footer{margin-top:40px;font-size:12px;color:var(--suave);border-top:1px solid var(--regla);padding-top:8px}
@media print{html{background:none}body{padding:0;max-width:none;background:#fff}.trabajo{background:#fff8d0}h2{break-after:avoid}tr{break-inside:avoid}@page{margin:14mm}}
@media (max-width:700px){body{padding:24px 18px}h1{font-size:32px}thead{display:none}table,tbody{display:block}tr{display:grid;grid-template-columns:26px 58px 1fr auto;column-gap:8px;border-bottom:1px solid var(--regla);padding:8px 0}tr.sec{display:block;border-bottom:1px solid var(--rojo)}td{border:none;padding:0}td:nth-child(4){grid-column:2/5;grid-row:2;margin-top:4px}td:nth-child(5){grid-column:4;grid-row:1}.datos{grid-template-columns:1fr 1fr}.datos div+div{border-left:none;padding-left:0}dl.para{grid-template-columns:1fr}}
</style></head><body>");

            sb.Append($"<header class='cab'><div><h1>Orden de servicio</h1><p class='sub'>Diagnóstico y reparación de impresión y escaneo</p></div><div class='folio'>N.º {H(ctx.Folio)}</div></header>");
            sb.Append("<section class='datos'>");
            sb.Append($"<div><span class='rot'>Equipo</span><b>{H(eq?.Nombre)}</b></div>");
            sb.Append($"<div><span class='rot'>IP</span><b class='dato'>{H(eq?.IpPrincipal)}</b></div>");
            sb.Append($"<div><span class='rot'>Sistema</span><b>{H(eq?.Sistema)}</b></div>");
            sb.Append($"<div><span class='rot'>Fecha</span><b>{ctx.Inicio:dd/MM/yyyy HH:mm}</b></div>");
            sb.Append("</section>");

            string resumen = $"Se revisaron {visibles.Count} puntos de impresión y escaneo. Al llegar había {fallasIni} falla{(fallasIni == 1 ? "" : "s")} y {avisosIni} aviso{(avisosIni == 1 ? "" : "s")}; " +
                             (ctx.Cambios.Count == 0 ? "no se hicieron cambios. " : $"se hicieron {ctx.Cambios.Count} cambio{(ctx.Cambios.Count == 1 ? "" : "s")}. ") +
                             (fallas + avisos == 0 ? "Al cierre todo quedó en orden." : $"Al cierre quedan {fallas} falla{(fallas == 1 ? "" : "s")} y {avisos} aviso{(avisos == 1 ? "" : "s")}.");
            sb.Append($"<p class='resumen'>{H(resumen)}</p>");

            sb.Append("<h2>Trabajo realizado</h2>");
            if (ctx.Cambios.Count == 0) sb.Append("<p class='suave'>No se hicieron cambios en esta PC.</p>");
            else
            {
                sb.Append("<div class='trabajo'><ul style='margin:0;padding-left:18px'>");
                foreach (var c in ctx.Cambios) sb.Append($"<li><span class='h'>{c.Hora:HH:mm} {H(c.Codigo)}</span>{H(c.Descripcion)}</li>");
                sb.Append("</ul></div>");
            }

            var pend = visibles.Where(v => v.Ultimo.Estado == Estado.Falla || v.Ultimo.Estado == Estado.Aviso).ToList();
            if (pend.Count > 0)
            {
                sb.Append("<h2>Pendiente</h2><ul class='pend'>");
                foreach (var v in pend)
                    sb.Append($"<li><span class='cod'>{H(v.Codigo)}</span> <span class='nom'>{H(v.Nombre)}</span>: <span class='azul'>{H(v.Ultimo.Resumen)}</span></li>");
                sb.Append("</ul>");
            }

            if (ctx.Escaneo != null && eq != null)
            {
                var c = ctx.Escaneo;
                sb.Append("<h2>Datos para cargar en la impresora</h2><dl class='para'>");
                sb.Append($"<dt>Ruta por IP</dt><dd class='dato'>\\\\{H(eq.IpPrincipal)}\\{H(c.Recurso)}</dd>");
                sb.Append($"<dt>Ruta por nombre</dt><dd class='dato'>\\\\{H(eq.Nombre)}\\{H(c.Recurso)}</dd>");
                sb.Append($"<dt>Host / ruta de archivo</dt><dd class='dato'>{H(eq.IpPrincipal)} &nbsp;/&nbsp; {H(c.Recurso)}</dd>");
                sb.Append($"<dt>Usuario</dt><dd class='dato'>{H(eq.Nombre)}\\{H(c.Usuario)}</dd>");
                sb.Append($"<dt>Carpeta en la PC</dt><dd class='dato'>{H(c.Ruta)}</dd>");
                sb.Append("<dt>Contraseña</dt><dd class='suave'>La definida para el usuario de escaneo (no se incluye en este reporte).</dd>");
                sb.Append("</dl>");
            }

            sb.Append("<h2>Hallazgos</h2><table><thead><tr><th style='width:30px'></th><th style='width:72px'>Código</th><th>Verificación</th><th>Al llegar</th><th style='width:96px'>Al cierre</th></tr></thead><tbody>");
            foreach (var g in visibles.GroupBy(v => v.Etapa).OrderBy(g => g.Key))
            {
                sb.Append($"<tr class='sec'><td colspan='5'>{H(Etapas.Nombre(g.Key))}</td></tr>");
                foreach (var v in g)
                {
                    var ini = v.Inicial ?? v.Ultimo;
                    var fin = v.Ultimo;
                    bool cambio = ini.Estado != fin.Estado || ini.Resumen != fin.Resumen;
                    sb.Append("<tr>");
                    sb.Append($"<td>{Marca(fin.Estado)}</td>");
                    sb.Append($"<td class='cod'>{H(v.Codigo)}</td>");
                    sb.Append($"<td><span class='nom'>{H(v.Nombre)}</span>");
                    if (cambio) sb.Append($"<br><span class='azul'>{H(fin.Resumen)}</span>");
                    foreach (var rep in v.Reparaciones) sb.Append($"<br><span class='azul' style='font-style:italic;font-size:13px'>{H(rep)}</span>");
                    sb.Append("</td>");
                    sb.Append($"<td class='{(cambio ? "suave" : "azul")}'>{H(ini.Resumen)}</td>");
                    sb.Append($"<td class='est {fin.Estado}'>{H(Tema.TextoEstado(fin.Estado))}</td>");
                    sb.Append("</tr>");
                }
            }
            sb.Append("</tbody></table>");

            sb.Append("<div class='firmas'><div>Técnico</div><div>Recibido por</div></div>");
            sb.Append($"<footer>Corrector de Impresoras {H(Assembly.GetExecutingAssembly().GetName().Version.ToString(3))} · generado el {DateTime.Now:dd/MM/yyyy HH:mm} · equipo {H(eq?.Nombre)} · usuario {H(eq?.Usuario)}</footer>");
            sb.Append("</body></html>");
            return sb.ToString();
        }
    }
}
