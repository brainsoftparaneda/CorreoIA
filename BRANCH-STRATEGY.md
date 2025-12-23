# Estrategia de Ramas para Deployment en Azure

## Ramas Principales

### `master` / `main`
- **Propósito**: Aplicación Web Principal (CorreoIA)
- **App Service**: `CorreoIA`
- **Proyecto**: `EmailAIReplyAssistant.csproj`
- **Deployment**: Automático desde esta rama

### `ApiMobile`
- **Propósito**: API REST para Aplicaciones Móviles
- **App Service**: `ApiMobile`
- **Proyecto**: `EmailAIReplyAssistant.Api/EmailAIReplyAssistant.Api.csproj`
- **Deployment**: Automático desde esta rama

## Flujo de Trabajo

### Desarrollo de CorreoIA
1. Trabajar en la rama `master`
2. Hacer commits y push
3. Azure App Service `CorreoIA` se despliega automáticamente

### Desarrollo de ApiMobile
1. Trabajar en la rama `ApiMobile`
2. Hacer commits y push
3. Azure App Service `ApiMobile` se despliega automáticamente

### Cambios Compartidos
Si necesitas hacer cambios en proyectos compartidos (`Core`, `Data`, `Models`):
1. Hacer el cambio en la rama correspondiente
2. Hacer merge a la otra rama cuando sea necesario
3. O crear una rama de feature y hacer merge a ambas

## Estructura de Archivos de Deployment

### CorreoIA (master)
```
/
├── .deployment          # Apunta a EmailAIReplyAssistant.csproj
├── web.config           # Configuración IIS
├── azure-pipelines.yml  # Pipeline para CorreoIA
└── README-AZURE.md      # Documentación de deployment
```

### ApiMobile (rama ApiMobile)
```
/
├── EmailAIReplyAssistant.Api/
│   ├── .deployment      # Apunta a EmailAIReplyAssistant.Api.csproj
│   ├── web.config       # Configuración IIS
│   ├── azure-pipelines.yml  # Pipeline para ApiMobile
│   └── README-AZURE.md  # Documentación de deployment
└── deploy-api-mobile.sh # Script de deployment manual
```

## Comandos Útiles

### Crear/Actualizar rama ApiMobile
```bash
# Crear rama desde master
git checkout master
git pull origin master
git checkout -b ApiMobile

# O si ya existe
git checkout ApiMobile
git merge master  # Para traer cambios de master
```

### Sincronizar cambios compartidos
```bash
# Desde ApiMobile, traer cambios de master
git checkout ApiMobile
git merge master

# O desde master, traer cambios de ApiMobile
git checkout master
git merge ApiMobile
```

### Deployment Manual
```bash
# ApiMobile
./deploy-api-mobile.sh

# CorreoIA
./deploy-correoia.sh
```

## Configuración de Azure DevOps / GitHub Actions

### CorreoIA Pipeline
- **Trigger**: Push a `master` o `main`
- **Project**: `EmailAIReplyAssistant.csproj`
- **Target**: App Service `CorreoIA`

### ApiMobile Pipeline
- **Trigger**: Push a `ApiMobile`
- **Project**: `EmailAIReplyAssistant.Api/EmailAIReplyAssistant.Api.csproj`
- **Target**: App Service `ApiMobile`

## Notas Importantes

1. **JWT Secret Key**: Debe ser **idéntico** en ambos App Services
2. **Connection String**: Puede ser la misma base de datos o diferentes
3. **CORS**: ApiMobile debe tener configurado CORS para permitir requests desde CorreoIA
4. **Variables de Entorno**: Configurar en Azure Portal > Configuration > Application Settings

