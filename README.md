# glebNehuelbutaInventario

Servicio en segundo plano (*Worker Service*) desarrollado en **.NET 10** encargado de consultar diariamente la API de exportación de activos de **YouBIM** para una lista parametrizable de edificios (`BuildingIds`) y almacenar los archivos Excel resultantes en un directorio local o de red.

---

## Características principales

* **Ejecución programada diaria:** Calcula automáticamente la ventana de espera hasta la hora exacta configurada (`ExecutionTime`).
* **Soporte para múltiples edificios:** Itera secuencialmente sobre la lista `BuildingIds`, evitando colisiones de nombres mediante marcas de tiempo e identificador de edificio.
* **Control de frecuencia (*Rate Limiting*):** Incluye una pausa configurable (`DelayBetweenRequestsSeconds`) entre peticiones para evitar bloqueos de la API.
* **Descarga optimizada por *Streaming*:** Escribe los archivos Excel directamente en disco sin saturar la memoria RAM del servidor.
* **Auditoría con Serilog:** Genera logs diarios en la subcarpeta `Logs\` dentro del directorio de instalación del servicio, con retención automática de 30 días.
* **Modo prueba local:** Permite ejecución inmediata al arrancar mediante la bandera `RunImmediately` o variables de entorno.

---

## Estructura del proyecto

```text
glebNehuelbutaInventario/
├── Abstractions/
│   └── IInventoryExportService.cs    # Contrato del servicio de exportación
├── Configuration/
│   └── ExportSettings.cs             # Mapeo tipado de appsettings.json
├── Properties/
│   └── launchSettings.json           # Variables de entorno para desarrollo local
├── Services/
│   └── YoubimExportService.cs        # Lógica de consumo HTTP y descarga en disco
├── appsettings.json                  # Archivo principal de configuración
├── glebNehuelbutaInventario.csproj   # Definición del proyecto .NET 10
├── Program.cs                        # Configuración de Host, Serilog e Inyección de Dependencias
├── README.md                         # Documentación del proyecto
└── Worker.cs                         # Orquestador de ejecución diaria
```

---

## Configuración (`appsettings.json`)

Antes de desplegar en producción, ajusta los valores de la sección `ExportSettings`:

```json
{
  "ExportSettings": {
    "ApiUrl": "https://youbim.com",
    "AuthIdentifier": "TU_AUTH_IDENTIFIER",
    "AuthSecretKey": "TU_AUTH_SECRET_KEY",
    "BuildingIds": [ 4428, 4429, 4430 ],
    "OutputDirectory": "C:\\DescargasInventario\\Youbim",
    "ExecutionTime": "02:30",
    "DelayBetweenRequestsSeconds": 2,
    "RunImmediately": false
  }
}
```

| Parámetro | Tipo | Descripción |
| :--- | :--- | :--- |
| `ApiUrl` | `string` | Endpoint POST de exportación de activos de YouBIM. |
| `AuthIdentifier` | `string` | Credencial enviada en el header HTTP `x-auth-identifier`. |
| `AuthSecretKey` | `string` | Llave secreta enviada en el header HTTP `x-auth-secret-key`. |
| `BuildingIds` | `int[]` | Lista de IDs de edificios a exportar diariamente. |
| `OutputDirectory` | `string` | Ruta donde se guardarán los archivos `.xlsx` descargados. |
| `ExecutionTime` | `string` | Hora diaria de ejecución en formato 24 horas (`HH:mm`). |
| `DelayBetweenRequestsSeconds` | `int` | Segundos de espera entre la descarga de cada edificio. |
| `RunImmediately` | `bool` | Si es `true`, ejecuta una descarga al iniciar el servicio (usar solo en pruebas). |

---

## Guía de Publicación e Instalación en Servidor Windows

### 1. Requisitos previos en el servidor
* Sistema Operativo Windows Server 2016 o superior / Windows 10/11.
* Tener instalado el **.NET 10 Runtime** (o publicar en modo *Self-Contained* como se indica abajo para no depender de instalaciones previas en el servidor).
* Permisos de lectura/escritura para la cuenta del servicio en la carpeta de instalación (para generar la carpeta `Logs`) y en el directorio `OutputDirectory`.

---

### 2. Publicar el proyecto (Compilación)

Abre una terminal en la carpeta raíz del proyecto y ejecuta el siguiente comando para generar los binarios optimizados para Windows x64:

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
2. Copia todo el contenido generado dentro de la carpeta `./publish` hacia `C:\Servicios\glebNehuelbutaInventario`.
3. Abre `C:\Servicios\glebNehuelbutaInventario\appsettings.json` y verifica que:
   * `"RunImmediately"` esté en `false`.
   * Las credenciales y rutas (`OutputDirectory`) correspondan al entorno de producción.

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
sc.exe description "GlebNehuelbutaInventarioService" "Servicio diario para exportar inventarios en Excel desde la API de YouBIM."
sc.exe failure "GlebNehuelbutaInventarioService" reset= 86400 actions= restart/60000/restart/60000/restart/60000
```

#### Iniciar el servicio
```cmd
sc.exe start "GlebNehuelbutaInventarioService"
```

---

### 5. Verificación y Auditoría

1. **Estado del servicio:** Ejecuta `sc.exe query "GlebNehuelbutaInventarioService"` o abre la consola `services.msc` para confirmar que el estado es **`RUNNING`**.
2. **Logs de auditoría:** Verifica que se haya creado automáticamente la carpeta `C:\Servicios\glebNehuelbutaInventario\Logs\` con el archivo `inventario-YYYYMMDD.log` registrando el inicio y la próxima hora programada.

---

## Comandos de Mantenimiento y Actualización

### Detener el servicio
```cmd
sc.exe stop "GlebNehuelbutaInventarioService"
```

### Actualizar una nueva versión
1. Detén el servicio con `sc.exe stop "GlebNehuelbutaInventarioService"`.
2. Reemplaza los archivos en `C:\Servicios\glebNehuelbutaInventario` (respaldando previamente tu `appsettings.json` de producción).
3. Inicia nuevamente el servicio con `sc.exe start "GlebNehuelbutaInventarioService"`.

### Desinstalar el servicio
```cmd
sc.exe stop "GlebNehuelbutaInventarioService"
sc.exe delete "GlebNehuelbutaInventarioService"
```
