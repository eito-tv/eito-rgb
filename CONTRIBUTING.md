# Cómo ayudar

Gracias por asomarte. Lo que más falta hace no es código.

## Si tienes un Attack Shark R82 HE

Prueba una función de las que dicen «Falta» en [la tabla del README](README.md#qué-se-ha-probado-de-verdad) y [cuéntalo en un aviso](https://github.com/eito-tv/eito-rgb/issues/new/choose). Empieza por algo pequeño, como una sola tecla, y usa **Volver a como estaban** si no te gusta. Sirve igual si salió bien o mal.

## Si tienes otro teclado parecido

Con el teclado por cable y GearHub cerrado, esto enseña qué modelo es, sin cambiar nada:

```powershell
powershell -ExecutionPolicy Bypass -File .\Detectar-R82.ps1
```

Está hecho para el R82 HE, así que con otro dirá que no coincide. Abre un aviso con la marca, el modelo y la página con la que se configura.

## Si programas

```powershell
powershell -ExecutionPolicy Bypass -File .\windows\Compilar.ps1   # prueba el motor y compila
python .\windows\Pruebas\e2e.py                                   # prueba la ventana, siempre con el simulador
python .\windows\Pruebas\capturas.py                              # rehace las imágenes si cambió el aspecto
```

Las dos últimas necesitan `pip install playwright pillow` y Microsoft Edge.

- **El teclado de los demás no es un banco de pruebas.** Una orden nueva entra en la lista de `Protocol.cs` solo si se sabe qué hace, con su copia, su relectura y sus pruebas. Nada de órdenes repetidas que desgasten la memoria.
- **Fuera de alcance:** instalar firmware y cambiar la calibración.
- El código y la interfaz están en español. Las palabras de la ventana las tiene que entender alguien que nunca ha oído «actuación» o «polling rate».
- No subas números de serie, rutas USB completas ni archivos del fabricante.

Escribe en español o en inglés, como prefieras. *English is welcome.*
