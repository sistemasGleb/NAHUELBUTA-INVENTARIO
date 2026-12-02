# Nahuelbuta — Descarga del Reporte 55 mediante la API de YouBIM

Esta guía describe cómo descargar el Reporte 55 en formato Excel mediante la API de YouBIM, permitiendo su integración con sistemas externos y la automatización de las descargas del inventario.

Se utiliza Postman como herramienta de referencia para ejemplificar el consumo de la API. Sin embargo, las solicitudes pueden realizarse desde cualquier aplicación, lenguaje de programación o herramienta compatible con HTTP.

## Requisitos previos

- **Postman (opcional):** necesario únicamente para seguir los ejemplos de esta guía (aplicación de escritorio o versión web).
- **Credenciales de cliente** entregadas por YouBIM: un identificador de cliente y una clave secreta.
- Los **identificadores de los edificios** que se desean exportar (ver tabla siguiente).

Las credenciales son confidenciales: guárdelas en un lugar seguro y no las comparta en colecciones, capturas de pantalla ni correos.

## Identificadores de edificios

Edificios disponibles para la cuenta **Nahuelbuta**:

| `buildingId` | Edificio |
| --- | --- |
| 4428 | A-2.1 |
| 4429 | A-2.2 |
| 4430 | A-3 |
| 4372 | B.4 |
| 4367 | B.5.1 |
| 4362 | B.5.2 |
| 4050 | PROTOTIPO |
| 4529 | Test Versiones |

Puede exportar un solo edificio o varios edificios en un mismo archivo.

## Datos de la solicitud

| Elemento | Valor |
| --- | --- |
| Método | `POST` |
| URL | `https://api.youbim.com/api/v1/assets/export` |
| Encabezado `x-auth-identifier` | Identificador de cliente entregado por YouBIM |
| Encabezado `x-auth-secret-key` | Clave secreta entregada por YouBIM |
| Encabezado `Content-Type` | `application/json` |

Cuerpo de la solicitud (JSON):

```json
{
  "buildingIds": [4428, 4429, 4430]
}
```

| Campo | Descripción |
| --- | --- |
| `buildingIds` | Lista de identificadores de los edificios a exportar. |

## Paso a paso en Postman

### 1. Crear el entorno

1. En Postman, abra **Environments** y cree un entorno nuevo, por ejemplo `YouBIM`.
2. Agregue las siguientes variables:

   | Variable | Tipo | Valor |
   | --- | --- | --- |
   | `baseUrl` | default | `https://api.youbim.com` |
   | `clientId` | secret | Su identificador de cliente |
   | `secretKey` | secret | Su clave secreta |

3. Guarde el entorno y selecciónelo en el selector de entornos (esquina superior derecha).

### 2. Crear la solicitud

1. Cree una nueva solicitud HTTP.
2. Seleccione el método **POST** e ingrese la URL:

   ```
   {{baseUrl}}/api/v1/assets/export
   ```

3. En la pestaña **Authorization**, seleccione **No Auth**.
4. En la pestaña **Headers**, agregue:

   | Key | Value |
   | --- | --- |
   | `x-auth-identifier` | `{{clientId}}` |
   | `x-auth-secret-key` | `{{secretKey}}` |
   | `Content-Type` | `application/json` |

5. En la pestaña **Body**, seleccione **raw** y el formato **JSON**, e ingrese:

   ```json
   {
     "buildingIds": [4428, 4429, 4430]
   }
   ```

   Reemplace los identificadores por los edificios que desea exportar.

### 3. Enviar y descargar el archivo

1. Abra el menú desplegable junto al botón **Send** y elija **Send and Download**.
2. Postman solicitará guardar el archivo. Guárdelo con extensión `.xlsx`.
3. Abra el archivo en Excel para revisar el reporte.

Si utiliza **Send** en lugar de **Send and Download**, la respuesta aparecerá como contenido binario; en ese caso use **Save Response → Save to a file**.

## Respuesta

Cuando la solicitud es exitosa, la API responde con estado `200 OK` y un archivo Excel (`.xlsx`) con el nombre `ExportedAssets_yyyyMMddHHmmss.xlsx` (fecha y hora en UTC).

Cuando se solicitan varios edificios, el archivo consolida los assets de todos ellos en el orden indicado.

## Errores frecuentes

| Estado HTTP | Causa probable | Qué hacer |
| --- | --- | --- |
| `400 Bad Request` | El cuerpo es inválido: falta la lista de edificios, se enviaron `buildingId` y `buildingIds` a la vez, la lista está vacía o contiene IDs repetidos. | Revise el cuerpo de la solicitud. |
| `401 Unauthorized` | Credenciales incorrectas o sin acceso al edificio solicitado. | Verifique los encabezados `x-auth-identifier` y `x-auth-secret-key` y los IDs de edificio. |
| `404 Not Found` | URL incorrecta o edificio inexistente. | Verifique la URL y los identificadores de edificio. |
| `500 Internal Server Error` | Error al generar el reporte. | Contacte a YouBIM indicando la fecha y hora de la solicitud. No incluya sus credenciales. |

## Soporte

Ante cualquier duda o para solicitar nuevas credenciales, contacte al equipo de soporte de YouBIM.
