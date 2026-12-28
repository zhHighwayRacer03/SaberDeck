[English](README.md) · [Deutsch](README.de.md) · [Français](README.fr.md) · **Español** · [日本語](README.ja.md) · [한국어](README.ko.md)

<p align="center"><img src="docs/SaberDeck-social-preview.png" width="640" alt="SaberDeck – Control OBS Studio from inside Beat Saber"></p>
<p align="center"><img src="docs/SaberDeck-icon.png" width="96" alt="SaberDeck icon"></p>
<p align="center"><sub>Icono: diseñado por zhHighwayRacer03 con <a href="https://www.canva.com">Canva</a>.</sub></p>

# SaberDeck

[![release](https://img.shields.io/github/v/release/zhHighwayRacer03/SaberDeck?label=release&color=orange)](https://github.com/zhHighwayRacer03/SaberDeck/releases/latest) [![downloads](https://img.shields.io/github/downloads/zhHighwayRacer03/SaberDeck/total?label=downloads)](https://github.com/zhHighwayRacer03/SaberDeck/releases) [![License](https://img.shields.io/badge/License-SaberDeck%20License-green)](LICENSE) [![Beat Saber](https://img.shields.io/badge/Beat%20Saber-1.40.x%20%7C%201.42.x-blue)](#)

**Controla OBS Studio desde Beat Saber con tus mandos de VR**: escenas, audio, fuentes, stream y grabación, acciones
rápidas y modo privacidad, sin quitarte el visor.

> ⚠️ **1.2.0** – probado en Beat Saber 1.40.8 (también 1.42.3) con OBS 33.0.3 (un PC, y OBS en un segundo PC de la red local) y
> Streamer.bot, ver [resultados de pruebas](docs/TESTING.md). Aún no probado durante un directo público real.
> Úsalo bajo tu responsabilidad.

**Descarga:** [última versión](https://github.com/zhHighwayRacer03/SaberDeck/releases/latest)

| | |
|---|---|
| Versión | 1.2.0 |
| Juego | Beat Saber **1.40.0 – 1.40.8** y **1.42.0 – 1.42.3** (PC VR, Steam/BSManager) – probado en 1.40.0, 1.40.8 y 1.42.3, otras versiones sin probar |
| OBS | OBS Studio 28+ con el servidor integrado **obs-websocket 5.x** |
| Requiere | BSIPA 4.3+, BeatSaberMarkupLanguage 1.12+, SiraUtil 3.2+ |
| Licencia | SaberDeck License (código visible, no comercial) |

## Funciones

**Menú principal → Mods → SaberDeck**, pestañas en dos filas:

- **Panel** – conexión, versión de OBS, escena actual, stream (LIVE + duración), grabación, estadísticas
  (FPS, CPU, bitrate, fotogramas omitidos – solo se piden mientras está visible).
- **Rápidas** – tus acciones rápidas favoritas como botones grandes con su estado (p. ej. «silenciado», «REC») y el
  modo privacidad.
- **Escenas** – todas las escenas de OBS, cambio con el mando (éxito solo tras la confirmación de OBS).
  **Modo estudio**: escena de vista previa y transición.
- **Audio** – silenciar y volumen (dB) de cada entrada; **Fuentes** – mostrar/ocultar, también dentro de grupos.
  Filtro «Ver: escena / todo»: solo lo que usa la escena actual (más los dispositivos de audio globales) o todo.
- **Salidas** – stream, grabación (pausa/reanudar), búfer de repetición (guardar), cámara virtual. Iniciar/detener el
  stream y detener una grabación siempre piden confirmación.
- **Acciones** – acciones rápidas de hasta 10 pasos: cambiar escena, silenciar, visibilidad de fuente, grabación, stream,
  búfer de repetición, cámara virtual, esperar (0,1–60 s). Cada paso se comprueba con OBS; la acción se detiene en el
  primer paso que falla. Las acciones que inician/detienen el stream o una grabación siempre piden confirmación.
  Sin scripts ni comandos de shell.
  **Modo privacidad**: cambia a la escena elegida, silencia/oculta lo que hayas indicado y restaura exactamente eso
  después (no garantiza ocultar todo el contenido privado, solo lo que configures).
- **Automatización** (desactivada por defecto) – «cuando empieza la canción / pausa / continúa / superada / fallada /
  abandonada → ejecutar una acción rápida», con modo de prueba. Para lógica de chat o más compleja, BeatSaberPlus Chat
  Integrations es la mejor herramienta.
- **Panel y HUD** – panel del menú de pausa (estado, privacidad, favoritos) y HUD de estado opcional en las canciones
  (LIVE/REC/privacidad/OBS, opcional FPS/CPU/fotogramas omitidos/bitrate). Se pueden mover (icono de candado),
  opcionalmente también en el menú principal; se muestran solo en pausa o durante toda la canción; visibles **solo en el
  visor** (no en la ventana de escritorio, Camera2 ni el stream), solo en el stream, o en ambos.
- **Novedades en 1.2:**
  - **Micrófono principal** en los ajustes: el HUD muestra su nivel; el HUD y el panel de pausa muestran «MIC silenciado» cuando está silenciado.
  - **Botones de actualizar** en Audio y Fuentes (Escenas ya tenía uno) – recarga todo desde OBS.
  - El HUD, el panel y el menú cambian de idioma al instante (también tras una canción); la lista de ajustes mantiene su posición.
  - Corrección: un paso de stream en modo **alternar** ahora inicia el stream si estás desconectado.
- **Novedades en 1.1:**
  - **Nivel del micrófono** en el HUD (opcional): barra en directo con pico en dB, entrada seleccionable, «silenciado»
    si está silenciado.
  - **Avisos del stream** en el HUD mientras emites: fotogramas omitidos, red saturada, reconexión. Vibración de los
    mandos opcional (desactivada por defecto, con botón de prueba).
  - **Capítulo por canción** (desactivado por defecto): una marca de capítulo al empezar cada canción (canción,
    artista, mapper, modo, dificultad, duración) y al final (tiempo jugado / duración). Solo si OBS graba en
    Hybrid MP4/MOV – SaberDeck comprueba primero el formato y, si no, sigue desactivado.
  - **Pasos de filtro y multimedia** para acciones rápidas: activar/desactivar un filtro de fuente, reproducir/pausar/
    detener/reiniciar una fuente multimedia, ambos elegidos de una lista.
  - **Mapas de 360° / 90°:** el panel de pausa y el HUD giran suavemente con la dirección de juego, como el HUD del
    juego (opción, activada por defecto).
- **Streamer.bot** (opcional, desactivado por defecto) – un paso de una acción rápida puede ejecutar una acción de
  Streamer.bot, y Streamer.bot puede ejecutar tus acciones rápidas o cambiar el modo privado (solo si lo permites).
  Ver [Streamer.bot](#streamerbot).
- **Ajustes** – perfiles de OBS (p. ej. «PC» y «Portátil», cada uno con su contraseña cifrada), host, puerto, contraseña,
  probar/conectar/desconectar, conexión automática (desactivada por defecto), reconexión automática, idioma,
  interruptor general para desactivar SaberDeck.
- **Acerca de** – versión, enlaces a GitHub, Discord (soporte y comunidad), Twitch, Ko-fi y Linktree.

En Beat Saber, **Ajustes → Mod Settings → SaberDeck** muestra la misma página Acerca de y el interruptor para activar o
desactivar el mod, siempre en el idioma del juego.

Además: conexión robusta (tiempos de espera, reconexión 1–30 s, sin reintentos tras una contraseña incorrecta, datos
desactualizados marcados, acciones bloqueadas mientras OBS no responde). SaberDeck nunca inicia ni detiene tu stream o
grabación por su cuenta.

**Idiomas:** exactamente los de Beat Saber – English, Deutsch, Français, Español, 日本語, 한국어 – siguiendo el idioma
del juego. Las traducciones fr/es/ja/ko se crearon con IA y aún no las han revisado hablantes nativos
([detalles](docs/LANGUAGES.md)).

Solo por diversión: **UwU English** y **Pirate English** – solo se eligen a mano en Ajustes → Idioma, nunca
automáticamente.

## Instalación

1. Instala las dependencias con tu gestor de mods (BSManager / ModAssistant): **BSIPA, BeatSaberMarkupLanguage, SiraUtil**.
2. Cierra Beat Saber.
3. Descarga el ZIP de tu versión del juego – `SaberDeck-1.2.0-bs1.40.0-to-1.40.8.zip` o `SaberDeck-1.2.0-bs1.42.0-to-1.42.3.zip` – desde las [versiones](https://github.com/zhHighwayRacer03/SaberDeck/releases/latest) y extráelo en tu carpeta de
   Beat Saber (`SaberDeck.dll` va en `Plugins`).
4. Inicia el juego → menú principal → **Mods** (izquierda) → **SaberDeck**.

## Configurar OBS

1. OBS → *Herramientas → Configuración del servidor WebSocket* → **Habilitar servidor WebSocket**, puerto **4455**,
   **Habilitar autenticación**.
2. En SaberDeck → *Ajustes*: host `127.0.0.1` (mismo PC) y puerto `4455`, activar *Usar contraseña*.
3. Contraseña: en OBS *Mostrar información de conexión → Copiar* junto a la contraseña, luego en VR **Cambiar** junto a
   *Contraseña* → **Pegar** → **Aplicar**. Solo se muestra como `***` y no se puede copiar de vuelta.
4. **Probar** y después **Conectar**.

OBS en otro PC de la red local: introduce su IP local (p. ej. `192.168.1.20`) y permite el puerto TCP 4455 en su firewall
de Windows solo para redes privadas. **No hace falta ni se recomienda redirigir puertos ni exponerlo públicamente.**

### Alternativa: contraseña en un archivo

Con el juego cerrado, crea `<Beat Saber>\UserData\SaberDeck\SaberDeck.secrets.json` con:

```json
{ "obsPasswordPlain": "tu-contraseña-de-obs" }
```

En el siguiente inicio SaberDeck la cifra (para el perfil activo) para tu usuario de Windows (DPAPI) y elimina el texto
sin cifrar.

## Configuración

| Archivo | Contenido |
|---|---|
| `UserData\SaberDeck\SaberDeck.json` | ajustes, perfiles (host/puerto), acciones, automatizaciones – sin secretos, se puede compartir |
| `UserData\SaberDeck\SaberDeck.secrets.json` | contraseñas de OBS cifradas, una por perfil (solo válidas para tu usuario de Windows en este PC) |

Los archivos de configuración no válidos se guardan como `SaberDeck.json.invalid-<fecha>` y se sustituyen por valores
predeterminados; las versiones antiguas se migran automáticamente. Registros: `Logs\SaberDeck\` – contraseñas, datos de
autenticación y tu nombre de usuario de Windows se ocultan.

### Streamer.bot

Opcional, desactivado por defecto. En Streamer.bot activa **Servers/Clients → WebSocket Server** (por defecto
127.0.0.1:8080). En SaberDeck: **Ajustes → Streamer.bot**: activar, host/puerto, contraseña si Streamer.bot usa
autenticación (guardada cifrada como la contraseña de OBS).

- **SaberDeck → Streamer.bot:** en una acción rápida añade el paso **Acción de Streamer.bot** y elige una de tus
  acciones. El paso cuenta como hecho cuando Streamer.bot acepta la petición; lo que hace la acción depende de Streamer.bot.
- **Streamer.bot → SaberDeck** (interruptor «Streamer.bot puede controlar SaberDeck», desactivado por defecto): añade
  una subacción *Core → C# → Execute C# Code*, por ejemplo

  Ejecutar una acción rápida:

  ```csharp
  using System;

  public class CPHInline
  {
      public bool Execute()
      {
          // sustituye QUICK_ACTION_NAME por el nombre de tu acción rápida (mayúsculas/minúsculas da igual)
          CPH.WebsocketBroadcastJson("{\"saberdeck\":\"run\",\"action\":\"QUICK_ACTION_NAME\"}");
          return true;
      }
  }
  ```

  Cambiar el modo privado:

  ```csharp
  using System;

  public class CPHInline
  {
      public bool Execute()
      {
          // on = activar, off = desactivar, toggle = alternar
          CPH.WebsocketBroadcastJson("{\"saberdeck\":\"privacy\",\"state\":\"on\"}");
          return true;
      }
  }
  ```

  `run` inicia la acción rápida con ese nombre, `privacy` acepta `on`, `off` o `toggle`. Las acciones rápidas que
  inician/detienen el stream o una grabación, y **desactivar** el modo privado, necesitan cada una su propio interruptor
  adicional. Los comandos nunca se guardan en cola: si OBS no está conectado, se descartan. El último comando y su
  resultado se muestran en los ajustes.

## Compilar desde el código

Requisitos: Windows, [.NET SDK 8](https://dotnet.microsoft.com/download) (`winget install Microsoft.DotNet.SDK.8`),
Git y un Beat Saber 1.40.x o 1.42.x con mods (el build sigue la carpeta del juego indicada). No se usan paquetes NuGet; las referencias vienen de tu carpeta del juego y nunca
se suben al repositorio.

```powershell
git clone https://github.com/zhHighwayRacer03/SaberDeck.git
cd SaberDeck
.\Build-SaberDeck.ps1 -BeatSaberDir "C:\ruta\a\Beat Saber" -Install    # compilar, probar, instalar (juego cerrado)
.\Build-SaberDeck.ps1 -BeatSaberDir "C:\ruta\a\Beat Saber" -Package    # artifacts\SaberDeck-<versión>-bs<versiones del juego>.zip
```

`-BeatSaberDir` puede sustituirse por la variable de entorno `BEAT_SABER_DIR`. `-Install` guarda una copia de un
`SaberDeck.dll` existente en `UserData\SaberDeck\Backups` y no toca ningún otro archivo. Ver [docs/TESTING.md](docs/TESTING.md).

### Estructura del proyecto

```
src/SaberDeck/
  Core/          código sin Unity (con pruebas): Obs/, Actions/, Automation/, StreamerBot/, Config/, Localization/, Logging/
  Platform/      registro BSIPA, DPAPI, idioma del juego, eventos del juego, paso al hilo principal
  Installers/    enlaces SiraUtil/Zenject (App, Menu, Player)
  UI/            pantalla del menú, panel de pausa, HUD, teclado, vistas BSML
  Resources/     tablas de idiomas (en, de, fr, es, ja, ko), iconos
tests/SaberDeck.Tests/      ejecutor de pruebas + servidores obs-websocket y Streamer.bot simulados
```

## Solución de problemas

| Problema | Qué revisar |
|---|---|
| No aparece el botón de SaberDeck | `Logs\_latest.log`: ¿se cargan BSML y SiraUtil? ¿El juego es la 1.40.x o 1.42.x, con el ZIP correspondiente? |
| «OBS no está disponible» | ¿OBS abierto? ¿Servidor WebSocket activado? ¿Host/puerto/perfil correctos? ¿Firewall (solo LAN)? |
| «Autenticación fallida» | Contraseña de *Mostrar información de conexión*; SaberDeck no reintenta una contraseña incorrecta. |
| «El servidor no responde como obs-websocket 5» | Puerto incorrecto o un plugin obs-websocket 4.x antiguo. |
| La pausa no funciona | Una grabación de OBS configurada como «Igual que el stream» ignora la pausa – usa un codificador propio. |
| Contraseña perdida tras cambiar de PC/usuario | Los datos DPAPI solo valen para el mismo usuario de Windows – vuelve a introducirla. |

## Privacidad y seguridad

- Sin telemetría ni servicios en la nube; nada sale de tu PC/red local salvo la conexión al OBS que configures.
- SaberDeck no modifica el juego, las notas, la puntuación ni los modificadores; solo habla con OBS.
- El menú de SaberDeck puede verse en la vista de escritorio/stream; la contraseña nunca se muestra. El panel de pausa y
  el HUD son visibles solo en el visor por defecto.
- Streamer.bot solo se contacta si lo activas, en el host que indiques (por defecto: este PC).

## Hoja de ruta

| Versión | Contenido |
|---|---|
| 1.0.0 | Primera versión – todo lo listado en Funciones |
| 1.1.0 | Nivel del micrófono y avisos del stream en el HUD, capítulo por canción, pasos de filtro y multimedia, corrección 360°/90° |
| 1.2.0 | Micrófono principal, idiomas de broma, botones de actualizar, correcciones de idioma y desplazamiento, corrección del alternar stream *(actual)* |
| más adelante | Mejoras e ideas mediante issues |

## Apoyar

SaberDeck es gratuito. Si quieres apoyar su desarrollo, puedes hacerlo de forma voluntaria en Ko-fi:
[☕ ko-fi.com/zhhighwayracer03](https://ko-fi.com/zhhighwayracer03)

**Ayuda y contacto:** preguntas, errores e ideas – mejor en Discord (soporte y comunidad) o como issue en GitHub.
[Discord](https://discord.gg/SN7ZnYY952) · [Twitch](https://www.twitch.tv/zhhighwayracer03) · [Linktree](https://linktr.ee/zhhighwayracer03)

## Licencia

SaberDeck License © 2026 zhHighwayRacer03 – ver [LICENSE](LICENSE). En resumen:

- ✅ Usar SaberDeck gratis (también al hacer stream o grabar, monetizado o no).
- ✅ Cambiar el código y usar tú mismo tu versión modificada, en local.
- ❌ No publicar, volver a subir ni compartir SaberDeck ni una versión modificada – solo se distribuye por el repositorio oficial y su página de BeatMods (instaladores como BSManager pueden instalarlo desde allí).
- 💡 Ideas y mejoras bienvenidas como issue o pull request; lo que entra en una actualización se decide en el proyecto oficial.
- ❌ Sin venta ni uso comercial del mod en sí.

Este resumen no es la licencia; vale el archivo [LICENSE](LICENSE) (en inglés). Beat Saber, BSIPA, BSML, SiraUtil y OBS
pertenecen a sus respectivos propietarios; ninguno de sus archivos está incluido en este repositorio.
