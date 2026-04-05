# Inventario PRO — Aplicación Web ASP.NET Core para IIS

Sistema web para gestión y control de inventario con carga desde Excel, edición inline y exportación.

---

## Requisitos

| Componente | Versión mínima |
|---|---|
| .NET SDK | 8.0 |
| Visual Studio | 2022 (o VS Code con extensión C#) |
| IIS | 10.0 (Windows Server 2016+) |
| ASP.NET Core Hosting Bundle | 8.x |

---

## Estructura del Proyecto

```
InventarioWeb/
├── Controllers/
│   └── HomeController.cs       ← Lógica principal (carga, edición, export)
├── Models/
│   └── InventarioItem.cs       ← Modelo de datos
├── Views/
│   ├── Shared/
│   │   └── _Layout.cshtml      ← Layout general
│   └── Home/
│       └── Index.cshtml        ← Vista principal con grilla
├── wwwroot/
│   └── css/
│       └── site.css            ← Estilos completos
├── Program.cs                  ← Configuración de la app
├── appsettings.json
├── web.config                  ← Configuración IIS
└── InventarioWeb.csproj        ← Paquetes NuGet (ClosedXML, EPPlus)
```

---

## Cómo compilar y publicar

### Opción A — Visual Studio 2022

1. Abrir `InventarioWeb.csproj` en Visual Studio
2. Restaurar paquetes NuGet (se hace automáticamente)
3. Ir a **Build → Publish**
4. Seleccionar perfil **IIS / Folder**
5. Publicar en `C:\inetpub\wwwroot\Inventario` (o la ruta deseada)

### Opción B — Línea de comandos

```bash
# Restaurar paquetes
dotnet restore

# Compilar
dotnet build --configuration Release

# Publicar (genera carpeta lista para IIS)
dotnet publish --configuration Release --output C:\publish\Inventario
```

---

## Configuración en IIS

### Paso 1 — Instalar el Hosting Bundle
Descargar e instalar **ASP.NET Core Runtime 8.x Hosting Bundle** desde:
https://dotnet.microsoft.com/download/dotnet/8.0

Reiniciar IIS después de la instalación:
```
iisreset
```

### Paso 2 — Crear el sitio en IIS
1. Abrir **IIS Manager**
2. Clic derecho en **Sites → Add Website**
3. Completar los campos:
   - **Site name**: `InventarioPro`
   - **Physical path**: ruta donde publicaste la app (ej: `C:\inetpub\wwwroot\Inventario`)
   - **Port**: 80 (o el deseado)
4. En **Application Pool**: seleccionar o crear un pool con **No Managed Code**

### Paso 3 — Permisos de la carpeta
Dar permisos de **escritura** a `IIS AppPool\NombreDelPool` sobre la carpeta de la app (necesario para sesiones de archivos temporales).

### Paso 4 — Verificar
Navegar a `http://localhost` (o el puerto configurado). La aplicación debe cargar correctamente.

---

## Uso de la aplicación

### Formato del Excel de entrada
El archivo debe tener encabezados en la fila 1 y datos desde la fila 2:

| Columna A | Columna B | Columna C |
|---|---|---|
| Código Leído | Cantidad Leída | Fecha/Hora de Lectura |
| ABC-001 | 15.50 | 01/03/2025 08:30:00 |
| XYZ-099 | 3 | 2025-03-01 09:15:00 |

- La fecha puede estar en formato Excel nativo o como texto `dd/MM/yyyy HH:mm:ss`
- Se aceptan `.xlsx` y `.xls`

### Flujo de trabajo
1. **Cargar** → Seleccionar o arrastrar el archivo Excel
2. **Filtrar** → Usar el panel de fechas para filtrar la grilla
3. **Editar** → Clic en ✎ por fila para editar Descripción, Observaciones y Cantidad Ajustada
4. **Guardar** → Botón "Guardar Cambios" persiste en sesión del servidor
5. **Exportar** → Botón "Exportar Excel" descarga el resultado filtrado/editado

---

## Dependencias NuGet

| Paquete | Versión | Uso |
|---|---|---|
| ClosedXML | 0.102.3 | Lectura y escritura de Excel |
| EPPlus | 7.3.0 | Soporte adicional de formatos |

---

## Notas técnicas

- Los datos cargados se almacenan en **sesión de servidor** (memoria). Al cerrar el navegador o expirar la sesión (2 horas), los datos se pierden.
- Para persistencia permanente, integrar con SQL Server agregando `Entity Framework Core`.
- El límite de carga de archivos está configurado en **20 MB** (ajustable en `web.config` y `HomeController.cs`).
