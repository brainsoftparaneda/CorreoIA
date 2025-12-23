# Configuración de Tailwind CSS

Este proyecto usa Tailwind CSS compilado para producción en lugar del CDN.

## ⚠️ Importante: Primera vez

Si tienes problemas de permisos con npm, ejecuta primero:
```bash
sudo chown -R $(whoami) ~/.npm
```

## Instalación

1. Instala Node.js (si no lo tienes instalado):
   - Descarga desde: https://nodejs.org/

2. Instala las dependencias:
   ```bash
   npm install
   ```
   
   O usa el script automatizado:
   ```bash
   ./build-tailwind.sh
   ```

## Compilación

### Compilar CSS para producción:
```bash
npm run build-css
```

### Modo watch (desarrollo):
```bash
npm run watch-css
```

El CSS compilado se generará en `wwwroot/css/tailwind.css`.

## Archivos importantes

- `tailwind.config.js` - Configuración de Tailwind (colores, fuentes, etc.)
- `wwwroot/css/input.css` - Archivo fuente de Tailwind (directivas @tailwind)
- `wwwroot/css/tailwind.css` - CSS compilado (generado automáticamente)
- `package.json` - Dependencias y scripts de npm

## Notas

- El archivo `wwwroot/css/tailwind.css` está en `.gitignore` y debe ser compilado antes de desplegar.
- Para desarrollo, puedes usar `npm run watch-css` para compilar automáticamente cuando cambies archivos.
- La configuración de Tailwind está en `tailwind.config.js`.
- El archivo fuente está en `wwwroot/css/input.css`.
- **IMPORTANTE**: Después de cambiar clases de Tailwind en las vistas, ejecuta `npm run build-css` para regenerar el CSS.

