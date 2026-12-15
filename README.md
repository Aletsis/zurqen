# ZURQEN

CRM/ERP para empresas mexicanas: cotización, facturación CFDI 4.0 y contabilidad electrónica SAT.
Diseño, arquitectura, plan de sprints, PRD y SRS: [`docs/`](docs/README.md).

## Estructura

| Carpeta | Contenido |
| --- | --- |
| `frontend/` | Interfaz React + TypeScript + Vite (web): `src/compartido/` y `src/modulos/<modulo>/` |
| `frontend/herramientas/tipos-api` | Genera `src/compartido/api/esquema.ts` desde el OpenAPI del backend |
| `frontend/src-tauri/` | Shell Tauri 2: Windows, macOS, Linux, Android, iOS |
| `backend/src/Zurqen.Api` | Host HTTP (puerto 5080): solo compone módulos |
| `backend/openapi/v1.json` | Documento OpenAPI que escribe cada `dotnet build` |
| `backend/src/Zurqen.Nucleo` | Módulo Núcleo en capas (`Dominio`, `Aplicacion`, `Infraestructura`, `Endpoints`): empresas, series, multiempresa con RLS |
| `backend/tests/` | Unitarias de dominio y casos de uso; integración (RLS, repositorios, API) contra PostgreSQL real |

## Requisitos

- Node.js y pnpm
- Rust (stable) y, en Linux, `webkit2gtk-4.1`
- .NET SDK 10 con ASP.NET Core (en Arch: `dotnet-sdk aspnet-runtime aspnet-targeting-pack`)
- PostgreSQL 17 o posterior

## Base de datos (una sola vez)

Dos roles: `zurqen_owner` es dueño de las tablas y corre migraciones; `zurqen_app` es el que usa la API.
El aislamiento entre empresas lo hace PostgreSQL Row-Level Security con la variable `app.empresa_id`.

```bash
psql -U postgres -h localhost <<'SQL'
CREATE ROLE zurqen_owner LOGIN PASSWORD 'zurqen_owner_dev';
CREATE ROLE zurqen_app LOGIN PASSWORD 'zurqen_app_dev' NOSUPERUSER NOBYPASSRLS;
CREATE DATABASE zurqen OWNER zurqen_owner;
CREATE DATABASE zurqen_test OWNER zurqen_owner;
SQL
```

```bash
cd backend
dotnet tool restore
dotnet ef database update --project src/Zurqen.Nucleo
ZURQEN_MIGRACIONES_CS="Host=localhost;Database=zurqen_test;Username=zurqen_owner;Password=zurqen_owner_dev" dotnet ef database update --project src/Zurqen.Nucleo
```

Las contraseñas anteriores son solo para desarrollo local.

## Desarrollo

```bash
dotnet run --project backend/src/Zurqen.Api   # API en http://localhost:5080
```

```bash
cd frontend
pnpm install
pnpm dev          # web en http://localhost:5173
pnpm tauri dev    # app de escritorio
```

```bash
dotnet test backend   # pruebas (usan la base zurqen_test)
```

Al cambiar un endpoint: `dotnet build backend` regenera `backend/openapi/v1.json` y `pnpm --dir frontend api:tipos`
(también incluido en `pnpm build`) regenera los tipos del frontend. Ambos archivos se versionan.

La URL de la API se configura con `VITE_API_URL` (por defecto `http://localhost:5080`).
En desarrollo, la empresa activa se envía con el encabezado `X-Empresa-Id`; fuera de Development
solo se acepta el claim `empresa_id` del token.

Para móvil: `pnpm tauri android init` / `pnpm tauri ios init` (iOS requiere macOS con Xcode).

## Integración continua

Cada PR y cada push a `main` corren `.github/workflows/ci.yml`: build sin advertencias, migraciones en una base
vacía, pruebas contra PostgreSQL 17 con el rol `zurqen_app`, contrato OpenAPI y tipos del frontend al día, lint
y auditoría de dependencias. Dependabot propone actualizaciones cada semana; la plantilla de PR trae la lista
de autorrevisión de la Definition of Done.
