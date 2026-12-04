# FocusTimer

Temporizador **Pomodoro** personal para Windows, Linux (Mint, CachyOS/Arch) y **la web**: registra tu tiempo de enfoque y muestra si cumples tus metas.
Pequeño, **100 % sin conexión** y con muy poca memoria. Hecho en C# + .NET 10 + WinForms, sin paquetes NuGet en la app. **La interfaz está en inglés.**

## Qué hace

- **Pomodoro**: 25 min de enfoque, 5 min de descanso corto y 15 min de descanso largo cada 4 pomodoros (todo configurable).
  Botones: *Start*, *Pause/Resume*, *Stop* y *Skip break*.
- **Un clic para empezar**: *Start* usa la última categoría y la última tarea. La tarea es opcional
  (lista con las 10 más recientes). Enter también inicia.
- **Registro**: cada sesión de enfoque se añade a `sessions.csv`. Una sesión detenida antes de tiempo se guarda con `completed=false`, salvo si duró menos de 30 s (se considera un toque accidental y no se guarda).
  Los descansos no se registran.
- **Avisos**: al terminar un enfoque o un descanso salen una notificación de Windows («Pomodoro done – take 5 min»)
  y el botón de la barra de tareas **parpadea hasta que abras la ventana**.
- **Barra de tareas**: la barra de progreso del botón muestra el tiempo restante.
  Es **verde** en enfoque, **amarilla** en descanso y **roja** en pausa (Windows solo ofrece esos tres colores).
  El título de la ventana muestra los minutos restantes, así que los ves al pasar el ratón.
- **Timers** (pestaña aparte, para cocinar o cualquier cosa): varios a la vez (hasta 10), cada uno con su nombre.
  - Rápidos de **3, 5 y 10 min**.
  - **Timers guardados** con nombre, como «Eggs · 6:30»: un clic los inicia y clic derecho los edita o elimina.
  - La duración se escribe libremente: `10` (min), `6:30`, `6.5`, `1:15:00`, `90s` o `2h`.
  - Se pueden pausar y quitar. Al terminar avisan igual que el Pomodoro: notificación y parpadeo.
    Un timer terminado tiene el botón **↻ Again** para repetirlo con el mismo nombre y tiempo.
  - **No se registran** en `sessions.csv` ni cuentan para metas. Si cierras la app con timers corriendo, te lo pregunta antes.
- **Metas**: meta diaria de pomodoros (por defecto 8) y metas semanales opcionales en minutos por categoría.
- **Dashboard**: resumen de hoy (minutos, pomodoros frente a la meta, desglose por categoría), gráfico semanal apilado por categoría,
  metas semanales y **racha** de días cumpliendo la meta diaria.
- **Settings**: duraciones, categorías (añadir, renombrar, reordenar y borrar; por defecto *Work*, *Study* y *Personal*), metas, *Start with Windows* y *Open data folder*.
  Borrar una categoría no toca el CSV: sus sesiones pasadas siguen ahí y se muestran con su nombre.
- **Atajos de teclado**: `Ctrl+1` … `Ctrl+4` cambian de pestaña. `Espacio` pausa o reanuda el pomodoro
  en la pestaña Pomodoro, salvo mientras escribes en un campo.
- **Tema AMOLED**: fondo negro puro, barra de título oscura y un solo color de acento. La ventana recuerda su posición.

### Reglas de cálculo

- Una sesión cuenta para el **día en que empezó**: un pomodoro de 23:50 a 00:15 es del día anterior.
- La semana va de **lunes a domingo**.
- Los *minutos de enfoque* incluyen las sesiones detenidas. Los *pomodoros* solo cuentan las completas.
- **Racha**: días seguidos cumpliendo la meta diaria. Hoy solo suma cuando ya cumpliste la meta. Si aún no la cumples, la racha no se rompe.
- **Renombrar una categoría no cambia el CSV**: el nombre anterior se guarda como alias y las sesiones antiguas siguen contando para ella.
- El temporizador usa la **hora real del reloj** (no cuenta ticks). Si el PC se suspende o va lento, no se desfasa.
  Al volver, las fases que terminaron se cierran con su hora real de fin.

## Requisitos

- Windows 10 (20H1 o posterior) o Windows 11, x64.
- **.NET 10 Desktop Runtime (x64)**. Se instala una sola vez (~55 MB):
  ```powershell
  winget install Microsoft.DotNet.DesktopRuntime.10
  ```
  O descárgalo de la página oficial de .NET 10 de Microsoft: «.NET Desktop Runtime», x64.

### ¿Por qué *framework-dependent* y no *self-contained*?

|                        | Framework-dependent (elegido) | Self-contained              |
|------------------------|-------------------------------|-----------------------------|
| Tamaño del `.exe`      | **≈ 0,6 MB**                  | ≈ 150 MB (WinForms no se puede recortar) |
| Instalar algo          | .NET 10 Desktop Runtime, una vez | Nada                     |
| RAM                    | Igual (es el mismo runtime)   | Igual o un poco más         |
| Actualizaciones de seguridad del runtime | Por Windows Update / winget | Hay que recompilar |

La RAM la pone el runtime de .NET y WinForms, no la forma de distribuir el programa, así que la diferencia real es el tamaño en disco.

## Compilar

Necesitas el **SDK de .NET 10**: `winget install Microsoft.DotNet.SDK.10`.

```powershell
$env:DOTNET_CLI_TELEMETRY_OPTOUT = 1   # desactiva la telemetría del SDK (no de la app: la app no tiene)
dotnet test
dotnet publish src/FocusTimer.App -c Release -r win-x64 -o publish
```

El resultado es un único archivo: `publish\FocusTimer.exe`.
También compila desde Linux o macOS (`EnableWindowsTargeting`), aunque allí solo corren los tests.

## Instalar en tu PC

1. Crea la carpeta `%LOCALAPPDATA%\Programs\FocusTimer\` y copia ahí `FocusTimer.exe`.
2. Acceso directo en el menú Inicio (PowerShell, sin admin):
   ```powershell
   $exe = "$env:LOCALAPPDATA\Programs\FocusTimer\FocusTimer.exe"
   $lnk = "$env:APPDATA\Microsoft\Windows\Start Menu\Programs\FocusTimer.lnk"
   $s = (New-Object -ComObject WScript.Shell).CreateShortcut($lnk)
   $s.TargetPath = $exe; $s.WorkingDirectory = Split-Path $exe; $s.Save()
   ```
3. Para anclarla a la barra de tareas, ábrela, haz clic derecho en su botón y elige **Anclar a la barra de tareas**.
   Hazlo desde la ventana abierta y no desde el `.exe`, para que el botón anclado y la ventana sean el mismo.
4. Opcional: en *Settings* activa **Start with Windows**.

Si ya está abierta y la vuelves a lanzar, se trae al frente la ventana existente. Nunca hay dos copias a la vez.

## Linux: Linux Mint y CachyOS / Arch

Hay una versión nativa para Linux con las mismas funciones y el mismo aspecto, hecha con **GTK 3**
y sin paquetes NuGet. Comparte con Windows toda la lógica (`FocusTimer.Core`).
Se compila como **binario nativo (NativeAOT, ~4 MB)**: **no hace falta instalar .NET**, solo GTK 3,
que ya viene con el escritorio. El mismo binario sirve para todas las distribuciones.

Preparada para:
- **Linux Mint 22 (Cinnamon, X11)**, base Ubuntu 24.04.
- **CachyOS / Arch (KDE Plasma)**, en X11 y en **Wayland**. También debería ir bien en GNOME, XFCE, Hyprland, etc.

| Pomodoro | Timers | Dashboard | Settings |
|---|---|---|---|
| ![Pomodoro](docs/screenshots/linux-pomodoro.png) | ![Timers](docs/screenshots/linux-timers.png) | ![Dashboard](docs/screenshots/linux-dashboard.png) | ![Settings](docs/screenshots/linux-settings.png) |

*Capturas de la versión de Linux con datos de ejemplo.*

### Instalar

Los paquetes se generan con `packaging/build.sh` (ver *Compilar los paquetes*) y quedan en `dist/`.

**Linux Mint / Ubuntu / Debian** (`.deb`):

```bash
sudo apt install ./focustimer_1.1.0-1_amd64.deb
```

**CachyOS / Arch / Manjaro / EndeavourOS** (paquete de pacman):

```bash
sudo pacman -U focustimer-1.1.0-1-x86_64.pkg.tar.zst
```

O compílalo e instálalo directamente desde el repositorio (necesita `dotnet-sdk` solo para compilar; `makepkg` lo instala):

```bash
cd packaging/arch && makepkg -si
```

**Cualquier distribución, solo para tu usuario y sin `sudo`** (`.tar.gz`):

```bash
tar xzf FocusTimer-1.1.0-linux-x64.tar.gz && cd FocusTimer-1.1.0-linux-x64 && ./install.sh
```

Después ábrela desde el menú (busca «FocusTimer») o con `focustimer`.

**Desinstalar** (tus datos en `~/.local/share/FocusTimer/` se conservan):
`sudo apt remove focustimer` · `sudo pacman -R focustimer` · `./install.sh --uninstall`.
Si tenías *Start at login* activado con el paquete, desactívalo antes en *Settings*
(o borra `~/.config/autostart/focustimer.desktop`).

**¿Venías de la versión 1.0?** (instalada con el `install.sh` antiguo en `~/.local/bin`): el `install.sh` nuevo la reemplaza.
Si en su lugar instalas el `.deb`, quita antes la copia antigua con `./install.sh --uninstall` del `.tar.gz` nuevo,
para no tener dos entradas en el menú. Tus datos no se tocan.

### En Linux

- **Notificación del escritorio** al terminar (libnotify). En KDE Plasma y GNOME aparece con el nombre e icono de la app.
  Sin servidor de notificaciones, suena un pitido.
- **Progreso en el panel**: en Cinnamon, en el botón de la lista de ventanas (libxapp); en **KDE Plasma**,
  en el botón del gestor de tareas (también vale para Dash to Dock y Plank). Muestra el tiempo restante.
  Ninguno de los dos admite colores: es la misma barra en enfoque, descanso y pausa.
- **Aviso de atención**: el botón del panel se marca hasta que abras la ventana. En Cinnamon/X11 con la marca de urgencia
  de la ventana; en KDE Plasma también en **Wayland**.
- *Start at login* crea `~/.config/autostart/focustimer.desktop`.
- Abrirla otra vez trae al frente la ventana existente (en Wayland, KDE puede marcar el botón en lugar de traerla al frente:
  es su protección contra robo de foco).
- La ventana recuerda su posición en X11. En Wayland la coloca el compositor (Wayland no deja a las apps elegir su posición).
- Datos en **`~/.local/share/FocusTimer/`**, con los mismos archivos que en Windows.
- **Memoria** (medida con la misma prueba): **9 MB** privados en reposo y con un pomodoro en marcha,
  frente a 14–16 MB de la versión 1.0, que usaba el runtime de .NET. El RSS baja de ~70 MB a **~44 MB**;
  la mayor parte son bibliotecas de GTK compartidas con el resto del escritorio.

### Compilar los paquetes

Necesitas el **SDK de .NET 10** (o más reciente) y `gcc` o `clang`:
en Mint, `sudo apt install dotnet-sdk-10.0 gcc`; en CachyOS, `sudo pacman -S --needed dotnet-sdk base-devel`.

```bash
packaging/build.sh
```

Pasa los tests y deja en `dist/` el `.deb`, el `.tar.gz` y, si existe `makepkg` (CachyOS/Arch), el `.pkg.tar.zst`,
junto con `SHA256SUMS`. Para solo el binario: `dotnet publish src/FocusTimer.Linux -c Release -r linux-x64 -o publish-linux`.

El binario necesita glibc 2.34 o posterior (Mint 21+, Ubuntu 22.04+, Debian 12+, cualquier Arch actual).
Para que funcione en las dos distros, compílalo en la más antigua de las que vayas a usar (p. ej. en Mint):
un binario compilado con un glibc más nuevo puede no arrancar en uno más viejo.

## Web (GitHub Pages)

La misma app en el navegador: **https://dani3lsamir.github.io/FocusTimer/** (en el PC y en el móvil).
Usa la **misma lógica en C#** (`FocusTimer.Core`, con los mismos tests) compilada a **WebAssembly**, sin Blazor y
sin paquetes NuGet. La interfaz es HTML/CSS/JS con el mismo tema AMOLED.

- **Tus datos se quedan en tu navegador** (en ese dispositivo): no hay servidor, cuenta ni sincronización.
  Una política de seguridad (CSP) impide al navegador enviar nada a otro sitio.
  *Export sessions.csv* descarga tus sesiones (el mismo formato que en escritorio) e *Import sessions.csv* las añade
  sin duplicar, por ejemplo para pasar tus datos de otro navegador o de la app de escritorio.
- **Funciona sin conexión** después de la primera visita, y se puede **instalar como app**
  (Chrome/Edge: icono de instalar en la barra de direcciones; Android: *Añadir a pantalla de inicio*).
- **Recargar la página no corta nada**: el pomodoro y los timers siguen donde estaban. Si alguno terminó con la pestaña
  cerrada, se registra con su hora real de fin y se avisa al volver.
- **Avisos**: notificación del navegador (se pide permiso al pulsar *Start*) y un sonido (desactivable en *Settings*).
  Para recibirlos a su hora, la pestaña tiene que seguir abierta, aunque sea en segundo plano. Si intentas cerrarla con algo
  en marcha, el navegador te pregunta.
- **Título e icono de la pestaña**: el título muestra los minutos restantes y el icono, un anillo de progreso
  (naranja en enfoque, amarillo en descanso, gris en pausa). Un «●» en el título marca un aviso que aún no has visto.
- **Ventanita flotante** (*⧉ Pop out*, arriba a la derecha): una ventana chica, siempre encima de las demás, con un
  anillo de progreso y el tiempo en el centro (el pomodoro o, si no hay, el timer que termina antes). Los botones
  (empezar, pausar, parar, saltar descanso) aparecen al pasar el ratón. Solo en Chrome y Edge de escritorio.
- **Categorías nuevas** desde la pestaña Pomodoro con *+ New*, junto a las demás (o en *Settings → Categories*).
- Solo se abre en **una pestaña a la vez** (como la app de escritorio, que no abre dos copias).
- **Atajos**: `1` … `4` cambian de pestaña y `Espacio` pausa (no se usan `Ctrl+1…4` porque el navegador ya los usa).
- Primera carga: unos 2 MB comprimidos (el runtime de .NET); después sale de la caché.

**Publicarla**: el workflow `.github/workflows/pages.yml` pasa los tests y la publica en cada push a `main` que toque
la web o `Core` (o a mano, desde *Actions*). Solo hay que activarlo una vez en el repositorio:
*Settings → Pages → Build and deployment → Source: **GitHub Actions***.

**Probarla en local**:

```bash
dotnet publish src/FocusTimer.Web -c Release -o publish-web
```

```bash
cd publish-web/wwwroot && python3 -m http.server 8080
```

y abre `http://localhost:8080`.

## Dónde se guardan los datos

Todo vive en **`%LOCALAPPDATA%\FocusTimer\`** (en Linux, `~/.local/share/FocusTimer/`) (botón *Open data folder* en Settings). Nada se guarda en este repositorio.

| Archivo | Contenido |
|---|---|
| `sessions.csv` | Tus sesiones. **Es la exportación**: se abre en Excel o LibreOffice. |
| `settings.json` | Ajustes, categorías, metas, tareas recientes y timers guardados. |
| `current.json` | Pomodoro en curso (se guarda cada 30 s). Sirve para recuperarlo si la app o el PC se cierran de golpe. |
| `sessions.pending.csv` | Solo aparece si `sessions.csv` estaba bloqueado (p. ej. abierto en Excel). Se fusiona solo. |
| `icon.png`, `error.log` | Icono para las notificaciones y registro local de errores inesperados. |

Columnas de `sessions.csv` (UTF-8, separador coma, fechas `yyyy-MM-dd HH:mm:ss` en hora local):

```
id,start_local,end_local,planned_min,actual_min,category,task,completed
```

El archivo **solo crece**: cada sesión se añade al final y se vuelca a disco al instante. Nunca se reescribe.
Si un corte deja una línea a medias, esa fila se ignora y las demás siguen intactas.

## Privacidad

- **Sin conexión**: el código no contiene APIs de red (ni `HttpClient`, ni sockets, ni `System.Net`).
  No hay actualizaciones automáticas, telemetría, informes de errores, ni fuentes o imágenes descargadas.
  Un test (`NoNetworkTests`) falla si alguien añade código de red o un paquete NuGet a la app.
- **Ningún dato sale de tu PC.** Los errores inesperados solo se escriben en `error.log`, en tu carpeta de datos.
- La versión web guarda todo en el almacenamiento del navegador y su CSP solo permite conectar con su propio sitio
  (de donde descarga la app). No hay analítica, cookies ni recursos de terceros.
- En Linux usa D-Bus de sesión (un canal local del escritorio, no de red) para las notificaciones, el progreso en el panel
  y para no abrirse dos veces.
- En Windows, lo único que la app escribe fuera de su carpeta de datos son dos claves del registro, solo de tu usuario (HKCU):
  - `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\FocusTimer`: solo si activas *Start with Windows*.
  - `HKCU\Software\Classes\AppUserModelId\FocusTimer.App`: nombre e icono para que Windows muestre las notificaciones.

### Bloquearla en el Firewall de Windows (certeza extra)

En PowerShell **como administrador**:

```powershell
$exe = "$env:LOCALAPPDATA\Programs\FocusTimer\FocusTimer.exe"
New-NetFirewallRule -DisplayName "FocusTimer - bloquear salida"  -Direction Outbound -Program $exe -Action Block
New-NetFirewallRule -DisplayName "FocusTimer - bloquear entrada" -Direction Inbound  -Program $exe -Action Block
```

Con interfaz gráfica: *Firewall de Windows Defender con seguridad avanzada* → *Reglas de salida* → *Nueva regla* →
*Programa* → elige `FocusTimer.exe` → *Bloquear la conexión*. Repite en *Reglas de entrada*.
Para quitarlas: `Remove-NetFirewallRule -DisplayName "FocusTimer - bloquear*"`.

## Medir la memoria

Con la app abierta:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\measure-ram.ps1 -Label idle
```

Muestra el **conjunto de trabajo privado**, que es la columna «Memoria» del Administrador de tareas. Objetivo: menos de 40 MB.
Ajustes que ayudan a mantenerla baja: GC de estación sin hilo concurrente, globalización invariable, ReadyToRun,
cero dependencias y el temporizador de la UI a 2 Hz solo mientras corre (cada 30 s en reposo).

## Desinstalar

1. En *Settings*, desactiva *Start with Windows*.
2. Borra `%LOCALAPPDATA%\Programs\FocusTimer\` y el acceso directo del menú Inicio.
3. Borra `%LOCALAPPDATA%\FocusTimer\` (tus datos: guarda antes `sessions.csv` si lo quieres).
4. Opcional: `Remove-Item "HKCU:\Software\Classes\AppUserModelId\FocusTimer.App"`.

## Estructura

```
src/FocusTimer.Core   Lógica sin UI (net10.0): temporizador, CSV, ajustes, metas, racha. Corre en cualquier SO.
src/FocusTimer.App    WinForms (net10.0-windows): ventana, gráfico GDI+, interop con Windows (Native/).
src/FocusTimer.Linux  GTK 3 por P/Invoke (net10.0, NativeAOT): la misma ventana para Linux, gráficos con Cairo.
src/FocusTimer.Web    WebAssembly (net10.0): Core en el navegador; wwwroot/ con la interfaz HTML/CSS/JS, service worker y manifiesto.
packaging/            Paquetes de Linux: build.sh (.deb, pacman, .tar.gz), arch/PKGBUILD, linux/ (.desktop, AppStream, install.sh).
tests/FocusTimer.Tests  xUnit: máquina de estados, CSV, metas/racha, medianoche, recuperación y "sin red".
scripts/measure-ram.ps1  Medición de memoria.
```

El único paquete NuGet del repositorio es `xunit.v3`, y solo en el proyecto de tests: nunca va dentro del `.exe`.
Los tests usan Microsoft.Testing.Platform (configurado en `global.json`).

## Ideas futuras (no incluidas en v1)

Timers que sobrevivan a cerrar la app, atajos de teclado globales, icono en la bandeja, detección de inactividad, editar sesiones a mano, notas por sesión,
relojes mundiales (Bolivia/China) e informes de largo plazo.

## Licencia

[MIT](LICENSE)
