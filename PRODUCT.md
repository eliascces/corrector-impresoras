# Product

<!-- impeccable:product-schema 1 -->

## Platform

windows

(Aplicación de escritorio nativa para Windows 7/8/10/11. El reporte de la visita es un documento HTML que se abre en el navegador y se imprime a PDF.)

## Stack

C# + WinForms sobre .NET Framework 4.8. Es un único .exe portable que corre como administrador. Se eligió .NET Framework 4.8 porque .NET 8 no funciona en Windows 7, que también hay que soportar. Para lo que Windows 7 no trae se usa WMI, la API de Win32 y el registro, en lugar de cmdlets modernos de PowerShell.

## Users

El usuario principal es un técnico que da soporte en sitio a impresoras y escáneres de oficina, sobre todo Konica Minolta bizhub y Epson. Lleva la app en un USB, la ejecuta en la PC del cliente que está conectada a la impresora, y tiene que encontrar y arreglar rápido la falla.

El cliente suele estar presente, ve la pantalla y recibe el reporte como constancia del trabajo.

## Product Purpose

Diagnosticar y reparar automáticamente los problemas de impresión y escaneo que se arreglan desde la PC:
- la ruta o el recurso compartido de la carpeta de escaneo está mal;
- la IP de la impresora cambió;
- la cola o el Spooler están trabados;
- hay errores de impresoras compartidas.

Lo que no se puede arreglar desde la PC se muestra con el dato exacto que hay que cargar en la impresora. Hay éxito cuando la visita se resuelve en minutos y queda constancia de qué estaba mal y qué se cambió.

## Positioning

Es una herramienta de técnico pensada para las fallas reales de campo de Konica Minolta y Epson. Por ejemplo: OneDrive mueve la carpeta de escaneo, la firma SMB de Windows 11 24H2 bloquea equipos viejos, el seguimiento de cuentas (Account Track) descarta trabajos sin avisar, o Epson Scan 2 queda apuntando a la IP vieja. Cada verificación termina en un estado claro y, cuando se puede, en una reparación de un clic con registro de cambios.

## Operating Context

- Se trabaja en oficinas de clientes, en PCs ajenas y con Windows de cualquier versión, a veces viejas o lentas.
- Se corre como administrador, desde un USB y sin instalar nada.
- El cliente mira mientras el técnico trabaja.
- Flujo de uso: diagnosticar, revisar los resultados por categoría, reparar (por fila o "Reparar todo"), y generar el reporte HTML.

## Capabilities and Constraints

- Todo en español.
- Los cambios delicados (habilitar SMB1, desactivar la firma SMB, crear usuarios, ajustes RPC) siempre piden confirmación y quedan registrados.
- Nunca se guardan contraseñas en disco.
- El reporte es neutro, sin marca del negocio del técnico.
- Fuera del MVP: editar directamente la libreta de direcciones de las impresoras (fase 3).

## Evidence on Hand

No hay testimonios, logos ni casos documentados. No inventarlos.

## Product Principles

1. **Diagnóstico honesto.** Cada estado dice qué se verificó y cómo. Nada se marca verde sin una prueba real.
2. **Reparar sin romper.** Todo cambio se confirma cuando es delicado y queda registrado.
3. **Rápido en campo.** Un clic para diagnosticar y otro para reparar. Lo importante se ve primero.
4. **Legible para el cliente.** Los mensajes se entienden sin ser técnico, y el detalle técnico está disponible para el técnico.
