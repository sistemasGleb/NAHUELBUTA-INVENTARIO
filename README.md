# glebNehuelbutaInventario

Servicio en segundo plano (*Worker Service*) desarrollado en **.NET 10** encargado de consultar diariamente la API de exportación de activos de **YouBIM** para una lista parametrizable de edificios (`BuildingIds`), consolidar todos los registros en un único archivo Excel limpio y enviar un correo electrónico con el resumen HTML del proceso.

---

## Flujo de ejecución y características principales

1. **Programación diaria:** Calcula automáticamente el tiempo de espera hasta la hora exacta configurada en `ExecutionTime` (o ejecuta al instante si `RunImmediately` está en `true` para pruebas locales).
2. **Descarga secuencial controlada:** Consulta la API de YouBIM edificio por edificio enviando los *headers* `x-auth-identifier` y `x-auth-secret-key`, aplicando una pausa configurable (`DelayBetweenRequestsSeconds`) entre peticiones y guardando cada Excel en la subcarpeta `download\`.
3. **Consolidación limpia (post-descarga):** Una vez finalizadas todas las peticiones HTTP, extrae los datos de cada archivo descargado omitiendo las filas de metadatos y nombres técnicos, dejando una única fila de encabezado descriptivo (`Id Elemento`, `Id Tipo Elemento`, ..., `SubSector`, `BuildingId`) y guardando el resultado en `consolidate\`.
4. **Clasificación de archivos:**
   * Los archivos consolidados exitosamente se mueven a `procesados\`.
   * Los archivos vacíos, corruptos o con error de lectura se mueven a `error\`.
5. **Notificación HTML por correo:** Al concluir el flujo, envía un reporte HTML mediante SMTP (`MailKit`) con el estado general, métricas de tiempo, cantidad de registros y detalle por cada `BuildingId`.
6. **Auditoría con Serilog:** Registra los eventos diarios en la subcarpeta `Logs\` junto al ejecutable del servicio, con retención automática de 30 días.

---

## Estructura del proyecto

```text
glebNehuelbutaInventario/
├── Abstractions/
│   ├── IEmailNotificationService.cs    # Contrato para envío de correos HTML
│   ├── IExcelConsolidationService.cs   # Contrato para consolidación de archivos Excel
│   └── IInventoryExportService.cs      # Contrato del orquestador de exportación
├── Configuration/
│   ├── EmailSettings.cs                # Configuración SMTP y destinatarios
│   └── ExportSettings.cs               # Configuración de API, rutas y horarios
├── Models/
│   └── ExportProcessReport.cs          # Modelo de métricas y resultados por edificio
├── Properties/
│   └── launchSettings.json             # Variables de entorno para desarrollo local
├── Services/
│   ├── EmailNotificationService.cs     # Construcción de reporte HTML y envío vía MailKit
│   ├── ExcelConsolidationService.cs    # Lectura dinámica, consolidación y movimiento de archivos
│   └── YoubimExportService.cs          # Consumo HTTP de YouBIM y coordinación del flujo
├── appsettings.json                    # Archivo principal de configuración
├── glebNehuelbutaInventario.csproj     # Definición del proyecto .NET 10
├── Program.cs                          # Configuración de Host, Serilog e Inyección de Dependencias
├── README.md                           # Documentación técnica y guía de despliegue
└── Worker.cs                           # BackgroundService que controla el horario diario
```

---

## Estructura de directorios en ejecución (`OutputDirectory`)

Al ejecutarse, el servicio crea y gestiona automáticamente las siguientes subcarpetas dentro de `OutputDirectory` (por ejemplo, `C:\DescargasInventario\Youbim`):

```text
C:\DescargasInventario\Youbim\
├── download\       # Descargas temporales recibidas desde la API de YouBIM
├── consolidate\    # Archivo Excel consolidado final (Inventario_Consolidado_YYYYMMDD_HHmmss.xlsx)
├── procesados\     # Archivos individuales que se consolidaron con éxito
└── error\          # Archivos individuales cuya lectura o consolidación falló
```

---

## Configuración (`appsettings.json`)

Antes de desplegar en producción, ajusta los valores de las secciones `ExportSettings` y `EmailSettings`:

```json
{
  "ExportSettings": {
    "ApiUrl": "https://youbim.com",
    "AuthIdentifier": "TU_AUTH_IDENTIFIER",
    "AuthSecretKey": "TU_AUTH_SECRET_KEY",
    "BuildingIds": [ 4428, 4429, 4430 ],
    "OutputDirectory": "C:\\DescargasInventario\\Youbim",
    "ConsolidatedFilePrefix": "Inventario_Consolidado",
    "ExecutionTime": "02:30",
    "DelayBetweenRequestsSeconds": 2,
    "RunImmediately": false
  },
  "EmailSettings": {
    "Enabled": true,
    "SmtpHost": "://office365.com",
    "SmtpPort": 587,
    "UseSsl": false,
    "Username": "notificaciones@tudominio.cl",
    "Password": "TU_PASSWORD_O_APP_PASSWORD",
    "SenderName": "Servicio Inventario Nahuelbuta",
    "SenderEmail": "notificaciones@tudominio.cl",
    "SubjectPrefix": "[Inventario YouBIM]",
    "Recipients": [
      "destinatario1@tudominio.cl",
      "destinatario2@tudominio.cl"
    ]
  }
}
```

### Parámetros de `ExportSettings`

| Parámetro | Tipo | Descripción |
| :--- | :--- | :--- |
| `ApiUrl` | `string` | Endpoint POST de exportación de activos de YouBIM. |
| `AuthIdentifier` | `string` | Credencial enviada en el header HTTP `x-auth-identifier`. |
| `AuthSecretKey` | `string` | Llave secreta enviada en el header HTTP `x-auth-secret-key`. |
| `BuildingIds` | `int[]` | Lista de IDs de edificios a exportar diariamente. |
| `OutputDirectory` | `string` | Directorio raíz donde se crearán `download`, `consolidate`, `procesados` y `error`. |
| `ConsolidatedFilePrefix` | `string` | Prefijo del nombre del archivo Excel consolidado. |
| `ExecutionTime` | `string` | Hora diaria de ejecución en formato 24 horas (`HH:mm`). |
| `DelayBetweenRequestsSeconds` | `int` | Segundos de pausa entre la descarga de cada edificio. |
| `RunImmediately` | `bool` | Si es `true`, ejecuta una descarga al iniciar el servicio (usar solo en pruebas locales). |

### Parámetros de `EmailSettings`

| Parámetro | Tipo | Descripción |
| :--- | :--- | :--- |
| `Enabled` | `bool` | Activa (`true`) o desactiva (`false`) el envío del correo de resumen. |
| `SmtpHost` | `string` | Servidor SMTP de salida (ej. `://office365.com`, `://gmail.com`). |
| `SmtpPort` | `int` | Puerto SMTP (generalmente `587` para STARTTLS o `465` para SSL). |
| `UseSsl` | `bool` | `true` para conexión SSL directa (puerto 465); `false` para STARTTLS (puerto 587). |
| `Username` | `string` | Usuario o cuenta de autenticación SMTP. |
| `Password` | `string` | Contraseña o contraseña de aplicación SMTP. |
| `SenderName` | `string` | Nombre visible del remitente. |
| `SenderEmail` | `string` | Dirección de correo del remitente. |
| `SubjectPrefix` | `string` | Prefijo en el asunto del correo. |
| `Recipients` | `string[]` | Lista de correos electrónicos que recibirán el resumen HTML. |

---

## Guía de Publicación e Instalación en Servidor Windows

### 1. Requisitos previos en el servidor
* Sistema Operativo Windows Server 2016 o superior / Windows 10/11.
* Tener instalado el **.NET 10 Runtime** (o publicar en modo *Self-Contained* como se indica abajo para no depender de instalaciones previas en el servidor).
* Permisos de lectura/escritura para la cuenta del servicio en la carpeta de instalación (para generar la carpeta `Logs\`) y en `OutputDirectory`.
* Salida de red habilitada hacia `://youbim.com` (HTTPS/443) y hacia el servidor SMTP configurado.

---

### 2. Publicar el proyecto (Compilación)

Abre una terminal en la carpeta del proyecto (`/code/glebNehuelbutaInventario`) y ejecuta:

**Opción A: Autocontenido (Recomendado si el servidor no tiene .NET 10 instalado)**
```bash
dotnet publish -c Release -r win-x64 --self-contained true -o ./publish
```

**Opción B: Dependiente del Framework (Si el servidor ya tiene .NET 10 Runtime instalado)**
```bash
dotnet publish -c Release -r win-x64 --self-contained false -o ./publish
```

---

### 3. Copiar archivos al servidor
1. Crea una carpeta de destino en el servidor, por ejemplo:
   `C:\Servicios\glebNehuelbutaInventario`
2. Copia todo el contenido generado dentro de `./publish` hacia `C:\Servicios\glebNehuelbutaInventario`.
3. Abre `C:\Servicios\glebNehuelbutaInventario\appsettings.json` y verifica que:
   * `"RunImmediately"` esté en `false`.
   * Las credenciales de YouBIM, SMTP, destinatarios y `OutputDirectory` correspondan al entorno de producción.

---

### 4. Instalar como Servicio de Windows

Abre **PowerShell** o **Símbolo del sistema (CMD) como Administrador** y ejecuta los siguientes comandos:

#### Crear el servicio
*(Nota: Respeta el espacio obligatorio después de `binPath=` y `start=`)*

```cmd
sc.exe create "GlebNehuelbutaInventarioService" binPath= "C:\Servicios\glebNehuelbutaInventario\glebNehuelbutaInventario.exe" start= auto DisplayName= "Gleb Nehuelbuta - Exportación Inventario YouBIM"
```

#### Configurar descripción y recuperación automática ante fallos
```cmd
sc.exe description "GlebNehuelbutaInventarioService" "Servicio diario para exportar, consolidar y notificar inventarios desde la API de YouBIM."
sc.exe failure "GlebNehuelbutaInventarioService" reset= 86400 actions= restart/60000/restart/60000/restart/60000
```

#### Iniciar el servicio
```cmd
sc.exe start "GlebNehuelbutaInventarioService"
```

---

### 5. Verificación y Auditoría

1. **Estado del servicio:** Ejecuta `sc.exe query "GlebNehuelbutaInventarioService"` o abre `services.msc` para confirmar que el estado es **`RUNNING`**.
2. **Logs de auditoría:** Verifica que se haya creado automáticamente la carpeta `C:\Servicios\glebNehuelbutaInventario\Logs\` con el archivo `inventario-YYYYMMDD.log`.

---

