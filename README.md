# Legasys Print Bridge

Agente gratuito de impresión directa para la carátula de Operaciones. Corre en la bandeja de Windows del usuario conectado; no es un servicio de Windows porque las impresoras instaladas pertenecen a la sesión interactiva.

## Preparación del servidor

Ejecutar una sola vez el bloque `LEGASYS PRINT BRIDGE` de `legasys.sql`. En producción no se usa `php artisan migrate` para esta integración. El código de un solo uso se genera desde el mantenimiento web y es válido durante 20 minutos.

## Primera configuración del equipo

1. Ejecutar `Legasys.PrintBridge.exe` con el mismo usuario de Windows que utiliza la impresora.
2. El asistente detecta las impresoras instaladas y solicita la URL HTTPS de Legasys.
3. `Obtener código` abre la pantalla autenticada de Legasys. El usuario genera y copia un código de un solo uso.
4. Pegar el código, seleccionar impresora y tamaño de papel, ejecutar `Imprimir prueba` y guardar.

La URL de producción sugerida es `https://legasys.pe`. Las versiones que todavía
tengan `https://legasys.example.com` abrirán nuevamente el asistente y solicitarán
un código nuevo antes de reemplazar la vinculación existente. También se solicitará
esta revinculación una sola vez al actualizar desde una versión que aún no guardaba
`settings.json`.

La configuración se guarda en `%LOCALAPPDATA%\Legasys\PrintBridge\settings.json`. Para una POS-80, el tamaño del driver puede aparecer como `Thermal Paper(80 x 297)`. El menú de la bandeja permite volver a configurar, imprimir una prueba y abrir los registros sin editar archivos JSON. Desde la versión 1.4 el motor toma el DPI y el área imprimible real del driver al renderizar el PDF; esto evita reducir dos veces los textos de rollos térmicos. También incluye `Imprimir boleta y factura de prueba`, que genera dos comprobantes ficticios mediante la misma ruta PDF que usa Caja.

El token recibido se guarda cifrado con DPAPI en `%LOCALAPPDATA%\Legasys\PrintBridge`. El servidor conserva únicamente su SHA-256. El código de enrolamiento queda inutilizado después del primer enlace.

Desde la versión 1.2 el agente reporta la MAC principal, la IP interna de una interfaz activa, el nombre del equipo, la impresora y la versión para mostrarlos en el mantenimiento. El servidor registra además la IP pública observada en la conexión HTTPS. La MAC y las IP son trazabilidad informativa y no se usan como autenticación.

Desde la versión 1.3 el agente escribe trazabilidad técnica en `%LOCALAPPDATA%\Legasys\PrintBridge\logs`. Registra inicio, vinculación, trabajo e intento recibido, descarga, envío al spooler, confirmación y excepciones, sin guardar token ni código de vinculación. Cada archivo admite hasta 10 MB, conserva un segmento anterior del día y elimina registros con más de 14 días.

`appsettings.json` contiene solamente valores base para desarrollo. No debe almacenar códigos de enrolamiento ni tokens de equipos.

## Publicación

Con .NET SDK 8 instalado:

```powershell
.\publish.ps1
```

Se genera un ejecutable autocontenido para Windows x64 en `publish/win-x64`.
El icono multirresolución se genera desde `Assets/generate-icon.ps1` y se incrusta en el ejecutable.
