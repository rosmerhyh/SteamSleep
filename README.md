# SteamSleep

Apaga tu PC automáticamente cuando Steam termina de descargar un juego. Aplicación pequeña y libre para Windows.

## Descargar

Baja `SteamSleep.exe` desde [Releases](../../releases/latest) y ábrelo con doble clic. No requiere instalación
(usa .NET Framework 4.8, incluido en Windows 11 y en Windows 10 actualizado).

Como el ejecutable no está firmado, Windows SmartScreen puede mostrar una advertencia:
pulsa **Más información** y luego **Ejecutar de todas formas**.

## Uso

1. Inicia la descarga en Steam.
2. Abre SteamSleep y comprueba la carpeta `steamapps`. Si el juego está en otra biblioteca, usa **Examinar**.
3. Selecciona el juego.
4. Define cuántos minutos esperar antes de apagar y pulsa **Iniciar**.

Deja la aplicación abierta (puedes minimizarla). **Cancelar** detiene la vigilancia y la cuenta regresiva.

## Funciones

- Lista los juegos de la carpeta `steamapps`.
- Muestra el avance de la descarga.
- Permite elegir el tiempo de espera antes de apagar (1 a 120 minutos).
- Evita que el equipo se suspenda por inactividad mientras espera.

## Cómo funciona

Steam guarda un archivo `appmanifest_<AppID>.acf` por cada juego. SteamSleep lo lee cada 5 segundos y,
cuando `StateFlags` es `4` (instalado), inicia la cuenta regresiva y ejecuta `shutdown /s /t 0`.

## Limitaciones

- Vigila un solo juego; no espera a las demás descargas en cola.
- El avance depende de la frecuencia con la que Steam actualiza el archivo.
- No impide que suspendas el equipo manualmente ni cambia lo que ocurre al cerrar la tapa.
- Si un programa tiene cambios sin guardar, Windows puede detener el apagado.

## Compilar

Requiere el SDK de .NET 8 o superior:

```
dotnet build -c Release
```

El ejecutable queda en `bin/Release/net48/SteamSleep.exe`.

## Estructura

| Archivo | Contenido |
|---|---|
| `Program.cs` | Punto de entrada |
| `MainForm.cs` | Ventana, cuenta regresiva y apagado |
| `SteamLibrary.cs` | Lectura de los archivos de Steam |
| `SteamSleep.csproj` | Configuración del proyecto |

## Licencia

Distribuido bajo la licencia MIT. Consulta el archivo [LICENSE](LICENSE).

Proyecto independiente, sin relación con Valve ni Steam.
