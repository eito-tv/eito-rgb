<div align="center">

<img src="docs/img/portada.webp" alt="EITO RGB, programa para el teclado Attack Shark R82 HE" width="100%">

# EITO RGB

**Programa gratis para Windows que controla el teclado magnético Attack Shark R82 HE:**<br>
**luces RGB, Rapid Trigger, SnapKey, macros, teclas con Fn y perfiles. Sin GearHub ni navegador.**

[![Descargar](https://img.shields.io/github/v/release/eito-tv/eito-rgb?include_prereleases&label=Descargar&style=for-the-badge&color=ffcb47&labelColor=161b28)](https://github.com/eito-tv/eito-rgb/releases)
![Windows 11](https://img.shields.io/badge/Windows-11-4fd8ff?style=for-the-badge&labelColor=161b28)
![Licencia MIT](https://img.shields.io/badge/Licencia-MIT-5bd69b?style=for-the-badge&labelColor=161b28)
[![Pruebas](https://img.shields.io/github/actions/workflow/status/eito-tv/eito-rgb/pruebas.yml?branch=main&label=Pruebas&style=for-the-badge&labelColor=161b28)](https://github.com/eito-tv/eito-rgb/actions/workflows/pruebas.yml)

[Página del proyecto](https://eito-tv.github.io/eito-rgb/) · **Español** · [English](README.en.md)

</div>

Este teclado se configura desde una página web, [GearHub](https://qmk.top/v4/), que funciona pero no explica qué hace cada cosa. EITO RGB hace casi todo lo mismo en una ventana de Windows, sin Internet y con palabras normales: cada tecla del dibujo te enseña cuánto tienes que pulsarla y qué hace, y cada bloque tiene un **?** con un consejo.

<img src="docs/img/efecto.webp" alt="Vista previa del efecto Onda en EITO RGB: un arcoíris cruza las 80 teclas del R82 HE" width="100%">

## Descargar

1. Baja `EITO-RGB.exe` de [Releases](https://github.com/eito-tv/eito-rgb/releases). Es un solo archivo de unos 52 MB. No se instala y no pide permisos de administrador.
2. Conecta el teclado **por cable** y cierra GearHub.
3. Abre el archivo. Si Windows dice que no lo conoce, pulsa **Más información** y **Ejecutar de todas formas**: sale porque el programa no está firmado. Puedes comparar su SHA256 con el de la descarga o compilarlo tú.

¿Solo quieres verlo? Ábrelo con un teclado de mentira, sin tocar el tuyo:

```powershell
& ".\EITO-RGB.exe" --simulador
```

> [!IMPORTANT]
> **Es una beta.** Solo escribe en un Attack Shark R82 HE por cable (USB `3151:502D`, ID `2844`, firmware `V0507`). Con cualquier otro teclado se queda en editor y no le envía nada. Mira [qué se ha probado](#qué-se-ha-probado-de-verdad) antes de guardar cambios.

## Qué puedes hacer

<table>
<tr>
<td width="50%"><img src="docs/img/pulsacion.webp" alt="Rapid Trigger, activación por tecla y SnapKey del Attack Shark R82 HE"><p align="center"><b>Pulsación.</b> Los milímetros de cada tecla, Rapid Trigger y SnapKey, con dibujos que enseñan qué hace cada uno y cuatro ajustes listos: dos para jugar, Programar y Escribir</p></td>
<td width="50%"><img src="docs/img/teclas.webp" alt="Poner un símbolo en una tecla: escribir arroba con Fn + 2 en el Attack Shark R82 HE"><p align="center"><b>Teclas.</b> Lo que hace cada una, sola o con Fn: escribir @ con Fn + 2, otro símbolo, un atajo, un clic, abrir un programa o apagar la laptop</p></td>
</tr>
<tr>
<td><img src="docs/img/disenos.webp" alt="Editor de colores tecla por tecla"><p align="center"><b>Diseños.</b> Pincel, zonas de un clic y fondos con degradados como Aurora. Lo pintado, tu nombre y el fondo se apagan por separado. Se guarda en el teclado como una imagen fija</p></td>
<td><img src="docs/img/movimiento.webp" alt="Luces en movimiento con efecto de llamas"><p align="center"><b>Movimiento.</b> Cuarenta y tres luces, con mezclas listas como Aurora o Atardecer; once siguen lo que tecleas. También siguen la música o la pantalla</p></td>
</tr>
<tr>
<td><img src="docs/img/macros.webp" alt="Macro que repite una tecla mientras la mantienes, con espera contra repeticiones sin querer"><p align="center"><b>Macros.</b> Una tecla que se repite mientras la mantienes, un texto con un toque, o varias teclas que grabas y ordenas. Las pruebas en la ventana antes de guardarlas</p></td>
<td><img src="docs/img/programa.webp" alt="Ventana completa de EITO RGB"><p align="center"><b>Todo en una ventana.</b> Escribe qué quieres hacer y te lleva. También los 18 efectos del teclado, 16 degradados, sus cinco fotos, los cuatro perfiles y la frecuencia, de 125 a 8000 Hz</p></td>
</tr>
<tr>
<td><img src="docs/img/probar.webp" alt="Prueba de teclas del Attack Shark R82 HE: pulsadas, ya probadas y pendientes"><p align="center"><b>Probar.</b> Cuáles estás pulsando, cuáles ya respondieron y cuántas a la vez. También mide cambio de lado, velocidad y errores al escribir</p></td>
<td><img src="docs/img/perfiles.webp" alt="Perfiles para jugar y para programar"><p align="center"><b>Perfiles.</b> Uno para jugar y otro para programar, preparados con un clic</p></td>
</tr>
</table>

## Cuida tu teclado

- **Nada cambia sin que lo pidas.** Elegir, pintar o abrir un diseño no envía nada al teclado, y guardar siempre te pide confirmación.
- **Copia antes de escribir.** El primer cambio guarda en tu PC cómo estaba todo, y **Volver a como estaban** lo recupera, también otro día.
- **Comprueba lo que escribió.** Vuelve a leer el teclado y, si algo no coincide, avisa y no insiste.
- **No toca el firmware ni la calibración.** El programa solo conoce una lista cerrada de órdenes.
- **No guarda lo que escribes.** Probar solo escucha mientras ves esa pestaña. Once luces siguen tus teclas: solo mientras las tienes puestas, la app mira qué tecla del R82 HE pulsas para mover la luz, y lo olvida a los pocos segundos.
- **Sin cuentas, sin anuncios, sin telemetría y sin conexión.** Al cerrarlo no queda nada en segundo plano.

SnapKey y las macros pueden ir contra las reglas de un juego. [Counter-Strike 2 no permite](https://www.pcgamer.com/games/fps/valve-says-weve-decided-to-draw-a-clear-line-and-bans-snap-tap-keyboard-automation-from-counter-strike-2) las teclas tipo Snap Tap en sus servidores oficiales. Revisa las del tuyo.

## Qué se ha probado de verdad

Tengo un solo teclado, así que prefiero decirlo claro.

| | En un R82 HE real | Con el teclado simulado |
|---|:---:|:---:|
| Leer todo lo que tiene el teclado | Sí | Sí |
| Efectos y Música | Sí | Sí |
| Guardar un diseño y volver a la luz de antes | Sí | Sí |
| Milímetros de cada tecla | Sí | Sí |
| Movimiento, Pantalla, SnapKey y dos funciones por tecla | Falta | Sí |
| Teclas con Fn, macros, perfiles y frecuencia | Falta | Sí |
| Abrir programas, suspender y apagar desde una tecla | Falta | Sí |

El motor y la ventana tienen sus pruebas automáticas, siempre con el teclado simulado. Si tienes este teclado, [cuéntame qué te funcionó](https://github.com/eito-tv/eito-rgb/issues/new/choose): es la mejor forma de ayudar.

## Preguntas

**¿Funciona con otros teclados?** Hoy no. Muchos teclados magnéticos usan el mismo chip, el RY5088, y hablan casi igual, pero cada modelo cambia detalles y no escribo en uno que no he podido leer. Para MonsGeek y Akko mira [monsgeek-akko-linux](https://github.com/echtzeit-solutions/monsgeek-akko-linux). Si quieres que llegue al tuyo, [abre un aviso](https://github.com/eito-tv/eito-rgb/issues/new/choose).

**¿Puedo dejar unas teclas fijas y que las demás se muevan?** No en este modelo. Su firmware no tiene ninguna orden que lo permita. Lo explico en [Luz en vivo](Protocolo.md#luz-en-vivo).

**¿Sirve por 2,4 GHz o Bluetooth?** Solo está hecho y probado por cable. Lo que guardas se queda en el teclado.

**¿Es oficial?** No. Es un proyecto personal, sin relación con Attack Shark ni con GearHub.

**¿Y Windows 10, Mac o Linux?** Solo se ha probado en Windows 11. En Mac y Linux no funciona.

## Si diseñas teclados o su software

El teclado es muy bueno. Al software le faltan cosas que no cuestan tanto, y ojalá alguien del oficio las copie de aquí:

1. **Explica cada ajuste donde se usa**, con una frase y un consejo. «0,30 mm, responde antes» se entiende sin buscar un video.
2. **Enseña el valor encima de cada tecla.** Se ve de un vistazo qué cambiaste.
3. **Guarda una copia antes del primer cambio y ofrece volver.** Quita el miedo a experimentar.
4. **Corrige el color.** Los LED toman el número como cantidad de luz y la pantalla no: sin convertir, el rojo sale rosado. [Es una fórmula](Protocolo.md#color-y-luz).
5. **Da una orden de luz tecla por tecla que no se guarde en la memoria**, o soporte para [Iluminación dinámica de Windows](https://learn.microsoft.com/windows-hardware/design/component-guidelines/dynamic-lighting-devices). Hoy la única forma de animar cada tecla sería desgastar el chip.
6. **Publica el firmware de cada modelo.** Sin él, si una actualización falla, no hay con qué recuperarlo.
7. **Que funcione sin Internet.** El teclado es tuyo aunque la página cierre.

Todo lo que aprendí del protocolo, con lo comprobado y lo que no, está en [Protocolo.md](Protocolo.md). Úsalo con libertad.

## Compilarlo

Con el [SDK de .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0), en Windows:

```powershell
powershell -ExecutionPolicy Bypass -File .\windows\Compilar.ps1
```

Deja el programa en `dist`. Es C# con WinForms y WebView2, y la ventana es HTML, CSS y JavaScript sin librerías.

| Carpeta | Qué hay |
|---|---|
| [windows/Core](windows/Core) | El motor: órdenes permitidas, copias, lectura y escritura |
| [windows/App](windows/App) | La ventana |
| [windows/Tests](windows/Tests) y [windows/Pruebas](windows/Pruebas) | Las pruebas, y `capturas.py`, que rehace todas las imágenes de esta página |
| [Protocolo.md](Protocolo.md) | Cómo habla el teclado |
| [RGB.html](RGB.html) | El editor web con el que empezó todo. Solo colores |

¿Quieres ayudar? Empieza por [CONTRIBUTING.md](CONTRIBUTING.md).

## Licencia

Código con licencia [MIT](LICENSE): úsalo, cámbialo y véndelo si quieres, conservando el aviso. El nombre y el logo de EITO no entran en la licencia. Los componentes de otros están en [AVISOS-DE-TERCEROS.txt](AVISOS-DE-TERCEROS.txt). Attack Shark, GearHub y las demás marcas son de sus dueños.

Hecho por [Eito](https://eito-tv.github.io/). También hago videos de Left 4 Dead 2 y optimización en [YouTube](https://www.youtube.com/@eito_ttv) y [TikTok](https://www.tiktok.com/@eito_mvp).
