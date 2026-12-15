# ZURQEN

CRM/ERP para empresas mexicanas: cotización, facturación CFDI 4.0 y contabilidad electrónica SAT.
Diseño, arquitectura, plan de sprints, PRD y SRS en `docs/` (copia en el repositorio de
https://claude.ai/artifact/Hxp2gAEYinXggmwRMQmxwh); un cambio de requisito actualiza `docs/` en el mismo PR.
Los requisitos tienen ID (`HU-*` en el PRD, `RF-*` / `RNF-*` en el SRS); cítalos en PRs y pruebas.

Todo el código, comentarios, mensajes de error y textos de interfaz van en español de México.

## Stack

- Backend: .NET 10 (ASP.NET Core, Minimal APIs), EF Core 10 + Npgsql, PostgreSQL 17+.
- Frontend: React + TypeScript + Vite en `frontend/`; apps nativas con Tauri 2 en `frontend/src-tauri/`.
- La V1 (marzo de 2027) es solo web, en servidor propio accesible desde internet; las apps nativas llegan después de la V2.

## Comandos

```bash
dotnet build backend
dotnet test backend                                   # usa la base zurqen_test con el rol zurqen_app
dotnet run --project backend/src/Zurqen.Api           # http://localhost:5080
cd backend && dotnet ef migrations add <Nombre> --project src/Zurqen.Nucleo --output-dir Infraestructura/Datos/Migraciones
cd backend && dotnet ef database update --project src/Zurqen.Nucleo
pnpm --dir frontend dev                               # http://localhost:5173
pnpm --dir frontend api:tipos                         # tipos TS desde backend/openapi/v1.json (lo escribe dotnet build)
pnpm --dir frontend build && pnpm --dir frontend lint
pnpm --dir frontend tauri dev                         # app de escritorio
```

`dotnet ef` solo funciona desde `backend/`: es una herramienta local declarada en `backend/dotnet-tools.json`
(la primera vez, `dotnet tool restore`).
Para migrar `zurqen_test`, define `ZURQEN_MIGRACIONES_CS` con el rol `zurqen_owner` (ver README).

## Arquitectura: monolito modular

Módulos: Núcleo y Fiscal (base compartida), Comercial, Facturación, Impuestos (V1) y Contabilidad (V2).
Hosts: `Zurqen.Api` (HTTP) y `Zurqen.Worker` (outbox, timbrado, descarga SAT, recordatorios; se crea en el S1).

Reglas de dependencia, que deben verificar pruebas de arquitectura:

1. Un módulo solo referencia el proyecto `Zurqen.<Modulo>.Contratos` de otro, nunca su implementación ni sus tablas.
2. Consultas entre módulos: síncronas, por interfaces en `Contratos`.
3. Efectos en otro módulo: eventos de integración escritos en la tabla outbox dentro de la misma transacción;
   el Worker los entrega con reintentos y cada consumidor es idempotente.
4. Núcleo y Fiscal no dependen de ningún otro módulo.
5. Los hosts solo componen módulos; sin lógica de negocio.

Dentro de un módulo: `Dominio/` (sin EF Core ni ASP.NET), `Aplicacion/`, `Infraestructura/`, `Endpoints/`.
Cada módulo implementa `IModulo` (registra servicios y rutas bajo `/api/v1/<modulo>`); el host solo los recorre.
Estado actual (S0): solo existe `backend/src/Zurqen.Nucleo` con tablas en el esquema `public`;
en el S1 se mueve a `backend/src/Modulos/Nucleo/` y al esquema `nucleo`.

Patrones del Núcleo, a seguir en los demás módulos:

- Entidades heredan de `Entidad` (UUID v7) o `EntidadDeEmpresa`; setters privados y fábricas que regresan
  `Resultado<T>`. Conceptos con reglas propias son objetos de valor (ej. `Prefijo`).
- Errores esperados: `ErrorDeValidacion` (400), `ErrorNoEncontrado` (404), `ErrorDeConflicto` (409),
  `ErrorDeRegla` (422). Solo `ResultadoHttp` los traduce a ProblemDetails.
- Un caso de uso = un `IManejador<TSolicitud, TRespuesta>` que depende de interfaces (repositorio,
  `IUnidadDeTrabajo`); se prueba con dobles en memoria. Los endpoints solo traducen HTTP ↔ caso de uso.
- Listados con `SolicitudDePagina` / `Pagina<T>` (cursor opaco sobre el id).

## Multiempresa (no romper)

- Toda tabla de negocio lleva `empresa_id`, RLS habilitado **y** `FORCE ROW LEVEL SECURITY`, con la política
  `empresa_id = app_empresa_actual()` en `USING` y `WITH CHECK`. Crea las políticas en la misma migración que la tabla
  y otorga permisos a `zurqen_app`.
- `EmpresaRlsInterceptor` fija `app.empresa_id` en cada conexión; sin empresa activa no se ve ninguna fila.
- La API corre con `zurqen_app` (sin `BYPASSRLS`). Nunca uses `postgres` ni `zurqen_owner` en la API ni en las pruebas:
  esos roles ocultarían una fuga de datos.
- Cada tabla nueva necesita una prueba de aislamiento entre dos empresas, como en
  `backend/tests/Zurqen.Nucleo.Tests/AislamientoMultiempresaTests.cs`.
- El encabezado `X-Empresa-Id` solo se acepta en Development; en producción la empresa viene del claim `empresa_id`.

## Convenciones

- Dinero: `decimal` en C#; `numeric(18,6)` para precios unitarios y `numeric(18,2)` para importes; nunca `double`/`float`.
  En JSON los montos viajan como texto (`"1234.50"`). Solo el servidor calcula totales.
- Impuestos: un único motor de cálculo en el módulo Fiscal (reglas de redondeo del Anexo 20), usado por cotización y CFDI.
- IDs: `Guid.CreateVersion7()`. Folios: tomados de la serie con bloqueo de fila, sin huecos ni duplicados.
- Fechas: `timestamptz`/`DateTimeOffset` en UTC; la fecha del CFDI es la hora local del lugar de expedición.
- Base de datos: nombres en snake_case (EFCore.NamingConventions), un esquema y un DbContext por módulo.
  Un CFDI timbrado o una póliza contabilizada nunca se editan ni se borran.
- API: `/api/v1/<modulo>/<recurso>`, errores con ProblemDetails, enums como texto, paginación por cursor.
  Timbrar y registrar pagos exigen el encabezado `Idempotency-Key`.
- Validación y reglas de negocio regresan resultados (400/409/422); las excepciones son para fallas inesperadas.
- Frontend: los tipos de la API se generan desde `/openapi/v1.json`; no escribas tipos de la API a mano.
  Código por módulo en `frontend/src/modulos/<modulo>/`, lo compartido en `frontend/src/compartido/`.
- Pruebas: dominio con pruebas unitarias; persistencia y RLS contra PostgreSQL real (sin bases en memoria);
  CFDI validado contra el XSD del SAT y el sandbox del PAC.
- Secretos: nunca en el repositorio. Las contraseñas de `appsettings.Development.json` son locales y
  se mueven a `dotnet user-secrets` en el S1.

## Git

- Trunk-based: ramas cortas `feat/<modulo>-<tema>` o `fix/<tema>`, PR con revisión y CI en verde para entrar a `main`.
- Mensajes de commit en español, en imperativo.

## Definition of Done

Revisado en PR, CI en verde, pruebas de la regla nueva, migraciones aplicadas, endpoint en OpenAPI
(con `Produces*`) y tipos del frontend regenerados, probado en el navegador (la V1 es solo web),
RLS y prueba de aislamiento en cada tabla nueva.
