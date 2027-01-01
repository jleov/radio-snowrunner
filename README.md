# Radio de auto para SnowRunner y otros juegos

Una radio de auto que se ve encima del juego, en español. Nació para SnowRunner y funciona también con Euro Truck Simulator 2, American Truck Simulator, casi cualquier otro juego o sin ninguno. Trae radios de Paraguay y se le puede agregar cualquier otra, además de YouTube Music y Spotify.

![La radio](captura.png)

## Descargar

**[Descargar RadioSnowRunner.zip](https://github.com/jleov/radio-snowrunner/raw/main/descarga/RadioSnowRunner.zip)** (Windows 10 u 11)

1. Descomprimí toda la carpeta donde quieras, no dentro del juego.
2. Abrí `RadioSnowRunner.exe` y después el juego.
3. Si Windows avisa que no conoce el programa: **Más información** y **Ejecutar de todas formas**.

Para tener lo último: **Ajustes** y **Buscar actualizaciones**. Tus radios y tu cuenta se conservan.

## Qué hace

- 10 botones para guardar tus radios, como en un auto: tocás para escuchar y mantenés apretado para guardar.
- En SnowRunner, adentro de la cabina se escucha fuerte; en tercera persona, más bajo y apagado, como si saliera del camión. Detecta la cámara sola. En los demás juegos el sonido es normal, hasta que se calibre cada uno.
- Busca y pone temas de YouTube Music, y también tus listas si iniciás sesión.
- YouTube con video: se ve en la radio, en chiquito al achicarla o en pantalla completa.
- Botón para apagar la radio.
- Bloqueador de anuncios opcional para YouTube, desactivado de fábrica. Al activarlo se descarga [uBlock Origin Lite](https://github.com/uBlockOrigin/uBOL-home) (licencia GPLv3, de Raymond Hill) de su página oficial.
- Seis temas de colores (Ajustes → Cambiar tema). Para crear otro: `ui/temas.css`.
- Lista al costado: lo que sonó, lo que suena y lo que sigue (en Spotify, lo que sonó).
- Barra de tiempo en YouTube Music y Spotify, para adelantar o retroceder la canción.
- Mientras jugás queda chica y transparente en una esquina.

| Tecla | Acción |
|---|---|
| F9, o LB + RB | Agrandar o achicar la radio |
| F6 / F8 | Anterior / siguiente |
| F7 | Pausa |
| F10 | Radio, YouTube Music o Spotify |
| RePág / AvPág | Volumen |
| F11 | Cambiar a mano entre cabina y afuera |

Esas son las teclas en SnowRunner. **En otros juegos van con Ctrl** (Ctrl + F9, Ctrl + F7...), para no chocar con las del juego. Sin juego, Ctrl + F9 agranda y achica la radio. LB + RB se mantiene apretado 1 segundo.

Si en un juego no se ve la radio, ponelo en pantalla completa sin bordes o en ventana.

No modifica los archivos de ningún juego. En SnowRunner lee de la memoria qué cámara estás usando, sin escribir nada. De los demás solo mira el nombre del programa y si ocupa la pantalla.

## Tu cuenta

La contraseña de YouTube Music se escribe en la página de Google: la radio no la guarda. La sesión queda en la carpeta `datos` de tu PC. No compartas esa carpeta.

## Mejorarlo

Podés copiar este proyecto y hacer tu propia versión (botón **Fork**). Para compilar no hace falta instalar nada, alcanza con Windows:

```powershell
powershell -ExecutionPolicy Bypass -File compilar.ps1
```

El programa queda en `dist`. En tu copia, cambiá la dirección de `Actualizar.cs` por la tuya.

- `RadioAuto.cs`: ventanas, teclas y servidor local
- `Juegos.cs`: reconoce qué juego está abierto
- `Camara.cs`: detección de la cámara en SnowRunner
- `Audio.cs`: volumen de Spotify
- `Actualizar.cs`: actualizaciones
- `ui/`: pantalla de la radio y sonido de cabina

Licencia [MIT](LICENSE). Las DLL de `lib` son de Microsoft y tienen [su propia licencia](lib/LICENCIA-WebView2.txt). Proyecto de aficionados, sin relación con los creadores de SnowRunner, YouTube ni Spotify.
