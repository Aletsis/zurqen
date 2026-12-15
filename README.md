# ZURQEN

CRM/ERP para empresas mexicanas: cotización, facturación CFDI 4.0 y contabilidad electrónica SAT.
Diseño: https://claude.ai/artifact/Hxp2gAEYinXggmwRMQmxwh

## Estructura

| Carpeta | Contenido |
| --- | --- |
| `frontend/` | Interfaz React + TypeScript + Vite (web) |
| `frontend/src-tauri/` | Shell Tauri 2: Windows, macOS, Linux, Android, iOS |
| `backend/src/Zurqen.Api` | API ASP.NET Core 10 (puerto 5080) |
| `backend/src/Zurqen.Nucleo` | Módulo núcleo: empresas, series, multiempresa con RLS, EF Core y migraciones |
| `backend/tests/` | Pruebas de aislamiento multiempresa y de la API contra PostgreSQL real |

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

La URL de la API se configura con `VITE_API_URL` (por defecto `http://localhost:5080`).
En desarrollo, la empresa activa se envía con el encabezado `X-Empresa-Id`; fuera de Development
solo se acepta el claim `empresa_id` del token.

Para móvil: `pnpm tauri android init` / `pnpm tauri ios init` (iOS requiere macOS con Xcode).
