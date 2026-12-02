using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using CorrectorImpresoras.Core;
using CorrectorImpresoras.Infra;

namespace CorrectorImpresoras.Checks
{
    /// <summary>Busca en la red la impresora física que corresponde a una impresora instalada.</summary>
    public static class Buscador
    {
        public sealed class Candidato
        {
            public DispositivoRed Dispositivo;
            public int Puntos;
            public string Motivo;
        }

        public static List<Candidato> Candidatos(Contexto ctx, ImpresoraInfo imp)
        {
            var id = Identidades.De(imp.Nombre);
            var modelos = Marcas.Modelos(imp.Driver + " " + imp.Nombre);
            var lista = new List<Candidato>();
            foreach (var d in ctx.Dispositivos().Where(x => x.PareceImpresora))
            {
                int pts = 0; var motivo = new List<string>();
                if (id != null && !string.IsNullOrEmpty(id.Serie) && string.Equals(id.Serie, d.Serie, StringComparison.OrdinalIgnoreCase)) { pts += 100; motivo.Add("misma serie"); }
                if (id != null && !string.IsNullOrEmpty(id.Mac) && string.Equals(id.Mac, d.Mac, StringComparison.OrdinalIgnoreCase)) { pts += 90; motivo.Add("misma MAC"); }
                var md = Marcas.Modelos(d.Descripcion);
                if (modelos.Overlaps(md)) { pts += 50; motivo.Add("mismo modelo"); }
                if (imp.Marca != Marca.Otra && Marcas.Detectar(d.Descripcion) == imp.Marca) { pts += 20; motivo.Add("misma marca"); }
                if (pts == 0 && d.Puerto9100) pts = 1;
                lista.Add(new Candidato { Dispositivo = d, Puntos = pts, Motivo = string.Join(", ", motivo) });
            }
            return lista.OrderByDescending(c => c.Puntos).ThenBy(c => Red.IpOrdenable(c.Dispositivo.Ip)).ToList();
        }

        /// <summary>Pregunta al técnico cuál es la impresora, crea el puerto TCP/IP y lo asigna.</summary>
        public static string ReasignarPorRed(Contexto ctx, IInteraccion ui, ImpresoraInfo imp)
        {
            ctx.Avisar("Buscando impresoras en la red…");
            var cands = Candidatos(ctx, imp);
            var opciones = cands.Select(c => c.Dispositivo + (c.Motivo.Length > 0 ? "   ★ " + c.Motivo : "")).ToList();
            opciones.Add("Escribir la IP a mano…");
            string subred = ctx.Equipo.Principal?.Subred ?? "la red";
            string msg = cands.Count == 0
                ? $"No se encontró ninguna impresora en {subred}. Verifique que esté encendida y en la misma red, o escriba su IP (en la impresora: Menú > Información del equipo / Configuración de red)."
                : $"Impresoras encontradas en {subred}. Elija la que corresponde a «{imp.NombreCorto}»:";
            int sel = ui.Elegir("¿Cuál es la impresora?", msg, opciones, cands.Count > 0 && cands[0].Puntos >= 20 ? 0 : -1);
            if (sel < 0) throw new OperationCanceledException();
            string ip;
            DispositivoRed disp = null;
            if (sel == opciones.Count - 1)
            {
                ip = ui.PedirTexto("IP de la impresora", "Escriba la dirección IP que muestra la impresora:", "", false);
                if (ip == null) throw new OperationCanceledException();
                ip = ip.Trim();
                if (!Red.EsIpv4(ip)) throw new Exception($"«{ip}» no es una dirección IPv4 válida.");
                if (!Red.PuertoAbierto(ip, 9100, 1500) && !Red.Ping(ip, 1500))
                    if (!ui.Confirmar("La IP no responde", $"{ip} no responde ahora. ¿Asignarla igual?")) throw new OperationCanceledException();
            }
            else
            {
                disp = cands[sel].Dispositivo;
                ip = disp.Ip;
            }
            string anterior = imp.Puerto;
            string puerto = ImpresionWin.CrearPuertoTcp(ip);
            ImpresionWin.AsignarPuerto(imp.Nombre, puerto);
            if (disp != null) Identidades.Guardar(imp.Nombre, disp);
            imp.Puerto = puerto; imp.Host = ip; imp.Tipo = TipoPuerto.TcpIp; imp.SnmpHabilitado = false; imp.NumeroPuerto = 9100;
            return $"«{imp.NombreCorto}»: puerto {anterior} → {puerto} ({ip}).";
        }
    }

    public sealed class SinImpresoras : Verificacion
    {
        public SinImpresoras() : base(Etapa.Impresoras, "Impresoras instaladas") { }

        public override Resultado Diagnosticar(Contexto ctx)
        {
            var virtuales = ctx.Impresoras.Where(i => i.Tipo == TipoPuerto.Virtual).Select(i => "• " + i.Nombre).ToList();
            return Resultado.Info("No hay ninguna impresora física instalada en esta PC.",
                "Solo hay impresoras virtuales (PDF, XPS, OneNote, fax):\r\n" + (virtuales.Count > 0 ? string.Join("\r\n", virtuales) : "(ninguna)") +
                "\r\n\r\nInstale el driver de la impresora con un puerto TCP/IP estándar y vuelva a diagnosticar.");
        }
    }

    public sealed class ConexionImpresora : Verificacion
    {
        private readonly ImpresoraInfo _imp;
        public ConexionImpresora(ImpresoraInfo imp) : base(Etapa.Impresoras, imp.NombreCorto + " · conexión") { _imp = imp; }

        public override Resultado Diagnosticar(Contexto ctx)
        {
            var i = _imp;
            string driver = $"Driver: {i.Driver}\r\nPuerto: {i.Puerto}";
            switch (i.Tipo)
            {
                case TipoPuerto.Local:
                    return Resultado.Ok("Conectada por USB / puerto local.", driver);
                case TipoPuerto.Wsd:
                    return Resultado.Aviso("Usa un puerto WSD, que suele perder la conexión.",
                            driver + "\r\n\r\nLos puertos WSD dependen del descubrimiento automático y fallan cuando la impresora cambia de IP o la red es Pública. Un puerto TCP/IP estándar es estable.")
                        .ConReparacion("Cambiar a puerto TCP/IP estándar");
                case TipoPuerto.Propietario when i.Host == null:
                    return Resultado.Info("Usa un puerto propio del fabricante; no se puede probar.", driver)
                        .ConReparacion("Cambiar a puerto TCP/IP estándar");
            }

            string ip = Red.Resolver(i.Host);
            if (ip == null)
                return Resultado.Falla($"El nombre «{i.Host}» ya no existe en la red.", driver + $"\r\nNo se pudo resolver «{i.Host}» a una IP.")
                    .ConReparacion("Buscar la impresora en la red");

            int puerto = i.Protocolo == 2 ? 515 : i.NumeroPuerto;
            bool abierto = Red.PuertoAbierto(ip, puerto, 1500) || Red.PuertoAbierto(ip, 9100, 800);
            bool ping = abierto || Red.Ping(ip, 1200);
            if (!abierto && !ping)
            {
                var id = Identidades.De(i.Nombre);
                return Resultado.Falla($"{ip} no responde: la impresora cambió de IP o está apagada.",
                        driver + $"\r\nSin respuesta en {ip} (puerto {puerto} ni ping)." +
                        (id != null ? $"\r\nÚltima identidad conocida: {id.Modelo} serie {id.Serie}, MAC {id.Mac}." : ""))
                    .ConReparacion("Buscar la impresora en la red");
            }
            if (!abierto)
                return Resultado.Aviso($"{ip} responde al ping, pero no al puerto de impresión {puerto}.",
                        driver + "\r\nPuede ser otro equipo con esa IP, o la impresora tiene deshabilitado RAW/LPR.")
                    .ConReparacion("Buscar la impresora en la red");

            // Identidad por SNMP: ¿es la impresora correcta?
            var d = Red.Sondear(ip, i.SnmpComunidad ?? "public");
            if (d != null && d.Snmp)
            {
                var marcaDisp = Marcas.Detectar(d.Descripcion);
                string det = driver + $"\r\nResponde en {ip}: {d.Descripcion}" + (d.Serie != null ? $", serie {d.Serie}" : "") + (d.Mac != null ? $", MAC {d.Mac}" : "");
                if (i.Marca != Marca.Otra && marcaDisp != Marca.Otra && marcaDisp != i.Marca)
                    return Resultado.Aviso($"En {ip} responde una {Marcas.Nombre(marcaDisp)}, no la {Marcas.Nombre(i.Marca)} instalada.",
                            det + "\r\nLa IP probablemente fue reasignada a otro equipo.")
                        .ConReparacion("Buscar la impresora correcta en la red");
                var prev = Identidades.De(i.Nombre);
                if (prev != null && !string.IsNullOrEmpty(prev.Serie) && !string.IsNullOrEmpty(d.Serie) && !string.Equals(prev.Serie, d.Serie, StringComparison.OrdinalIgnoreCase))
                    return Resultado.Aviso($"En {ip} hay otra impresora (serie {d.Serie}, antes {prev.Serie}).", det)
                        .ConReparacion("Buscar la impresora correcta en la red");
                Identidades.Guardar(i.Nombre, d);
                return Resultado.Ok($"Responde en {ip} · {Acortar(d.Descripcion)}.", det);
            }
            return Resultado.Ok($"Responde en {ip} (puerto {puerto}).", driver);
        }

        public override string Reparar(Contexto ctx, IInteraccion ui) => Buscador.ReasignarPorRed(ctx, ui, _imp);

        internal static string Acortar(string s) => s == null ? "" : s.Length > 48 ? s.Substring(0, 46) + "…" : s;
    }

    public sealed class EstadoCola : Verificacion
    {
        private readonly ImpresoraInfo _imp;
        public EstadoCola(ImpresoraInfo imp) : base(Etapa.Impresoras, imp.NombreCorto + " · pausa / sin conexión") { _imp = imp; }

        public override Resultado Diagnosticar(Contexto ctx)
        {
            var mo = ImpresionWin.Impresora(_imp.Nombre);
            bool offline = Wmi.Bool(mo, "WorkOffline");
            bool pausada = (Wmi.Num(mo, "PrinterState") & 1) != 0 || Wmi.Num(mo, "PrinterStatus") == 8;
            string det = $"Usar sin conexión: {(offline ? "sí" : "no")}. En pausa: {(pausada ? "sí" : "no")}.";
            if (offline || pausada)
                return Resultado.Falla(pausada ? "La impresora está en pausa: los trabajos se acumulan." : "Marcada «Usar impresora sin conexión».", det)
                    .ConReparacion("Reanudar la impresora");
            return Resultado.Ok("Activa.", det);
        }

        public override string Reparar(Contexto ctx, IInteraccion ui)
        {
            ImpresionWin.Reanudar(_imp.Nombre);
            return $"«{_imp.NombreCorto}» reanudada y en línea.";
        }
    }

    public sealed class SnmpDelPuerto : Verificacion
    {
        private readonly ImpresoraInfo _imp;
        public SnmpDelPuerto(ImpresoraInfo imp) : base(Etapa.Impresoras, imp.NombreCorto + " · SNMP del puerto") { _imp = imp; }

        public override Resultado Diagnosticar(Contexto ctx)
        {
            if (!_imp.SnmpHabilitado) return Resultado.Ok("Estado SNMP desactivado en el puerto.", "Windows no consulta el estado por SNMP, así que no puede marcarla como «sin conexión» por error.");
            string ip = Red.Resolver(_imp.Host);
            if (ip == null) return Resultado.NoAplica("Sin IP.");
            var r = Snmp.Get(ip, new[] { Snmp.SysDescr }, _imp.SnmpComunidad ?? "public", 1000, 1);
            string det = $"El puerto {_imp.Puerto} consulta el estado por SNMP con la comunidad «{_imp.SnmpComunidad}».";
            if (r == null || r.Count == 0)
                return Resultado.Aviso("Windows puede mostrarla «sin conexión» aunque imprima.",
                        det + "\r\nLa impresora no responde a esa consulta SNMP, y Windows interpreta eso como desconectada.")
                    .ConReparacion("Desactivar el estado SNMP del puerto");
            return Resultado.Ok("SNMP responde correctamente.", det);
        }

        public override string Reparar(Contexto ctx, IInteraccion ui)
        {
            ImpresionWin.DesactivarSnmp(_imp.Puerto);
            _imp.SnmpHabilitado = false;
            return $"Estado SNMP desactivado en el puerto {_imp.Puerto}.";
        }
    }

    /// <summary>Consumibles, contador y alertas leídos por SNMP (Printer-MIB estándar).</summary>
    public sealed class EstadoEquipo : Verificacion
    {
        private readonly ImpresoraInfo _imp;
        public EstadoEquipo(ImpresoraInfo imp) : base(Etapa.Impresoras, imp.NombreCorto + " · estado del equipo") { _imp = imp; }

        public override Resultado Diagnosticar(Contexto ctx)
        {
            string ip = Red.Resolver(_imp.Host ?? "");
            if (ip == null) return Resultado.NoAplica("Sin IP.");
            string com = _imp.SnmpComunidad ?? "public";
            var desc = Snmp.Caminar(ip, Snmp.SuministroDesc, com, 24);
            if (desc.Count == 0 && Snmp.Get(ip, new[] { Snmp.SysDescr }, com, 800, 0) == null)
                return Resultado.Info("No responde a SNMP: no se pueden leer tóner ni alertas.", $"Consulta SNMP (comunidad «{com}») a {ip} sin respuesta. Puede estar desactivado en la impresora.");

            var max = Snmp.Caminar(ip, Snmp.SuministroMax, com, 24).ToDictionary(k => Sufijo(k.Key), v => v.Value.Entero ?? 0);
            var niv = Snmp.Caminar(ip, Snmp.SuministroNivel, com, 24).ToDictionary(k => Sufijo(k.Key), v => v.Value.Entero ?? 0);
            var sb = new StringBuilder();
            var bajos = new List<string>();
            foreach (var kv in desc)
            {
                string idx = Sufijo(kv.Key);
                string nombre = kv.Value.Texto;
                long m = max.TryGetValue(idx, out var mm) ? mm : 0;
                long n = niv.TryGetValue(idx, out var nn) ? nn : -2;
                string nivel;
                if (n == -3) nivel = "quedan restos";
                else if (n < 0 || m <= 0) nivel = "nivel desconocido";
                else
                {
                    int pct = (int)Math.Round(n * 100.0 / m);
                    nivel = pct + " %";
                    if (pct <= 10) bajos.Add($"{nombre} {pct} %");
                }
                sb.AppendLine($"• {nombre}: {nivel}");
            }

            var alertas = Snmp.Caminar(ip, Snmp.AlertaDesc, com, 20).Select(a => a.Value.Texto).Where(a => a.Length > 0).Distinct().ToList();
            string contador = Red.Uno(ip, Snmp.PrtContador, com);
            var pantalla = Snmp.Caminar(ip, Snmp.Pantalla, com, 4).Select(a => a.Value.Texto).Where(a => a.Length > 0).ToList();

            if (contador != null) sb.AppendLine($"Contador total: {contador} páginas");
            if (pantalla.Count > 0) sb.AppendLine("Pantalla: " + string.Join(" / ", pantalla));
            if (alertas.Count > 0) sb.AppendLine("Alertas: " + string.Join("; ", alertas));
            if (_imp.Marca == Marca.Epson)
                sb.AppendLine("Si la impresora pide «servicio» por almohadillas de tinta, requiere mantenimiento del servicio técnico (no se resetea desde aquí).");

            ctx.Log($"Estado SNMP {_imp.Nombre}: {sb.ToString().Replace("\r\n", " | ")}");
            if (bajos.Count > 0)
                return Resultado.Aviso("Consumible bajo: " + string.Join(", ", bajos) + ".", sb.ToString().TrimEnd());
            if (alertas.Count > 0)
                return Resultado.Aviso("Alerta en la impresora: " + ConexionImpresora.Acortar(alertas[0]), sb.ToString().TrimEnd());
            string resumen = desc.Count > 0 ? "Consumibles en orden" : "Sin alertas";
            if (contador != null) resumen += $" · contador {contador}";
            return Resultado.Ok(resumen + ".", sb.ToString().TrimEnd());
        }

        private static string Sufijo(string oid) => oid.Substring(oid.LastIndexOf('.') + 1);
    }

    public sealed class CuentaKonica : Verificacion
    {
        private readonly ImpresoraInfo _imp;
        public CuentaKonica(ImpresoraInfo imp) : base(Etapa.Impresoras, imp.NombreCorto + " · seguimiento de cuenta") { _imp = imp; }

        public override Resultado Diagnosticar(Contexto ctx)
        {
            return Resultado.Info("Si la bizhub pide código de departamento, el driver debe tenerlo.",
                    "Cuando la bizhub tiene activo «Seguimiento de cuenta» (Account Track) o autenticación de usuario, descarta en silencio los trabajos que llegan sin código.\r\n\r\n" +
                    "Revisar en las preferencias del driver: pestaña Básico / Configuración > «Seguimiento de cuenta» o «Autenticación»: nombre de departamento y contraseña.\r\n" +
                    "En la impresora: Utilidad > Configuración de administrador > Autenticación de usuario/Seguimiento de cuenta.\r\n\r\n" +
                    "La configuración del driver no se puede leer de forma fiable desde aquí; por eso queda como verificación manual.")
                .ConReparacion("Abrir las preferencias del driver");
        }

        public override string Reparar(Contexto ctx, IInteraccion ui)
        {
            ImpresionWin.AbrirPreferencias(_imp.Nombre);
            return null; // solo abre una ventana; no es un cambio
        }
    }

    public sealed class ServidorDeImpresora : Verificacion
    {
        private readonly ImpresoraInfo _imp;
        public ServidorDeImpresora(ImpresoraInfo imp) : base(Etapa.Impresoras, imp.NombreCorto + " · PC que la comparte") { _imp = imp; }

        public override Resultado Diagnosticar(Contexto ctx)
        {
            string srv = _imp.Servidor;
            string ip = Red.Resolver(srv);
            string det = $"Impresora compartida desde \\\\{srv}.";
            if (ip == null)
                return Resultado.Falla($"No se encuentra la PC «{srv}» que comparte la impresora.", det + "\r\nEl nombre no resuelve en la red: está apagada, cambió de nombre o está en otra red.");
            if (!Red.PuertoAbierto(ip, 445, 1500))
                return Resultado.Falla($"La PC «{srv}» ({ip}) no responde: apagada, suspendida o con firewall.", det + "\r\nEl puerto 445 no responde. Si esa PC se suspende, nadie más puede imprimir.");
            return Resultado.Ok($"La PC «{srv}» ({ip}) responde.", det);
        }
    }

    /// <summary>Errores 0x00000709 / 0x0000011b / 0x00000bcb tras actualizaciones de Windows.</summary>
    public sealed class AjustesRpcCliente : Verificacion
    {
        public AjustesRpcCliente() : base(Etapa.Impresoras, "Impresoras compartidas: errores 0x709 / 0xbcb") { }

        public override Resultado Diagnosticar(Contexto ctx)
        {
            int pipes = SistemaWin.LeerDword(SistemaWin.RutaRpcCliente, "RpcUseNamedPipeProtocol") ?? 0;
            int restringe = SistemaWin.LeerDword(SistemaWin.RutaPointAndPrint, "RestrictDriverInstallationToAdministrators") ?? 1;
            string det = $"RpcUseNamedPipeProtocol = {pipes} (1 = RPC por canalizaciones con nombre)\r\n" +
                         $"RestrictDriverInstallationToAdministrators = {restringe} (1 = solo administradores instalan drivers)\r\n\r\n" +
                         "0x00000709: desde Windows 11 22H2 la conexión a impresoras compartidas usa RPC sobre TCP; muchos servidores antiguos solo aceptan canalizaciones con nombre.\r\n" +
                         "0x00000bcb: Windows no deja a usuarios comunes instalar el driver de una impresora compartida. Solución segura: conectar la impresora una vez con una cuenta de administrador (el driver queda instalado para todos); no hace falta desactivar esa protección.";
            bool w11 = ctx.Equipo.EsWin11 && ctx.Equipo.Build >= 22621;
            if (w11 && pipes != 1)
                return Resultado.Info("Si al conectar aparece el error 0x00000709, aplicar el ajuste RPC.", det)
                    .ConReparacion("Usar RPC por canalizaciones con nombre",
                        "Se crea la directiva RpcUseNamedPipeProtocol = 1 (recomendada por Microsoft para servidores de impresión antiguos) y se reinicia el servicio de impresión.");
            return Resultado.Ok("Ajustes de conexión RPC adecuados.", det);
        }

        public override string Reparar(Contexto ctx, IInteraccion ui)
        {
            SistemaWin.EscribirDword(SistemaWin.RutaRpcCliente, "RpcUseNamedPipeProtocol", 1);
            ImpresionWin.Detener("Spooler"); ImpresionWin.Iniciar("Spooler");
            return "RpcUseNamedPipeProtocol = 1; Spooler reiniciado.";
        }
    }

    public sealed class AjustesRpcServidor : Verificacion
    {
        public AjustesRpcServidor() : base(Etapa.Impresoras, "Esta PC comparte impresoras: error 0x11b") { }

        public override Resultado Diagnosticar(Contexto ctx)
        {
            int? privacidad = SistemaWin.LeerDword(SistemaWin.RutaPrint, "RpcAuthnLevelPrivacyEnabled");
            string det = $"RpcAuthnLevelPrivacyEnabled = {(privacidad?.ToString() ?? "no definido (1)")}\r\n" +
                         "El error 0x0000011b aparece en las PCs que se conectan a impresoras compartidas por esta PC cuando el cliente no cumple el nivel de privacidad RPC (CVE-2021-1678).\r\n" +
                         "En Windows con actualizaciones recientes este ajuste puede ya no tener efecto.";
            if (privacidad != 0)
                return Resultado.Info("Si las otras PCs reciben el error 0x0000011b, aplicar el ajuste en esta PC.", det)
                    .ConReparacion("Relajar la privacidad RPC de impresión",
                        "Se define RpcAuthnLevelPrivacyEnabled = 0. Esto DESACTIVA una protección de seguridad de Windows (CVE-2021-1678). Úselo solo si las PCs cliente fallan con 0x0000011b y no hay otra solución.");
            return Resultado.Ok("Privacidad RPC relajada (ajuste 0x11b aplicado).", det);
        }

        public override string Reparar(Contexto ctx, IInteraccion ui)
        {
            SistemaWin.EscribirDword(SistemaWin.RutaPrint, "RpcAuthnLevelPrivacyEnabled", 0);
            ImpresionWin.Detener("Spooler"); ImpresionWin.Iniciar("Spooler");
            return "RpcAuthnLevelPrivacyEnabled = 0; Spooler reiniciado.";
        }
    }
}
