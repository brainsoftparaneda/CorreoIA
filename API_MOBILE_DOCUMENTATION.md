# API REST para Aplicación Móvil Flutter

Esta documentación describe los endpoints REST disponibles para la aplicación móvil Flutter que permite gestionar correos electrónicos de múltiples proveedores (Gmail y Outlook 365).

## Autenticación

Todas las peticiones requieren una **API Key** que puede enviarse de tres formas:

1. **Header HTTP**: `X-API-Key: tu-api-key-aqui`
2. **Query Parameter**: `?apiKey=tu-api-key-aqui`
3. **Cookie**: `ApiKey=tu-api-key-aqui`

### Ejemplo de petición con header:

```dart
final response = await http.get(
  Uri.parse('https://tu-servidor.com/api/mobile/emails'),
  headers: {
    'X-API-Key': 'tu-api-key',
    'Content-Type': 'application/json',
  },
);
```

## Endpoints Disponibles

### 1. Listar Cuentas de Email

**GET** `/api/mobile/accounts`

Obtiene todas las cuentas de email configuradas para la API Key.

**Respuesta exitosa (200):**
```json
{
  "success": true,
  "data": [
    {
      "id": 1,
      "email": "usuario@gmail.com",
      "provider": "Gmail",
      "providerName": "Gmail",
      "isActive": true,
      "createdAt": "2024-01-01T00:00:00Z",
      "lastUsedAt": "2024-01-15T10:30:00Z",
      "displayName": "Gmail Personal",
      "icon": "fab fa-google",
      "color": "bg-red-500"
    }
  ]
}
```

### 2. Listar Correos

**GET** `/api/mobile/emails`

Obtiene una lista paginada de correos del inbox.

**Query Parameters:**
- `page` (int, default: 1): Número de página
- `pageSize` (int, default: 20): Tamaño de página
- `search` (string, opcional): Búsqueda de texto
- `filter` (string, opcional): "all", "unread", "read"
- `sort` (string, opcional): "date", "subject", "from"
- `accountId` (string, opcional): ID de cuenta específica
- `provider` (string, opcional): "Gmail" o "Outlook365"

**Ejemplo:**
```
GET /api/mobile/emails?page=1&pageSize=20&filter=unread&accountId=1
```

**Respuesta exitosa (200):**
```json
{
  "success": true,
  "data": {
    "items": [
      {
        "id": "msg-123",
        "subject": "Asunto del correo",
        "from": "remitente@example.com",
        "to": "destinatario@example.com",
        "body": "Contenido del correo...",
        "receivedDateTime": "2024-01-15T10:30:00Z",
        "hasAttachments": false,
        "importance": "normal",
        "isRead": false
      }
    ],
    "page": 1,
    "pageSize": 20,
    "totalCount": 50,
    "totalPages": 3,
    "hasNext": true,
    "hasPrevious": false
  }
}
```

### 3. Obtener Correo por ID

**GET** `/api/mobile/emails/{id}`

Obtiene los detalles completos de un correo específico.

**Query Parameters:**
- `accountId` (string, opcional): ID de cuenta específica
- `provider` (string, opcional): "Gmail" o "Outlook365"

**Ejemplo:**
```
GET /api/mobile/emails/msg-123?accountId=1
```

**Respuesta exitosa (200):**
```json
{
  "success": true,
  "data": {
    "id": "msg-123",
    "subject": "Asunto del correo",
    "from": "remitente@example.com",
    "to": "destinatario@example.com",
    "body": "<html>Contenido completo...</html>",
    "receivedDateTime": "2024-01-15T10:30:00Z",
    "hasAttachments": true,
    "importance": "high",
    "isRead": false
  }
}
```

### 4. Buscar Correos

**GET** `/api/mobile/emails/search?q={query}`

Busca correos que coincidan con el término de búsqueda.

**Query Parameters:**
- `q` (string, requerido): Término de búsqueda
- `accountId` (string, opcional): ID de cuenta específica
- `provider` (string, opcional): "Gmail" o "Outlook365"

**Ejemplo:**
```
GET /api/mobile/emails/search?q=reunión&accountId=1
```

**Respuesta exitosa (200):**
```json
{
  "success": true,
  "data": [
    {
      "id": "msg-123",
      "subject": "Reunión de equipo",
      "from": "jefe@example.com",
      ...
    }
  ]
}
```

### 5. Responder Correo

**POST** `/api/mobile/emails/{id}/reply`

Envía una respuesta a un correo específico.

**Body:**
```json
{
  "replyContent": "Gracias por tu correo...",
  "cc": ["cc@example.com"],
  "bcc": ["bcc@example.com"],
  "accountId": "1",
  "provider": "Gmail"
}
```

**Respuesta exitosa (200):**
```json
{
  "success": true,
  "message": "Respuesta enviada exitosamente"
}
```

### 6. Eliminar Correo

**DELETE** `/api/mobile/emails/{id}`

Elimina un correo.

**Query Parameters:**
- `accountId` (string, opcional): ID de cuenta específica
- `provider` (string, opcional): "Gmail" o "Outlook365"

**Ejemplo:**
```
DELETE /api/mobile/emails/msg-123?accountId=1
```

**Respuesta exitosa (200):**
```json
{
  "success": true,
  "message": "Correo eliminado exitosamente"
}
```

### 7. Marcar como Leído/No Leído

**PUT** `/api/mobile/emails/{id}/read`

Marca un correo como leído o no leído.

**Body:**
```json
{
  "isRead": true
}
```

**Nota:** Esta funcionalidad está marcada como "No implementado aún" (501) y requiere implementación adicional en el servicio de email.

## Códigos de Estado HTTP

- **200 OK**: Petición exitosa
- **400 Bad Request**: Datos inválidos en la petición
- **401 Unauthorized**: API Key inválida o no proporcionada
- **404 Not Found**: Recurso no encontrado (cuenta, correo, etc.)
- **500 Internal Server Error**: Error interno del servidor
- **501 Not Implemented**: Funcionalidad no implementada aún

## Formato de Respuesta

Todas las respuestas siguen el formato `MobileApiResponse<T>`:

```json
{
  "success": true|false,
  "message": "Mensaje descriptivo (opcional)",
  "data": { ... },
  "error": "Mensaje de error (si success es false)",
  "statusCode": 200
}
```

## Manejo de Errores

### Error de Autenticación (401)
```json
{
  "success": false,
  "message": "API Key requerida. Proporcione X-API-Key header, query parameter 'apiKey' o cookie 'ApiKey'",
  "statusCode": 401
}
```

### Cuenta No Encontrada (404)
```json
{
  "success": false,
  "message": "No se encontró cuenta de email configurada. Por favor, configure una cuenta primero.",
  "statusCode": 404
}
```

### Error del Servidor (500)
```json
{
  "success": false,
  "message": "Error interno del servidor",
  "error": "Detalles del error",
  "statusCode": 500
}
```

## Ejemplo Completo en Flutter/Dart

```dart
import 'package:http/http.dart' as http;
import 'dart:convert';

class EmailApiService {
  final String baseUrl = 'https://tu-servidor.com/api/mobile';
  final String apiKey;

  EmailApiService(this.apiKey);

  Map<String, String> get headers => {
    'X-API-Key': apiKey,
    'Content-Type': 'application/json',
  };

  // Listar correos
  Future<Map<String, dynamic>> getEmails({
    int page = 1,
    int pageSize = 20,
    String? filter,
    String? accountId,
  }) async {
    final uri = Uri.parse('$baseUrl/emails')
        .replace(queryParameters: {
          'page': page.toString(),
          'pageSize': pageSize.toString(),
          if (filter != null) 'filter': filter,
          if (accountId != null) 'accountId': accountId,
        });

    final response = await http.get(uri, headers: headers);
    
    if (response.statusCode == 200) {
      return json.decode(response.body);
    } else {
      throw Exception('Error obteniendo correos: ${response.statusCode}');
    }
  }

  // Responder correo
  Future<Map<String, dynamic>> replyToEmail(
    String emailId,
    String replyContent, {
    String? accountId,
  }) async {
    final uri = Uri.parse('$baseUrl/emails/$emailId/reply');
    
    final body = json.encode({
      'replyContent': replyContent,
      if (accountId != null) 'accountId': accountId,
    });

    final response = await http.post(
      uri,
      headers: headers,
      body: body,
    );

    if (response.statusCode == 200) {
      return json.decode(response.body);
    } else {
      throw Exception('Error enviando respuesta: ${response.statusCode}');
    }
  }

  // Obtener cuentas
  Future<Map<String, dynamic>> getAccounts() async {
    final uri = Uri.parse('$baseUrl/accounts');
    final response = await http.get(uri, headers: headers);
    
    if (response.statusCode == 200) {
      return json.decode(response.body);
    } else {
      throw Exception('Error obteniendo cuentas: ${response.statusCode}');
    }
  }
}
```

## Notas Importantes

1. **Cuentas de Email**: Antes de usar los endpoints de correos, asegúrate de tener al menos una cuenta de email configurada. Las cuentas se configuran desde la aplicación web.

2. **Tokens de Acceso**: Los tokens de acceso se renuevan automáticamente cuando están próximos a expirar. Si una cuenta no está autenticada, recibirás un error 401.

3. **Múltiples Cuentas**: Puedes especificar qué cuenta usar mediante el parámetro `accountId` o `provider`. Si no se especifica, se usará la cuenta activa por defecto.

4. **Paginación**: Los endpoints de listado soportan paginación. Usa `page` y `pageSize` para controlar qué correos obtener.

5. **Funcionalidades Pendientes**: Algunas funcionalidades como "Marcar como leído" y "Enviar correo nuevo" están marcadas como no implementadas (501) y requerirán desarrollo adicional.
