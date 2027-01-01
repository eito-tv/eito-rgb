# EITO RGB · Attack Shark R82 HE por cable

## Evidencia del 27 de diciembre de 2026

Se consultaron únicamente descriptores y comandos de lectura. Windows devolvió un solo R82HE conectado, `3151:502D`, revisión `0507`, interfaz `MI_02`, uso `FFFF:0002`, Feature de 64 bytes más el ID de informe 0. No se enumeró una colección de iluminación HID LampArray. El VID y PID también se usan en otros teclados. El nombre, la interfaz, el ID interno y la versión importan.

| Consulta | Resultado real |
|---|---|
| GET_INFOR, 0x8F | ID 2844, versión 0x0507. El byte 11 vale **0** en dos consultas, contando el comando como byte 0. |
| GET_PROFILE, 0x84 | Índice 0, perfil 1. Esta respuesta puede ser idéntica a la solicitud. |
| GET_LEDPARAM, 0x87 | `87 0f 02 04 08 fa ff fa 00`. Modo 15, LightCircleWave. |
| GET_USERPIC, 0x8C | Patrón 1 con dos colores distintos. W, A, S y D dieron #ff1414. Patrón 5 con los 378 bytes a cero en dos lecturas iguales. |

Son datos de ese día. El diagnóstico solo preguntó: no envió ajustes. Los GET del protocolo sí requieren una solicitud saliente HID SetFeature antes de GetFeature. El informe lleva el complemento de la suma de los siete primeros bytes en la posición 7. No se leen pulsaciones ni se consultan macros o ajustes magnéticos.

La aplicación de Windows repitió estas consultas el mismo día y obtuvo los mismos valores. El 28 de diciembre se leyeron también los patrones 2, 3 y 4, que no están vacíos. El 2 tiene en rojo 14 teclas, de la 1 a la 6, Q W E R y A S D F. El 3 y el 4 son iguales y tienen en rojo las 33 letras y signos. Parecen ejemplos de fábrica. Las únicas escrituras hechas por este proyecto en esta unidad son las de [Comprobado en un teclado real](#comprobado-en-un-teclado-real).

## Fuentes y alcance

- [Attack Shark](https://attackshark.com.mx/products/attack-shark-r82-he-rapid-trigger-keyboard-magnetic-switch) describe la iluminación y los efectos integrados. [OpenMouse](https://github.com/OpenMouse-Project/keyboard-protocol/blob/518e27c/docs/attackshark-support.md) documenta la detección y el protocolo RY5088. [Shark Deck](https://github.com/alexandrewillame/shark-deck/blob/1715cbd/docs/devices/attack-shark-lineup.md) clasifica el 2844 como probable. Sus resultados de otros modelos no validan esta unidad.
- Se inspeccionó el código público de [GearHub v4](https://qmk.top/v4/) como texto, sin ejecutar el controlador ni los instaladores. Los nombres de los módulos pueden cambiar en una actualización. El [índice](https://qmk.top/v4/js/index.2c52dd80.js) asocia el 2844 a `ry5088_zdm_r82_dm` y Common81_MK830. El [selector](https://qmk.top/v4/js/25eecfd4.js) lleva al [módulo del R82HE](https://qmk.top/v4/js/e5a2d902.js). Su matriz predeterminada se cotejó con las 80 teclas de `mapa.js`. El patrón usa RGB en la posición 3 × índice. Los índices de W/A/S/D son 14/9/15/21 desde cero. Se contrastaron esos cuatro colores con la lectura, sin comprobación visual individual de los 80 LED físicos. Para el 2844, GearHub ofrece cinco patrones propios, así que el patrón 5 es un destino previsto. También lee y escribe el modo con el mismo orden de bytes, por lo que restaurar consiste en devolver los siete que se leyeron.
- El [controlador base](https://qmk.top/v4/js/2ffccdcf.js) separa `setLightPic` del comando 0x0F de `sendSyncColor`. Para USB, `supportsLightSync` exige que GET_INFOR[11] sea 1. Además, el índice restringe la interfaz a otras marcas. El [panel LightSync](https://qmk.top/v4/js/081c8f50.js) transmite a los dispositivos admitidos. En este teclado ese byte vale 0, y al enviarla no se vio lo mismo que en la ventana. Está en [Luz en vivo](#luz-en-vivo).
- No hay un SDK del fabricante para encender tecla por tecla. La orden 0x0F se probó y se retiró en la 3.0.0. Nunca se sustituye por cambios repetidos de patrón, efecto ni perfil.

## Luz en vivo

El teclado tiene dos modos para seguir al PC. La aplicación usa solo esos. Pone el modo una vez, envía un informe cada 20 ms, o cada 100 ms si nada cambia, y al terminar devuelve el modo de antes. Los informes no se guardan.

| Orden | Modo | Qué hace |
|---|---|---|
| 0x0D | 22, música | 16 alturas de 0 a 6. Opción 0: barras desde abajo, una altura por columna. Opciones 1 y 2: cada fila mide la suma de dos alturas, desde el centro o desde la izquierda. Clase 0, arcoíris; clase 4, un color. El arcoíris da una vuelta en 0,51 s con cualquier velocidad. |
| 0x0E | 21, color de pantalla | Un solo color para todas las teclas: `0E rojo verde azul 0 0 0 suma`. |

- **0x0F, tecla por tecla, no funciona en este teclado.** GearHub solo la usa si el byte 11 de GET_INFOR es 1, y aquí es 0. La 2.0.0 y la 2.0.1 la enviaban igualmente, y en el teclado no se veía lo que enseñaba la ventana. Está retirada.
- **Otras vías descartadas.** 0x0C repetido desgasta la memoria del teclado. En el firmware hermano 2949 v408, ejecutado en un intérprete, borra y graba la memoria varias veces por imagen aunque no se mande la marca final, y el modo 13 dibuja la imagen quieta con cualquier opción y clase de color probadas. 0xE8 solo existe en un firmware modificado. El teclado no expone LampArray de Windows.
- **Firmware oficial del X68MAX.** El 29 de diciembre de 2026 se descargó del servidor del fabricante `2755_v504` (53.765 bytes; descomprimido, 129.312, SHA256 `d9044605e2b5b944…`). Es un Attack Shark con el mismo chip y casi la misma versión. Solo se leyó en el PC y no se distribuye aquí. En él, 0x0F sale sin hacer nada. 0x0C junta la imagen en memoria temporal y, al completarla, borra y graba 2 KB de la permanente. El modo 13 lee la imagen de ahí y la dibuja quieta, sin mezclar ningún efecto. Los otros modos no leen la imagen. Es otro modelo, así que en el R82 HE es una inferencia, que coincide con lo medido en él.
- **No hay firmware oficial publicado del R82 HE.** El servidor contesta que no existe para el ID 2844. No instalar otro: no habría copia para recuperarlo.
- **Movimiento.** Los colores usan 0x0E y las figuras, 0x0D con las opciones 0 a 2. Se calculan en `MotionSource.cs`.
- **Lo que se teclea.** Once movimientos siguen las teclas. Windows avisa a la aplicación (Raw Input) solo mientras uno de ellos está puesto en el teclado, y solo cuentan las del R82 HE. `KeyPresses.cs` guarda en memoria el sitio de la tecla unos segundos: ni texto ni archivos. Una columna se llena siempre desde abajo, así que no se puede apagar una tecla suelta: **Apagar al pulsar** baja la columna justo hasta la tecla, y se apagan ella y las de encima.
- **WASD siempre encendidas.** Opción de las figuras por columnas (opción 0) y desde la izquierda (opción 2). `Protocol.KeepWasd` sube las alturas lo mínimo para que W, A, S y D no se apaguen. Quedan también las de debajo, o las de su izquierda. El color es el mismo que el del resto: el canal no admite dos.
- **Límite de destellos.** Lo que cambia todo el teclado a la vez no pasa de tres cambios por segundo, tampoco al teclear rápido o con música.
- **Si algo falla.** El modo que hay que devolver se guarda antes en `en-vivo.json`. Al desconectar el cable espera y sigue cuando vuelve. Cada 3 segundos pregunta el modo: si elegiste otro efecto con el teclado, se detiene y lo respeta. Tras un cierre de golpe ofrece **Recuperar la luz**.
- **Sonido y pantalla.** El sonido se toma de la salida del PC con WASAPI, no del micrófono. La pantalla se reduce a unos 60 píxeles de ancho. Nada se guarda ni sale del PC.

## Pulsación y función de las teclas

Las posiciones son las mismas que las del color. Las distancias van en pasos de 0,005 mm, según 0xE6, que en este teclado contesta `E6 AA 01`. Formato según GearHub, comparado con [Sharkfin](https://github.com/dniminenn/sharkfin) y [monsgeek-akko-linux](https://github.com/echtzeit-solutions/monsgeek-akko-linux). No se copió código.

| Orden | Uso |
|---|---|
| 0xE5 | Lee una columna de ajustes: `E5 columna 1 página`. La respuesta son 64 bytes sin cabecera. |
| 0x65 | Escribe una columna entera en páginas de 56 bytes: `65 columna 1 página última 0 0 suma`. Solo la última página de todo el cambio lleva la marca que guarda. La columna 9 va tecla por tecla: `65 9 0 posición última 0 0 suma` y la pareja. |
| 0x8A | Lee qué hacen las teclas: `8A perfil 255 página capa`. Cuatro bytes por posición, ocho páginas. |
| 0x0A | Cambia una tecla: `0A perfil posición 0 0 última capa suma` y sus cuatro bytes. |

- **Columnas.** 0 activación, 1 soltar, 2 y 3 Rapid Trigger al pulsar y al soltar, 6 zona del fondo, 251 zona de arriba, 7 función, 5 tiempo para contar como mantenida (centésimas de segundo) y 9 pareja de SnapKey (posición de la otra tecla, 255 ninguna). Se escriben esas nueve. 4 y 252 solo se leen.
- **Función, columna 7.** El bit alto es Rapid Trigger. Los bajos: 0 normal, 2 varias acciones según el recorrido (DKS), 3 dos funciones (Mod-Tap), 4 se queda pulsada, 5 se repite, 7 SnapKey. La aplicación pone 0, 3, 4, 5 y 7, y no cambia una tecla que tenga la 2.
- **Capas.** Con dos funciones, la capa 0 es lo que hace al mantenerla y la 1, al tocarla. Coinciden Sharkfin, hallboard y el firmware X68MAX v504, de la misma familia: al pasar el tiempo pulsa la capa 0 (0x08010B08) y, si se suelta antes, la 1. Las demás funciones usan la 0.
- **SnapKey.** Las dos teclas llevan la función 7 y se nombran entre sí. En ese firmware, un bloque en la columna 9 guarda solo el primer byte de cada página, en las posiciones 0, 1 y 2. En el teclado leído son justo las que tenían valores sueltos (0, 0 y 10), sin efecto porque no usan SnapKey.
- **Acciones.** `0 0 tecla 0`, una tecla; `0 224 6 0`, Ctrl + C; `0 224 225 41`, Ctrl + Shift + Esc; `3 0 bajo alto`, sonido y PC; `0 0 0 0`, nada; `10 1 0 0`, Fn.
- **Leído en un teclado real, solo con consultas.** El 28 de diciembre, 73 teclas a 0,59 mm y WASD a 0,45 mm con Rapid Trigger 0,15. Q, Ctrl izquierdo y Espacio, a 0,50 mm. SnapKey en A y D. Las 80 teclas hacen lo de fábrica en el perfil 1, y las otras capas están vacías. El 29, después de guardar desde la aplicación, WASD a 0,30 mm y Q a 1 mm.
- **Dos copias.** `teclas-perfil-N.json` guarda la pulsación y SnapKey, y `acciones-perfil-N.json`, lo que hace cada tecla, su función y su tiempo. Cada pestaña recupera solo lo suyo. El formato `acciones-1`, de antes de la 3.3.0, se completa con lo que haya en el teclado.
- **Al guardar.** Se lee dos veces, se compara con lo que se enseñó, se copia en disco, se escribe una vez sin reintentos y se vuelve a leer todo. Si no coincide, avisa y conserva la copia.

## Macros, Fn, perfiles y frecuencia

Formatos según GearHub, contrastados con el firmware X68MAX v504 y con lecturas de un teclado real. **Ninguna de estas escrituras se ha hecho todavía en el teclado real.**

| Orden | Uso |
|---|---|
| 0x83 / 0x03 | Lee y pone la frecuencia: `03 0 valor`. 0 a 6 son 8000, 4000, 2000, 1000, 500, 250 y 125 por segundo. Es común a los perfiles. |
| 0x84 / 0x04 | Lee y pone el perfil, de 0 a 3. |
| 0x89 | Opciones. Byte 1, sistema (0 es Windows). Byte 2, qué juego de Fn se usa, 0 o 1. |
| 0x90 / 0x10 | Fn. Lee con `90 sistema juego 255 página`. Cambia una tecla con `10 sistema juego posición 0 0 0 suma` y sus cuatro bytes, y la guarda al recibirla. |
| 0x8B / 0x0B | Macros. Lee con `8B macro/2 (macro%2)×4+página`. Escribe con `0B macro bloque 56 última 0 0 suma`, siempre cinco bloques. |

- **Lectura de macros.** Cada consulta abarca 512 bytes, dos macros. GearHub no lo tiene en cuenta.
- **Formato de una macro.** Dos bytes con las veces y después los pasos: `código, pulsada × 128 + espera` si la espera es de 1 a 127 ms, o `código, pulsada × 128, espera en dos bytes`. Códigos 4 a 231, teclas; 240 a 244, botones del mouse. La aplicación admite 250 bytes y exige que todo lo que se pulsa se suelte.
- **Acciones nuevas.** `9 modo macro 0`, una macro, con modo 0 las veces puestas, 1 hasta volver a pulsar y 2 mientras se mantiene. `2 129 0 0`, apagar; `2 130 0 0`, suspender. `8 0 3 0`, siguiente perfil. `0 224 226 104+n`, Ctrl + Alt + F13 a F24, para abrir programas.
- **Mouse en una tecla.** `1 0 240 0` a `1 0 244 0`, clic izquierdo, derecho, central, atrás y adelante; `1 0 245 1` y `1 0 245 255`, rueda arriba y abajo. Está en GearHub y en los firmwares gemelos analizados. Mover el puntero, `246` y `247`, no se ofrece.
- **Símbolos.** El teclado solo envía teclas: qué símbolo sale lo decide el idioma de Windows. La aplicación lo pregunta a Windows y prepara la combinación. En español latinoamericano, `0 230 20 0`, Alt Gr + Q, es la arroba.
- **Macro que se repite.** Visto en los firmwares gemelos 2949 V0408 y X68 MAX V0504, leídos en la PC; en el R82 HE es una inferencia. Con modo 2 el teclado repite la macro mientras se mantiene la tecla, y al soltarla la corta y suelta lo que estuviera pulsado. Solo corre una macro a la vez. El primer paso sale enseguida, así que la espera contra repeticiones sin querer va después de la primera pulsación. Al llenarse los 250 bytes, la macro vuelve a empezar, con su espera: unos 7 segundos a 8 veces por segundo. Repetir solo lee la memoria, no la gasta.
- **Qué es común.** En ese firmware el perfil, la frecuencia, el modo de luz y el juego de Fn están en una sola estructura, así que luces, Fn y macros valen para los cuatro perfiles. En el R82 HE es una inferencia. Por eso, al pasar a otro perfil, con la aplicación o con una tecla, la copia de la luz solo pasa a él si se lee justo lo último que puso la aplicación. Si no, las luces se bloquean hasta volver.
- **Perfil cambiado con una tecla.** Lo que quedaba sin guardar era para el otro perfil: se descarta y se avisa. Antes de escribir los ajustes de las teclas se vuelve a preguntar el perfil.
- **Desgaste.** Guardar una macro borra y graba 2 KB, las ocho juntas. Cada tecla de Fn y cada cambio de perfil o de frecuencia también se guardan. No sirven para nada que se repita solo.
- **Fn de fábrica, leído.** Esc restablece el teclado `10 2`, Win bloquea la tecla Win `10 3`, Tab `10 4` (sin confirmar), Retroceso ahorro de energía `10 12`; F1 a F12, brillo, calculadora, navegador y sonido; las flechas, `\` y Supr, luces `13 …`. En el modo Mac la aplicación no cambia Fn.
- **Leído en un teclado real el 29 de diciembre.** Perfil 1, 4000 Hz, Windows, juego de Fn 0 igual al de fábrica. Macros 1 y 2 con los ejemplos «abc» y «123», cinco veces; el resto, vacías.

## Efectos del teclado

La orden 0x07 lleva siete números: efecto, 4 menos la velocidad, brillo de 0 a 4, opción × 16 más la clase de color (8 arcoíris, 7 un color), y el color en rojo, verde y azul. El blanco se envía como `250 255 250`, igual que GearHub. El teclado los dibuja solo y los guarda.

| Con movimiento | Al pulsar una tecla | Sin movimiento o con el PC |
|---|---|---|
| 4 Onda, 15 Onda circular, 9 Convergencia, 11 Caleidoscopio, 16 Mosaico, 12 Barrido, 10 Curva, 7 Serpiente, 18 Meteoros, 17 Nieve, 6 Estrellas, 2 Respiración, 3 Ciclo de colores | 5 Ondas, 8 Rastro, 14 Rayo, 19 Apagar | 1 Luz fija, 13 imagen guardada, 21 color de pantalla, 22 música |

Los números, las opciones y los límites salen del módulo del R82HE de GearHub. Los nombres son de EITO RGB. La vista previa usa tiempos, orden y colores medidos al ejecutar en un intérprete el firmware 2949 v408, de otro teclado de la familia. En las ondas la diferencia media con lo medido es de 5 % o menos. No es el firmware del R82: allí las clases 7 y 8 están al revés.

## Color y luz

Los LED toman cada número como cantidad de luz. La pantalla aplica una curva y un número bajo apenas se ve. Por eso, con los mismos números, #ff182e salía rosado y #ffe768 casi blanco en las teclas. En la foto de la primera prueba, la saturación mediana de lo iluminado fue 0,45, frente a 0,65–0,89 en las seis fotos con el efecto propio del teclado. El cálculo con LED lineales da esos mismos tonos pastel. Con la conversión, ya se ven coloridos.

- **Al aplicar**, cada canal pasa a `255 × (c / 255)^2,2`. **Al leer** se hace lo contrario. Son `toLight` y `fromLight`, en `motor.js`, y las usan la aplicación y el editor web. En la ida y vuelta un valor cambia como mucho 1 de 255.
- **Archivos.** Los diseños guardan colores de pantalla y su formato no cambia. Los respaldos guardan los bytes del teclado, sin convertir.
- **Límite.** 2,2 es la curva habitual de una pantalla. Los LED no se han medido con instrumentos y no se corrige su balance de blancos.

## Aplicación de Windows

- **Lista cerrada.** `Protocol.cs` solo admite las consultas conocidas, los bloques de los patrones 2 a 5, los modos que GearHub declara para el R82 HE, los informes 0x0D y 0x0E, nueve columnas de 0x65 con valores posibles, 0x0A para las 80 teclas en las capas 0 y 1, 0x10 para esas teclas con Fn, y macros, perfil y frecuencia con valores válidos. Una conexión abierta para una cosa no puede hacer la otra. El patrón 1 no se puede escribir. La interfaz pide operaciones por su nombre y no puede enviar informes.
- **Identidad.** Primero compara los descriptores de Windows sin pedir acceso al dispositivo. Después exige ID 2844 y V0507. Si algo no coincide, solo queda el editor.
- **Acceso.** Intenta abrir la interfaz sin compartir. En este PC no fue posible, porque otro programa la mantiene abierta, y usa el modo compartido. La interferencia se detecta por respuestas que no corresponden y por lecturas dobles.
- **Permiso.** Guardar una imagen y volver a la luz de antes necesitan una confirmación de un solo uso, válida cinco minutos y ligada al estado leído. Si el teclado cambió entre tanto, se cancela sin escribir. Poner un efecto, mostrar una imagen que ya está guardada y empezar la luz en vivo se hacen con un clic en su botón, porque solo cambian el modo. No hay reintentos.
- **Respaldo.** Se escribe en disco y se relee antes del primer cambio. El formato `eito-r82-2844-0507/2` guarda el modo de antes y, de cada patrón que se cambia, lo que tenía y lo que se puso. También abre los del formato `/1`, del editor web y de la 1.1.0. Pasa al historial solo cuando la vuelta se ha comprobado. La luz en vivo guarda aparte, en `en-vivo.json`, el modo que tiene que devolver.
- **Patrón 1.** Se puede mostrar y copiar al editor, pero nunca se escribe. Las cinco imágenes se leen dos veces antes y después de guardar. Si cambió alguna que no tocaba, avisa.
- **Interrupciones.** Una imagen a medias se reconoce bloque a bloque como propia y se puede deshacer al volver a conectar. Si después se eligió otro efecto con el teclado o GearHub, se puede conservar y deshacer solo las imágenes.
- **Cambiar de imagen.** Al guardar encima de una imagen propia, primero devuelve la que había, la comprueba y después escribe la nueva. Cada imagen guardada es una escritura persistente: sirve para cambiar de diseño, no para animar.

## Comprobado en un teclado real

Todo se hizo con un solo R82 HE por cable. El resto se ha probado con un teclado simulado, que imita estas órdenes.

| Qué | Resultado |
|---|---|
| Leer luz, imágenes, pulsación, teclas, Fn, macros, perfil y frecuencia | Correcto. Leerlo todo tarda unos 5 segundos. |
| Guardar una imagen de 80 teclas y volver a la luz de antes | Unos 12 segundos cada una. Los 378 bytes quedaron exactos y el patrón 1 no cambió. |
| Cerrar la aplicación con la imagen puesta | La imagen sigue y el respaldo permite volver. |
| Efectos del teclado y Música | Se ven como en la ventana. |
| Guardar la pulsación de varias teclas | Releído al día siguiente con el motor: quedó lo que se guardó. |
| Movimiento, Pantalla, SnapKey, dos funciones, Fn, símbolos, mouse en una tecla, macros, perfiles, frecuencia, apagar y abrir programas desde una tecla | **Falta comprobarlo en el teclado real.** |

Si algo no coincide, no insistas. Conserva `%LOCALAPPDATA%\EITO RGB\Respaldos` y lee el aviso. `python Diagnostico.py --consultar` lee el teclado sin cambiarlo.

## Prueba manual estática opcional con el editor web

La aplicación de Windows hace estos pasos por ti. Usa una de las dos herramientas cada vez, porque cada una guarda su propio respaldo.

1. Cierra GearHub y otros controladores. Abre `RGB.html` desde esta carpeta con Chrome o Edge. Abre **Teclado USB → Consultar R82 HE** y selecciona la interfaz del R82 HE. **Leer patrón 1** carga la imagen guardada en el editor, aunque el efecto activo sea otro. Puedes deshacer esa lectura en pantalla.
2. Para ensayar en la vista previa, pulsa **Volver al diseño inicial**. Ajusta el fondo y pulsa **Pausar** cuando te guste. Guarda ese perfil animado. Pulsa **Fijar imagen → Guardar como** y ponle otro nombre. Para distinguir orientación y posiciones se pueden pintar Esc y la flecha derecha con colores opuestos.
3. **Aplicar imagen fija** es experimental y requiere confirmación. Guarda datos en el teclado. Solo se permite cuando el patrón 5 está a cero e inactivo, hay un modo recuperable y el diseño de 80 teclas se ha guardado. El programa comprueba el estado dos veces, guarda la copia local y solicita una descarga antes de escribir. No desconectes el cable durante la operación. Comprueba visualmente las teclas y el aviso de verificación.
4. **Restaurar iluminación** recupera el modo previo y vacía el patrón 5 como estaba. Vuelve a leer ambos. Cerrar el navegador no revierte el cambio. Si se cerró, abre el mismo archivo con el mismo perfil del navegador, consulta de nuevo y restaura. Si se perdió el almacenamiento del navegador, usa **Abrir respaldo** con tu propio `EITO-respaldo-iluminacion.json`, selecciona el mismo teclado y consulta. El respaldo cubre la iluminación intervenida, no todo el teclado. No se guardan identificadores únicos.
5. Si hay un error, no insistas con escrituras. Conserva el respaldo y vuelve a consultar el mismo teclado y perfil. Si la imagen o el modo difieren tanto del estado anterior como del esperado, se bloquea la recuperación automática para evitar sobrescribir otros cambios. Revisa esos valores en GearHub antes de continuar. Una interrupción puede requerir recuperación manual. El comportamiento al reconectar no se ha comprobado.

### Implementación y pruebas del editor web

`usb.js` usa [WebHID](https://developer.chrome.com/docs/capabilities/hid) solo desde acciones manuales. El patrón 5 corresponde al índice 4. Las lecturas de imagen son seis páginas sin eco de 64 bytes, de las que se usan 378. El guardado estático 0x0C emplea seis bloques de 56 y uno de 42, con marca final solo en el último. El modo personalizado 13 se selecciona con 0x07, opción 0x40 y suma en el byte 8. La restauración conserva los siete parámetros originales. Hay pausas entre operaciones, sin reintentos de escritura. Ni el temporizador del editor ni la carga de perfiles llaman a funciones de escritura.

En PowerShell, desde la raíz del repositorio, `python .\Probar.py` usa Python, Playwright y Chrome con un dispositivo simulado. Se probaron los cuatro efectos, edición, pausa, deshacer, perfiles al recargar, importación v1, exportación v2, archivo inválido, ID incorrecto, fallo de lectura, patrón ocupado, cambio de perfil, lectura del patrón 1, aplicación y restauración desde archivo. En una medición separada de Chrome se observaron 22 dibujos en 2,05 s con la onda y cero en 400 ms en pausa. No se midieron latencia de juego, consumo con OBS ni escritura real mediante WebHID.

