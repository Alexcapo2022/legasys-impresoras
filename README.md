# Legasys Print Bridge

Agente gratuito de impresión directa para la carátula de Operaciones. Corre en la bandeja de Windows del usuario conectado; no es un servicio de Windows porque las impresoras instaladas pertenecen a la sesión interactiva.

## Preparación del servidor

```bash
php artisan migrate
php artisan print-agent:enroll CO_COMP CO_USUA --name="Caja principal"
```

El comando entrega un código de un solo uso válido durante 20 minutos.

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

La configuración se guarda en `%LOCALAPPDATA%\Legasys\PrintBridge\settings.json`. Para una POS-80, el tamaño del driver puede aparecer como `Thermal Paper(80 x 297)`. El menú de la bandeja permite volver a configurar e imprimir una prueba sin editar archivos JSON.

El token recibido se guarda cifrado con DPAPI en `%LOCALAPPDATA%\Legasys\PrintBridge`. El servidor conserva únicamente su SHA-256. El código de enrolamiento queda inutilizado después del primer enlace.

`appsettings.json` contiene solamente valores base para desarrollo. No debe almacenar códigos de enrolamiento ni tokens de equipos.

## Publicación

Con .NET SDK 8 instalado:

```powershell
.\publish.ps1
```

Se genera un ejecutable autocontenido para Windows x64 en `publish/win-x64`.
El icono multirresolución se genera desde `Assets/generate-icon.ps1` y se incrusta en el ejecutable.
