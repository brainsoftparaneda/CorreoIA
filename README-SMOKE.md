# Pruebas de Humo (Smoke Tests)

Este proyecto incluye dos maneras de realizar pruebas de humo:

- Proyecto de pruebas `EmailAIReplyAssistant.SmokeTests` (xUnit + WebApplicationFactory)
- Script de shell `Scripts/smoke-test.sh` basado en `curl`

## Script curl (rápido y sin dependencias)

Variables de entorno:
- `BASE_URL`: URL base del servicio (por defecto `http://192.168.100.63:5002`)
- `API_KEY`: opcional, se envía en el header `X-API-Key`
- `BEARER`: opcional, se envía en el header `Authorization: Bearer ...`

Ejemplos:

```bash
# Sin autenticación (debe responder 401 en endpoints protegidos)
BASE_URL=http://192.168.100.63:5002 ./Scripts/smoke-test.sh

# Con X-API-Key
BASE_URL=http://192.168.100.63:5002 API_KEY=tu_api_key ./Scripts/smoke-test.sh

# Con Bearer JWT
BASE_URL=http://192.168.100.63:5002 BEARER=tu_token_jwt ./Scripts/smoke-test.sh
```

El script verifica:
- `/swagger/v1/swagger.json` → 200 si el servicio está corriendo
- `/api/emails` y `/api/mobile/accounts` → 401 sin auth, 200 con auth
- Páginas principales del frontend (Home y Auth) → 200/302

## Proyecto xUnit (in-memory)

El proyecto `EmailAIReplyAssistant.SmokeTests` arranca la aplicación en memoria usando `WebApplicationFactory<Program>` y:
- Verifica `/swagger/v1/swagger.json` (200)
- Verifica `/api/emails` y `/api/mobile/accounts` (401 sin auth)
- Pruebas de páginas MVC básicas (Home, Auth, estáticos)

Comandos:

```bash
# Construir y ejecutar pruebas (solución API)
dotnet test EmailAIReplyAssistant.Api.sln

# Construir y ejecutar solo el proyecto de pruebas
dotnet test EmailAIReplyAssistant.SmokeTests/EmailAIReplyAssistant.SmokeTests.csproj
```

Notas:
- Si el script `curl` devuelve `ERR`, asegúrate de que la app esté corriendo y accesible en `BASE_URL`.
- Si las pruebas xUnit fallan por paquetes no encontrados, ejecuta `dotnet restore` y verifica que el SDK sea compatible (`net8.0`).
