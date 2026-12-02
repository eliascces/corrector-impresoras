---
version: 1
slug: "src-correctorimpresoras-ui-mainform-cs"
primary_target: "src/CorrectorImpresoras/UI/MainForm.cs"
related_targets: ["src/CorrectorImpresoras/Report/ReporteHtml.cs"]
---

## Scope

Ventana principal de la app WinForms (Operate) y reporte HTML de la visita (Read, mismo mundo). Audiencia: técnico de impresoras en sitio, con el cliente mirando. Tarea: diagnosticar → ver fallas → reparar → entregar reporte. Restricciones: Windows 7–11, 1366×768 mínimo, .NET Framework 4.8, controles nativos.

## Direction contract

THESIS: La app es la orden de servicio del técnico. Cada visita tiene un folio, los hallazgos se "llenan" en tinta azul y el reporte es el original blanco. Rechaza la utilidad gris con íconos y el panel oscuro de monitoreo.

OWN-WORLD: Papel #FBF8EF como fondo. Rojo de imprenta #C8102E para toda la estructura impresa: reglas, rótulos, folio, botones. Tinta azul #1F3A93 para todo lo que la app escribió: resultados, valores, cambios. Amarillo de copia #FFF3B0 en el panel «Trabajo a realizar». Rótulos en Barlow Condensed, en versalitas espaciadas y en rojo. Texto en Segoe UI. IPs y rutas en Consolas azul. Los estados van en casillas: verde ✓, ámbar !, rojo ✗.

STORY: El técnico pulsa Diagnosticar, ve primero FALLA y AVISO, selecciona una fila, lee el trabajo a realizar y lo repara. El cliente ve el folio y la constancia, y el reporte es el original de esa orden.

FIRST VIEWPORT: Barra superior blanca con «Orden de servicio» en rojo, los botones Diagnosticar (rojo lleno), Reparar todo, Carpeta de escaneo y Reporte, y el folio N.º a la derecha. Debajo, una franja con Equipo, IP, Sistema y Fecha: rótulos rojos, valores azules. El cuerpo es una tabla de verificaciones al 62 %, agrupada por la ruta PC → Red → Impresoras → Carpeta. Al lado, el panel amarillo «Trabajo a realizar» con el detalle, el botón Reparar y «Datos para la impresora». Abajo, una barra de estado. Movimiento característico: los resultados y las reparaciones aparecen escritos en tinta azul («Reparado 14:35») sobre la estructura roja impresa.

FORM: IMPECCABLE’S PICK, posición 1 de la lista propia (orden de servicio autocopiativa); seed:a98d29c6a465ba7e

FINISH: unreviewed and undocumented is unfinished; this build ends with the finish review, the verdict, DESIGN.md, and every shipping raster carrying its provenance

## Unresolved

- El reporte HTML hereda el mundo; define su propia composición de lectura.
