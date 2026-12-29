# glebNehuelbutaInventario

Servicio Windows (Worker Service en **.NET 10**) encargado de automatizar la descarga masiva diaria del inventario de activos desde la API de YouBIM y notificar el resultado por correo electrónico.

## Arquitectura y Flujo del Proceso

El servicio opera bajo un ciclo diario programado (`Worker.cs`) que ejecuta el siguiente flujo:

1. **Petición Masiva (Batch):** Realiza una única solicitud `POST` a `https://api.youbim.com/api/v1/assets/export` enviando en el cuerpo JSON la lista completa de edificios configurados (`{ "buildingIds": [4428, 4429, ...] }`).
2. **Autenticación:** Incluye las cabeceras personalizadas `x-auth-identifier` y `x-auth-secret-key` en la solicitud HTTP.
3. **Almacenamiento en Disco:** Descarga mediante *streaming* el archivo Excel resultante directamente en `OutputDirectory\consolidate` con el formato `{ConsolidatedFilePrefix}_yyyyMMdd.xlsx` (por ejemplo, `D:\inventario\consolidate\Inventario_20261218.xlsx`).
4. **Trazabilidad y Logs:** Registra la ejecución mediante **Serilog** en consola y en archivos rotativos diarios dentro de `Logs\inventario-.log` junto al ejecutable (con retención de 30 días).
5. **Notificación por Correo:** Envía un resumen en formato HTML mediante SMTP (`MailKit`) detallando el estado de la ejecución, los `BuildingId` incluidos, la duración y la ruta completa del archivo generado.

## Estructura del Proyecto

- `Abstractions/`: Interfaces `IInventoryExportService` e `IEmailNotificationService`.
- `Configuration/`: Clases de configuración `ExportSettings` y `EmailSettings`.
- `Models/`: Modelos `ExportProcessReport` y `BuildingExecutionDetail`.
- `Services/`: Implementaciones `YoubimExportService` y `EmailNotificationService`.
- `Worker.cs`: Planificador diario en segundo plano (soporta ejecución inmediata vía `RunImmediately`).
- `Program.cs`: Configuración de Serilog, inyección de dependencias, `HttpClient` (timeout de 5 minutos) y hosting como Servicio de Windows (`GlebNehuelbutaInventarioService`).

## Configuración (`appsettings.json`)

### Sección `ExportSettings`

| Parámetro | Descripción | Ejemplo |
| :--- | :--- | :--- |
| `ApiUrl` | Endpoint de exportación masiva de YouBIM. | `https://api.youbim.com/api/v1/assets/export` |
| `AuthIdentifier` | Identificador de autenticación (`x-auth-identifier`). | `YB6877...` |
| `AuthSecretKey` | Llave secreta de autenticación (`x-auth-secret-key`). | `f6ec3e...` |
| `BuildingIds` | Lista de IDs de edificios a incluir en la descarga masiva. | `[4428, 4429, 4430]` |
| `OutputDirectory` | Ruta raíz donde se creará la subcarpeta `consolidate`. | `D:\inventario` |
| `ConsolidatedFilePrefix` | Prefijo del archivo Excel generado. | `Inventario` |
| `ExecutionTime` | Hora diaria de ejecución en formato 24 horas (`HH:mm`). | `00:00` |
| `RunImmediately` | Ejecuta una descarga al iniciar el servicio (útil para pruebas). | `false` |

### Sección `EmailSettings`

| Parámetro | Descripción |
| :--- | :--- |
| `Enabled` | Habilita o deshabilita el envío de correos (`true` / `false`). |
| `SmtpHost` | Servidor SMTP saliente (`mail.gleb.cl`). |
| `SmtpPort` | Puerto SMTP (`587` para STARTTLS o `465` para SSL). |
| `UseSsl` | Indica si usa conexión SSL directa (`SslOnConnect`). |
| `Username` / `Password` | Credenciales de autenticación SMTP. |
| `SenderName` / `SenderEmail` | Nombre y dirección del remitente. |
| `SubjectPrefix` | Prefijo del asunto del correo (`[Inventario YouBIM]`). |
| `Recipients` | Lista de correos destinatarios del reporte diario. |

## Seguridad de Credenciales

> **Importante:** No suba al control de versiones valores reales de `AuthIdentifier`, `AuthSecretKey` ni `Password`. Configúrelos en el servidor mediante variables de entorno (`ExportSettings__AuthSecretKey`, `EmailSettings__Password`) o *User Secrets*.

## Publicación e Instalación como Servicio de Windows

1. **Publicar el proyecto** apuntando al archivo `.csproj`:
   ```bash
   dotnet publish glebNehuelbutaInventario.csproj -c Release -r win-x64 --self-contained false -o C:\Servicios\glebNehuelbutaInventario
   ```

2. **Registrar e iniciar el servicio en Windows** (PowerShell como Administrador):
   ```powershell
   sc.exe create "GlebNehuelbutaInventarioService" binPath= "C:\Servicios\glebNehuelbutaInventario\glebNehuelbutaInventario.exe" start= auto
   sc.exe description "GlebNehuelbutaInventarioService" "Servicio de descarga diaria de inventario desde YouBIM."
   sc.exe start "GlebNehuelbutaInventarioService"
   ```
