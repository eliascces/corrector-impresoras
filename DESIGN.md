---
name: Corrector de Impresoras
description: Orden de servicio autocopiativa del técnico de impresoras; estructura impresa en rojo, hallazgos escritos en tinta azul.
colors:
  papel: "#FBF8EF"
  blanco: "#FFFEFA"
  rojo: "#C8102E"
  rojo-oscuro: "#A00C24"
  rojo-hover: "#B00E29"
  rojo-regla: "#E9A3AD"
  rojo-tenue: "#F6DDE1"
  azul: "#1F3A93"
  amarillo: "#FFF3B0"
  amarillo-regla: "#E3C96A"
  tinta: "#2B2B2B"
  tinta-suave: "#6A5F58"
  verde: "#1E7B34"
  ambar: "#8A5D00"
  ambar-trazo: "#C98A00"
  seleccion: "#FFF8D8"
  hover: "#F5EFE0"
  mesa: "#E9E4D6"
typography:
  display:
    fontFamily: "Barlow Condensed, Segoe UI, sans-serif"
    fontSize: "22pt"
    fontWeight: 700
    lineHeight: 1
  display-reporte:
    fontFamily: "Barlow Condensed, sans-serif"
    fontSize: "40px"
    fontWeight: 700
    lineHeight: 1
    letterSpacing: "-0.01em"
  headline:
    fontFamily: "Barlow Condensed, Segoe UI, sans-serif"
    fontSize: "17pt"
    fontWeight: 700
  title:
    fontFamily: "Segoe UI Semibold, Segoe UI, sans-serif"
    fontSize: "13pt"
    fontWeight: 600
  label:
    fontFamily: "Barlow Condensed SemiBold, Barlow Condensed, sans-serif"
    fontSize: "10.5pt"
    fontWeight: 600
    letterSpacing: "0.12em"
  label-reporte:
    fontFamily: "Barlow Condensed, sans-serif"
    fontSize: "13px"
    fontWeight: 700
    letterSpacing: "0.12em"
  body:
    fontFamily: "Segoe UI, system-ui, sans-serif"
    fontSize: "10pt"
    fontWeight: 400
  body-reporte:
    fontFamily: "Segoe UI, system-ui, sans-serif"
    fontSize: "15px"
    fontWeight: 400
    lineHeight: 1.5
  item:
    fontFamily: "Segoe UI Semibold, Segoe UI, sans-serif"
    fontSize: "10pt"
    fontWeight: 600
  resultado:
    fontFamily: "Segoe UI, sans-serif"
    fontSize: "9.5pt"
    fontWeight: 400
  nota:
    fontFamily: "Segoe UI, sans-serif"
    fontSize: "8.5pt"
    fontWeight: 400
  dato:
    fontFamily: "Consolas, monospace"
    fontSize: "10.5pt"
    fontWeight: 400
  codigo:
    fontFamily: "Consolas, monospace"
    fontSize: "9pt"
    fontWeight: 400
  folio:
    fontFamily: "Consolas, monospace"
    fontSize: "15pt"
    fontWeight: 700
rounded:
  none: "0px"
spacing:
  regla: "1px"
  xs: "6px"
  sm: "10px"
  md: "16px"
  margen: "22px"
  panel: "24px"
  fila: "56px"
components:
  button-primary:
    backgroundColor: "{colors.rojo}"
    textColor: "{colors.blanco}"
    typography: "{typography.item}"
    rounded: "{rounded.none}"
    padding: "0 16px"
    height: "36px"
  button-primary-hover:
    backgroundColor: "{colors.rojo-hover}"
  button-primary-active:
    backgroundColor: "{colors.rojo-oscuro}"
  button-secondary:
    backgroundColor: "{colors.blanco}"
    textColor: "{colors.rojo}"
    typography: "{typography.item}"
    rounded: "{rounded.none}"
    padding: "0 16px"
    height: "36px"
  button-secondary-hover:
    backgroundColor: "{colors.rojo-tenue}"
  button-secondary-active:
    backgroundColor: "{colors.rojo-regla}"
  input-dato:
    backgroundColor: "{colors.blanco}"
    textColor: "{colors.azul}"
    typography: "{typography.dato}"
    rounded: "{rounded.none}"
  fila-verificacion:
    backgroundColor: "{colors.papel}"
    textColor: "{colors.tinta}"
    height: "{spacing.fila}"
  fila-verificacion-hover:
    backgroundColor: "{colors.hover}"
  fila-verificacion-seleccionada:
    backgroundColor: "{colors.seleccion}"
  panel-trabajo:
    backgroundColor: "{colors.amarillo}"
    textColor: "{colors.tinta}"
    padding: "{spacing.panel}"
    width: "450px"
  barra-superior:
    backgroundColor: "{colors.blanco}"
    textColor: "{colors.rojo}"
    height: "68px"
---

# Design System: Corrector de Impresoras

## Overview

**Creative North Star: "La orden de servicio autocopiativa"**

La app es el talonario del técnico. Todo lo que está *impreso* en el formulario (reglas, rótulos, folio, botones, casillas) va en rojo de imprenta sobre papel crema; todo lo que la app *escribió* durante la visita (resultados, valores, IPs, reparaciones) va en tinta azul. El panel «Trabajo a realizar» es la copia amarilla, y el reporte HTML es el original blanco de la misma orden, con el mismo folio, los mismos rótulos y las mismas casillas.

La densidad es de formulario: filas de 56 px separadas por reglas finas, secciones con rótulo en versalitas espaciadas y regla roja llena debajo, sin tarjetas ni sombras. La jerarquía la dan el color del trazo (rojo impreso contra azul escrito) y la casilla de estado, no el tamaño ni la elevación. El mundo rechaza explícitamente la utilidad gris con íconos de Windows y el panel oscuro de monitoreo.

Plataforma: WinForms nativo (.NET Framework 4.8, Windows 7–11, mínimo 1100×680 de ventana) con controles pintados a mano, y un reporte HTML autocontenido con las fuentes incrustadas en base64.

**Key Characteristics:**
- Dos tintas con función fija: rojo = estructura impresa, azul = lo que la app escribió.
- Papel crema (#FBF8EF) como fondo; blanco cálido solo en barras y campos.
- Rótulos en Barlow Condensed, mayúsculas espaciadas, siempre en rojo.
- Estados como casillas impresas en rojo con la marca trazada: ✓ verde, ! ámbar, ✗ roja, i azul.
- Esquinas rectas en todo; reglas de 1 px en lugar de cajas.
- Datos técnicos (IP, rutas, códigos, folio) en Consolas.

## Colors

Un formulario de dos tintas sobre papel, con un amarillo de copia para el trabajo pendiente y tres colores de estado reservados a las marcas.

### Primary
- **Rojo de imprenta** (rojo): toda la estructura impresa: título «Orden de servicio», folio, rótulos de campo y de sección, reglas llenas bajo cada sección y bajo la barra superior, código de verificación (PC-01, RED-03), marco de las casillas, botones. También es el color del estado FALLA y de la ✗.
- **Rojo prensado** (rojo-oscuro) y **Rojo hover** (rojo-hover): solo estados pulsado y encima del botón principal.
- **Regla rosada** (rojo-regla): reglas finas entre filas, separadores verticales de la franja de datos, fondo del botón secundario pulsado.
- **Rojo lavado** (rojo-tenue): fondo del botón secundario con el puntero encima.

### Secondary
- **Tinta azul** (azul): todo lo que la app escribió: valores de Equipo/IP/Sistema/Fecha, resumen de cada verificación, «Reparado 14:35 · …», datos para la impresora, texto de campos editables, foco del teclado. También el estado REVISAR (Info).

### Tertiary
- **Amarillo de copia** (amarillo): fondo exclusivo del panel «Trabajo a realizar», del cuadro «Trabajo realizado» del reporte y de las advertencias en diálogos. Lleva renglones en **regla dorada** (amarillo-regla) cada 30 px.

### Neutral
- **Papel** (papel): fondo de la ventana, la tabla, los diálogos y el cuerpo del reporte.
- **Blanco cálido** (blanco): barra superior, barra de estado, campos de texto, listas y fondo del botón secundario.
- **Tinta negra** (tinta): nombres de verificación, detalle técnico, texto corrido.
- **Tinta gastada** (tinta-suave): metadatos de sección («4 correctos», subred), «reparable», rótulos de los datos para la impresora, pie del reporte, estado vacío.
- **Mesa** (mesa): solo el fondo del navegador alrededor de la hoja del reporte en pantalla.
- **Selección** (seleccion) y **Encima** (hover): fondos de fila seleccionada y con el puntero encima.

### Status
- **Verde visto** (verde): ✓ y CORRECTO.
- **Ámbar texto** (ambar): palabra AVISO y conteo de avisos (contraste de texto sobre papel). **Ámbar trazo** (ambar-trazo): solo el trazo del «!» dentro de la casilla.

### Named Rules
**The Two Inks Rule.** El rojo es lo que venía impreso en el talonario; el azul es lo que se escribió en esta visita. Un valor medido nunca va en rojo (salvo la palabra FALLA) y un rótulo nunca va en azul.

**The Carbon Copy Rule.** El amarillo es solo para «trabajo»: lo que hay que hacer o lo que se hizo. No se usa como resalte general ni como color de aviso.

## Typography

**Display Font:** Barlow Condensed Bold y SemiBold (incrustadas como recurso; reserva Segoe UI)
**Body Font:** Segoe UI (con system-ui en el reporte)
**Label/Mono Font:** Consolas para datos, códigos y folio

**Character:** La condensada de rótulo impreso pone la voz del formulario; Segoe UI es la letra legible de Windows para lo que el cliente tiene que entender; Consolas marca lo que se copia tal cual en la impresora.

### Hierarchy
- **Display** (Barlow Condensed 700, 22pt en la app / 40px en el reporte, interlineado 1): solo «Orden de servicio».
- **Headline** (Barlow Condensed 700, 17pt): título de diálogos («Carpeta de escaneo»), en rojo.
- **Title** (Segoe UI Semibold, 13pt): nombre de la verificación seleccionada en el panel de trabajo.
- **Item** (Segoe UI Semibold, 10pt): nombre de cada verificación en la tabla y texto de botones.
- **Body** (Segoe UI, 10pt en la app; 15px/1.5 en el reporte, resumen a 17px y máx. 68ch): texto general y detalle.
- **Resultado** (Segoe UI, 9.5pt): resumen azul bajo cada verificación.
- **Nota** (Segoe UI cursiva, 8.5pt): «Reparado HH:mm · …», «reparable».
- **Label** (Barlow Condensed SemiBold, 9.5–10.5pt, mayúsculas, tracking ~1.4–1.6 px; en el reporte 12–13px, 700, 0.1–0.12em): rótulos de campo, de sección y palabras de estado.
- **Dato** (Consolas, 10.5–11.5pt): IP, rutas, usuarios. **Código** (Consolas 9pt, rojo). **Folio** (Consolas 700, 15pt / 22px, rojo, «N.º 000005»).

### Named Rules
**The Printed Label Rule.** Todo rótulo estructural va en Barlow Condensed, en mayúsculas espaciadas y en rojo. El texto de lectura nunca va en condensada.

**The Copy-Exactly Rule.** Lo que el técnico tiene que teclear o copiar en la impresora (IP, ruta \\\\PC\\recurso, usuario) va en Consolas azul, nunca en Segoe UI.

## Layout

Ventana de formulario en franjas apiladas: barra superior blanca de 68 px (título, botones a 10 px entre sí, «Reporte de la visita» y folio alineados a la derecha) con regla roja de 2 px; franja de datos de 54 px sobre papel con cuatro campos en proporción 24/22/34/20 % separados por reglas rosadas verticales y cerrada con regla roja; cuerpo con la tabla de verificaciones a la izquierda (relleno) y el panel amarillo fijo de 450 px a la derecha (≈ 62/38 en la ventana por defecto de 1360 px); barra de estado blanca de 30 px con regla roja arriba.

Ritmo: margen lateral 22 px en barras y 16 px dentro de la tabla; panel con 24 px de margen interior; filas de 56 px (+18 px si tienen nota de reparación); encabezado de sección de 40 px (52 px a partir del segundo) para dejar aire antes del rótulo. Todas las medidas pasan por `Px()` para escalar con el DPI real del monitor.

La tabla se agrupa siempre por la ruta del trabajo: Esta PC → Red → Impresoras → Carpeta, con un metadato en Consolas gris a la derecha de cada rótulo de sección.

Reporte: hoja de máx. 900 px centrada sobre la «mesa», padding 40/48/56 px, secciones separadas por 36 px; la franja de datos es una rejilla 1.1/1/1.6/1. Bajo 700 px la tabla pasa a filas en rejilla y los datos a dos columnas; al imprimir se quita la mesa, el fondo pasa a blanco y el amarillo se aclara a #FFF8D0.

## Elevation & Depth

Sistema plano: no hay sombras en ningún sitio, ni en la app ni en el reporte. La profundidad la sustituyen las reglas de imprenta (2 px roja bajo la barra superior y como borde superior de los diálogos, 1 px roja bajo secciones y franjas, 1 px rosada entre filas) y el cambio de papel: blanco cálido para barras, crema para la hoja, amarillo para la copia.

### Named Rules
**The Ruled-Not-Raised Rule.** Las zonas se separan con reglas y con el color del papel, nunca con sombra, tarjeta flotante ni esquina redondeada.

## Shapes

Todo es rectangular con esquinas a escuadra (0 px): botones, campos, panel, casillas, selección. La única geometría característica es la casilla de estado: un cuadrado de 20 px (18 px en el reporte) con borde rojo de 1.5 px y la marca trazada a mano alzada con trazo redondo de 2.4 px. La fila seleccionada se enmarca con un rectángulo de 1.5 px, azul con foco y rojo sin foco.

## Components

### Buttons
Botones de talonario: tipografía firme, sin sombra, como un sello rectangular.
- **Shape:** rectángulo a escuadra (0 px), borde de 1 px, alto 36 px, ancho = texto + 32 px.
- **Primary (Diagnosticar):** relleno rojo, texto blanco. Encima: rojo-hover; pulsado: rojo-oscuro.
- **Secondary (Reparar todo, Carpeta de escaneo, Reporte, Reparar, Copiar, Configurar):** fondo blanco, borde y texto rojos. Encima: rojo-tenue; pulsado: rojo-regla.
- **Focus:** rectángulo interior de 2 px inseteado 3 px, blanco en el principal y azul en el secundario.
- **Compact:** «Copiar» y «Configurar» en el panel usan Segoe UI 8.5pt, 26 px de alto.

### Inputs / Fields
- **Style:** fondo blanco cálido, borde sencillo de 1 px, texto Consolas 11pt en tinta azul (lo que el técnico escribe también es «tinta»).
- **Error:** etiqueta en rojo debajo del campo.

### Fila de verificación (signature)
Una línea del formulario: casilla de estado (20 px) a 16 px del margen, código en Consolas rojo, nombre en Segoe UI Semibold negro, resumen debajo en azul, y la palabra de estado a la derecha en Barlow espaciada con el color del estado (CORRECTO verde, AVISO ámbar, FALLA rojo, REVISAR azul). «reparable» en nota gris bajo el estado cuando aplica. Regla rosada de 1 px abajo. Encima: fondo hover; seleccionada: fondo seleccion + marco. Teclado: flechas, Inicio/Fin, RePág/AvPág, Intro repara.

### Panel «Trabajo a realizar» (signature)
La copia amarilla: rótulo rojo con regla roja, código + título de la verificación seleccionada, resumen en azul, detalle en negro, botón Reparar y renglones dorados cada 30 px hasta el bloque «Datos para cargar en la impresora» (rótulos grises 8.5pt, valores Consolas azules, botón Copiar por fila).

### Franja de datos de la visita
Cuatro campos (Equipo, IP, Sistema, Fecha): rótulo rojo espaciado arriba, valor azul abajo; la IP en Consolas.

### Diálogos
Fondo papel, regla roja de 2 px arriba, título Barlow 17pt rojo, mensaje en tinta, advertencias en recuadro amarillo con borde dorado, botones alineados a la derecha. Las listas usan fondo blanco, texto azul y selección amarilla con marco azul.

### Barra de estado
Conteos en Segoe Semibold con su color de estado («1 falla», «2 avisos», «5 correctos»), separador rosado, mensaje en tinta, y a la derecha «Cambios realizados» en azul (en rojo si falta el permiso de administrador).

## Do's and Don'ts

### Do:
- **Do** pintar en rojo (#C8102E) solo lo que estaría impreso en el talonario y en azul (#1F3A93) todo valor que la app midió o cambió.
- **Do** marcar cada estado con la casilla roja de 20 px y su marca trazada, más la palabra en Barlow espaciada.
- **Do** registrar cada reparación en la fila como nota azul cursiva «Reparado HH:mm · …».
- **Do** escalar toda medida de la app con `Px()` según el DPI.
- **Do** separar zonas con reglas de 1–2 px y con el cambio de papel.
- **Do** mantener el reporte con el mismo folio, rótulos, casillas y tintas que la ventana.

### Don't:
- **Don't** usar sombras, esquinas redondeadas ni tarjetas flotantes.
- **Don't** volver a la utilidad gris de Windows con íconos ni a un panel oscuro de monitoreo.
- **Don't** usar el amarillo fuera del trabajo a realizar / realizado y de las advertencias.
- **Don't** poner datos para copiar (IP, rutas, usuarios) en una letra proporcional.
- **Don't** poner marca del negocio del técnico en el reporte; es neutro.
