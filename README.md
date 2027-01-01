# Radio de auto para SnowRunner

Una radio de auto que se ve encima de SnowRunner, en español. Trae radios de Paraguay y se le puede agregar cualquier otra, además de YouTube Music y Spotify.

![La radio](captura.png)

## Descargar

**[Descargar RadioSnowRunner.zip](https://github.com/jleov/radio-snowrunner/raw/main/descarga/RadioSnowRunner.zip)** (Windows 10 u 11)

1. Descomprimí toda la carpeta donde quieras, no dentro del juego.
2. Abrí `RadioSnowRunner.exe` y después el juego.
3. Si Windows avisa que no conoce el programa: **Más información** y **Ejecutar de todas formas**.

Para tener lo último: **Ajustes** y **Buscar actualizaciones**. Tus radios y tu cuenta se conservan.

## Qué hace

- 10 botones para guardar tus radios, como en un auto: tocás para escuchar y mantenés apretado para guardar.
- Adentro de la cabina se escucha fuerte; en tercera persona, más bajo y apagado, como si saliera del camión. Detecta la cámara sola.
- Busca y pone temas de YouTube Music, y también tus listas si iniciás sesión.
- Mientras jugás queda chica y transparente en una esquina.

| Tecla | Acción |
|---|---|
| F9, o LB + RB | Agrandar o achicar la radio |
| F6 / F8 | Anterior / siguiente |
| F7 | Pausa |
| F10 | Radio, YouTube Music o Spotify |
| RePág / AvPág | Volumen |
| F11 | Cambiar a mano entre cabina y afuera |

No modifica los archivos del juego. Para saber qué cámara estás usando solo lee ese dato de la memoria del juego, sin escribir nada.

## Tu cuenta

La contraseña de YouTube Music se escribe en la página de Google: la radio no la guarda. La sesión queda en la carpeta `datos` de tu PC. No compartas esa carpeta.

## Mejorarlo

Podés copiar este proyecto y hacer tu propia versión (botón **Fork**). Para compilar no hace falta instalar nada, alcanza con Windows:

```powershell
powershell -ExecutionPolicy Bypass -File compilar.ps1
```

El programa queda en `dist`. En tu copia, cambiá la dirección de `Actualizar.cs` por la tuya.

- `RadioAuto.cs`: ventanas, teclas y servidor local
- `Camara.cs`: detección de la cámara
- `Audio.cs`: volumen de Spotify
- `Actualizar.cs`: actualizaciones
- `ui/`: pantalla de la radio y sonido de cabina

Licencia [MIT](LICENSE). Las DLL de `lib` son de Microsoft y tienen [su propia licencia](lib/LICENCIA-WebView2.txt). Proyecto de aficionados, sin relación con los creadores de SnowRunner, YouTube ni Spotify.
