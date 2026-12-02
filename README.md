# Corrector de Impresoras

Una herramienta portable para técnicos de soporte. Se ejecuta en la PC del cliente, **diagnostica** todo lo relacionado con la impresión y el escaneo, muestra cada punto en verde, amarillo o rojo, **repara con un clic** lo que se puede arreglar desde la PC y genera un **reporte de la visita**.

Está pensada sobre todo para **Konica Minolta bizhub** y **Epson**, y también sirve para otras marcas.

- Es un único `.exe`, sin instalación: se lleva en un USB.
- Funciona en **Windows 7 SP1, 8, 10 y 11** y necesita .NET Framework 4.8. Windows 10 y 11 ya lo traen; para Windows 7 hay que instalar [.NET Framework 4.8](https://dotnet.microsoft.com/download/dotnet-framework/net48).
- Corre como administrador y pide permiso al abrirse.
- Toda la interfaz está en español.

## Qué revisa

| Etapa | Verificaciones |
|---|---|
| **Esta PC** | Servicio de cola de impresión, trabajos trabados en la cola, servicio para compartir carpetas, suspensión automática |
| **Red** | Conexión, perfil de red (Pública/Privada), firewall «Compartir archivos e impresoras», IP dinámica de la PC |
| **Impresoras** | IP del puerto (si cambió, busca la impresora en la red por serie, MAC o modelo y reasigna el puerto), puertos WSD, SNMP del puerto («sin conexión» falso), pausa o «usar sin conexión», tóner/tinta, contador y alertas por SNMP, seguimiento de cuenta de Konica Minolta, PC que comparte la impresora, errores 0x709 / 0x11b / 0xbcb |
| **Carpeta de escaneo** | Carpeta existente, carpeta dentro de OneDrive, usuario local de escaneo, recurso compartido y a qué carpeta apunta, permisos del recurso y NTFS, firma SMB obligatoria (Windows 11 24H2), NTLMv1, SMB1, **prueba real** de escritura con el usuario de escaneo, IP vieja en Epson Scan 2 |

Cada verificación tiene un código (`PC-01`, `RED-03`, `ESC-05`…) que también aparece en el reporte.

## Uso

1. Copie `CorrectorImpresoras.exe` a un USB y ejecútelo en la PC conectada a la impresora.
2. El diagnóstico arranca solo. Para repetirlo, use **Diagnosticar** o F5.
3. Seleccione una fila para ver el **trabajo a realizar** y pulse el botón de reparación, o use **Reparar todo**. Los cambios delicados (SMB1, firma SMB, ajustes RPC, borrar la cola) piden confirmación.
4. En **Carpeta de escaneo** se elige o crea la carpeta, el recurso compartido y el usuario. El panel amarillo muestra los **datos exactos para cargar en la libreta de la impresora**.
5. **Reporte de la visita** genera un HTML (imprimible a PDF) en la carpeta `Reportes` junto al `.exe`, con lo encontrado, lo reparado y lo pendiente.

## Datos que guarda

- **Folio correlativo** de la orden: `folio.txt`, junto al `.exe`.
- **Configuración de la carpeta de escaneo** (ruta, recurso y usuario): en `HKLM\SOFTWARE\CorrectorImpresoras` de la PC del cliente.
- **Serie y MAC de cada impresora**, para reconocerla si cambia de IP: `%ProgramData%\CorrectorImpresoras\identidades.txt`.
- **Las contraseñas no se guardan nunca.**

## Compilar

Se necesita el SDK de .NET 8 o posterior. Compila para .NET Framework 4.8.

```powershell
./build.ps1        # deja el ejecutable en dist\CorrectorImpresoras.exe
```

Cada push a `main` compila en GitHub Actions y publica el `.exe` como artefacto.

## Limitaciones conocidas

- La libreta de direcciones de la impresora no se modifica desde la app; se muestran los datos para cargarla a mano. Está previsto integrarla con Konica Minolta y Epson.
- Epson no documenta dónde guarda Epson Scan 2 la IP en Windows. La app busca direcciones IPv4 en su configuración (archivos y registro) y, antes de modificar un archivo, guarda una copia `.bak`.
- La prueba de escritura se hace desde la propia PC: valida el recurso, el usuario, la contraseña y los permisos, pero no el firewall de terceros ni la compatibilidad SMB de la impresora.

## Créditos

La fuente Barlow Condensed se distribuye bajo la SIL Open Font License; ver `src/CorrectorImpresoras/Resources/Fonts/OFL.txt`.
