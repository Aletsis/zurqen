# ZURQEN

Plataforma de gestión para PyMEs mexicanas de distintos ramos, con módulos que cada empresa activa y varias sucursales:
primero cotización, facturación CFDI 4.0, impuestos y contabilidad electrónica SAT; después punto de venta, pedidos,
almacenes, RRHH y más.
Diseño, arquitectura, plan de sprints, PRD y SRS: [`docs/`](docs/README.md). Reglas para escribir código:
[`CLAUDE.md`](CLAUDE.md).

**Estado (diciembre de 2026)**: sprint 2, datos para facturar. Ya funcionan, en navegador, el acceso seguro (segundo factor,
funciones, permisos y bitácora), los módulos activables, los catálogos del SAT, los datos fiscales y el logotipo de la
empresa, las sucursales, las series de folios, el CSD y la e.firma, y los clientes. Los productos llegan en el resto del S2 ([calendario](docs/arquitectura-y-sprints.md#calendario)).

## Contenido

- [Estructura](#estructura)
- [Requisitos](#requisitos)
- [Base de datos](#base-de-datos-una-sola-vez) y [secretos](#secretos-una-sola-vez), una sola vez
- [Desarrollo](#desarrollo): correr, probar y la primera empresa
- [Integración continua](#integración-continua)

## Estructura

| Carpeta | Contenido |
| --- | --- |
| `frontend/` | Interfaz React + TypeScript + Vite (web): `src/compartido/` (API, sesión, consultas, formularios, catálogos, componentes) y `src/modulos/<modulo>/` |
| `frontend/src/modulos/configuracion` | Pantallas de Configuración: empresa, sucursales, usuarios, funciones y permisos, bitácora |
| `frontend/src/modulos/comercial` | Pantallas de Comercial: clientes |
| `frontend/src/pruebas` | Ayudas de Vitest compartidas (contexto, sesión, permisos) |
| `frontend/herramientas/tipos-api` | Genera `src/compartido/api/esquema.ts` desde el OpenAPI del backend |
| `frontend/src-tauri/` | Shell Tauri 2: Windows, macOS, Linux, Android, iOS |
| `backend/src/Zurqen.Api` | Host HTTP (puerto 5080): solo compone módulos |
| `backend/src/Zurqen.Worker` | Host de tareas y comandos de consola: solo compone módulos, sin endpoints |
| `backend/openapi/v1.json` | Documento OpenAPI que escribe cada `dotnet build` |
| `backend/src/Compartido/Zurqen.Compartido` | Clases base de todos los módulos (`Entidad`, `Resultado`, `IManejador`, `Pagina`, RLS); no es módulo |
| `backend/src/Modulos/Nucleo/Zurqen.Nucleo` | Módulo Núcleo en capas (`Dominio`, `Aplicacion`, `Infraestructura`, `Endpoints`), esquema `nucleo`: empresas, series, usuarios, sesión y segundo factor, funciones y permisos, bitácora, multiempresa con RLS |
| `backend/src/Modulos/Nucleo/Zurqen.Nucleo.Contratos` | Lo único del Núcleo que otros módulos pueden referenciar |
| `backend/src/Modulos/Fiscal/Zurqen.Fiscal` | Módulo Fiscal, esquema `fiscal`: catálogos del SAT |
| `backend/src/Modulos/Comercial/Zurqen.Comercial` | Módulo Comercial, esquema `comercial`: clientes; se activa por empresa |
| `backend/herramientas/migraciones.sh` | Aplica o verifica las migraciones de cada módulo, en orden |
| `backend/herramientas/cobertura.sh` | Corre las pruebas, une la cobertura y falla bajo 80 % |
| `backend/tests/` | Un proyecto por módulo y por host (`Zurqen.<Nombre>.Tests`): unitarias de dominio y casos de uso; integración (RLS, repositorios, API) contra PostgreSQL real. `Zurqen.Arquitectura.Tests`: reglas de dependencia |

## Requisitos

- Node.js y pnpm
- Rust (stable) y, en Linux, `webkit2gtk-4.1`
- .NET SDK 10 con ASP.NET Core (en Arch: `dotnet-sdk aspnet-runtime aspnet-targeting-pack`)
- PostgreSQL 17 o posterior

## Base de datos (una sola vez)

Tres roles: `zurqen_owner` es dueño de las tablas y corre migraciones; `zurqen_app` es el que usa la API;
`zurqen_catalogos` solo escribe los catálogos del SAT (comando `importar-catalogos`). El aislamiento entre empresas lo
hace PostgreSQL Row-Level Security con la variable `app.empresa_id`. Crea los roles antes de migrar: cada migración da
sus permisos solo a los roles que ya existen.

```bash
psql -U postgres -h localhost <<'SQL'
CREATE ROLE zurqen_owner LOGIN PASSWORD 'zurqen_owner_dev';
CREATE ROLE zurqen_app LOGIN PASSWORD 'zurqen_app_dev' NOSUPERUSER NOBYPASSRLS;
CREATE ROLE zurqen_catalogos LOGIN PASSWORD 'zurqen_catalogos_dev' NOSUPERUSER NOBYPASSRLS;
CREATE DATABASE zurqen OWNER zurqen_owner;
CREATE DATABASE zurqen_test OWNER zurqen_owner;
SQL
```

Si tus bases son del S1 y ya tienen los dos primeros roles, crea solo `zurqen_catalogos` antes de aplicar la migración
de Fiscal (S2 · PR 2).

```bash
cd backend
dotnet tool restore
herramientas/migraciones.sh aplicar
ZURQEN_MIGRACIONES_CS="Host=localhost;Database=zurqen_test;Username=zurqen_owner;Password=zurqen_owner_dev" herramientas/migraciones.sh aplicar
```

Cada módulo tiene su esquema y su historial de migraciones (`<esquema>.__ef_migraciones`); el script los migra en
orden, empezando por el Núcleo. Las contraseñas anteriores son solo para desarrollo local.

### Recrear las bases locales (una vez, al pasar al S1)

En el S1 el Núcleo pasó del esquema `public` a `nucleo` con una migración `Inicial` regenerada. Las bases creadas en el
S0 no se pueden migrar: bórralas y créalas de nuevo (no hay datos que conservar), y luego corre los comandos de arriba.

```bash
psql -U postgres -h localhost <<'SQL'
DROP DATABASE IF EXISTS zurqen;
DROP DATABASE IF EXISTS zurqen_test;
CREATE DATABASE zurqen OWNER zurqen_owner;
CREATE DATABASE zurqen_test OWNER zurqen_owner;
SQL
```

## Secretos (una sola vez)

Ninguna contraseña vive en el repositorio. La cadena de conexión de desarrollo se guarda con `dotnet user-secrets`
(fuera del repositorio, en tu carpeta de usuario); la API y el Worker comparten el mismo almacén (`UserSecretsId`
`zurqen`), así que basta con definirla una vez:

```bash
cd backend
dotnet user-secrets set ConnectionStrings:Zurqen "Host=localhost;Database=zurqen;Username=zurqen_app;Password=zurqen_app_dev" --project src/Zurqen.Api
dotnet user-secrets list --project src/Zurqen.Worker   # la misma cadena
dotnet user-secrets set ConnectionStrings:CatalogosSat "Host=localhost;Database=zurqen;Username=zurqen_catalogos;Password=zurqen_catalogos_dev" --project src/Zurqen.Worker
```

### Catálogos del SAT (RF-FIS-01)

Descarga el `catCFDI_V_4_AAAAMMDD.xls` vigente de la página del Anexo 20 del SAT
(http://omawww.sat.gob.mx/tramitesyservicios/Paginas/anexo_20.htm) e impórtalo con el Worker. Volver a correrlo con el
mismo archivo no cambia nada; con una versión nueva, actualiza lo que cambió y registra la versión del SAT en
`fiscal.importaciones_de_catalogo`:

```bash
dotnet run --project backend/src/Zurqen.Worker -- importar-catalogos --archivo ~/Descargas/catCFDI_V_4_20261204.xls
```

El comando usa `ConnectionStrings:CatalogosSat` (rol `zurqen_catalogos`); la API y el Worker arrancan sin ella. Fuera de
desarrollo se pasa solo al correr el comando (`ConnectionStrings__CatalogosSat=...`).

Las llaves de Data Protection (cifran la cookie de sesión y los tokens de Identity) van en la carpeta de
`Zurqen:Llaves:Carpeta`. En desarrollo es opcional: sin ella se usa `~/.aspnet/DataProtection-Keys`.

El modo de instalación (RNF-SEG-06) va en `Zurqen:Instalacion`: `Dedicada` (un solo dueño y sus empresas, como la V1)
o `Compartida` (SaaS). En desarrollo, si falta, es `Dedicada`.

Los archivos de las empresas (el logotipo, y el XML y el PDF de cada factura timbrada) van en la carpeta de `Zurqen:Archivos:Carpeta`, con una subcarpeta por
empresa. En desarrollo es opcional: sin ella se usa `Zurqen/archivos` en la carpeta de datos del usuario
(`~/Library/Application Support` en macOS, `~/.local/share` en Linux).

La llave maestra cifra el CSD, la e.firma y sus contraseñas (RNF-SEG-03). En desarrollo se guarda una vez; sin ella todo
funciona menos subir certificados y timbrar. Si la cambias, vuelve a subir los que ya tenías:

```bash
dotnet user-secrets set Zurqen:LlaveMaestra:Valor "$(openssl rand -base64 32)" --project backend/src/Zurqen.Api
```

### Timbrar en desarrollo (RF-FAC-03, RF-FAC-10)

Timbrar necesita la llave maestra, el CSD de la empresa y **el Worker corriendo** (`dotnet run --project backend/src/Zurqen.Worker`):
sin él, la factura se queda «Por timbrar». En Configuración › PAC elige el PAC simulado, que solo existe en desarrollo y cuyos
timbres no valen nada. Lo que escribas como token o contraseña decide cómo se porta:

| Token o contraseña | Qué hace |
|---|---|
| `rechazar` | Rechaza todo lo que se le manda |
| `sin-respuesta` | Nunca contesta y no timbra |
| `respuesta-perdida` | Timbra, pero se pierde la primera respuesta de cada factura |
| `sin-timbres` | Detiene la cuenta por falta de timbres |
| `credenciales-invalidas` | Detiene la cuenta por credenciales malas |
| Cualquier otra cosa | Timbra |

El simulado recuerda lo que timbró solo mientras el Worker siga corriendo.

### Fuera de desarrollo

La configuración llega por variables de entorno del servicio, legibles solo por su usuario
(`ConnectionStrings__Zurqen`, `Zurqen__Llaves__Carpeta`, `Zurqen__Archivos__Carpeta`, `Zurqen__LlaveMaestra__Carpeta`,
`Zurqen__Instalacion`). La API no arranca, y dice por qué, si:

- falta `Zurqen:Llaves:Carpeta`: sin ella las llaves se perderían al reiniciar y se cerrarían todas las sesiones.
  La carpeta queda fuera del repositorio y solo la lee el usuario del servicio (`chmod 700`), porque en Linux las llaves
  se guardan sin cifrar;
- falta `Zurqen:Archivos:Carpeta` o no es una ruta absoluta. El Worker tampoco arranca, y debe usar la misma carpeta que
  la API. Va fuera del repositorio, solo la lee el usuario del servicio y se respalda junto con la base: la base solo
  guarda el nombre de cada archivo;
- falta `Zurqen:LlaveMaestra:Carpeta`, no tiene ninguna llave, otro usuario del servidor puede leerla o la llave viene en
  `Zurqen:LlaveMaestra:Valor`. El Worker hace la misma revisión y usa la misma carpeta (ver abajo);
- la cadena de conexión usa `postgres` o `zurqen_owner`, o no dice el usuario: la aplicación solo se conecta con
  `zurqen_app`, que no puede saltarse el aislamiento entre empresas. El Worker hace la misma revisión del rol;
- falta `Zurqen:Instalacion` o no es `Dedicada` ni `Compartida` (en cualquier entorno, si el valor no es ninguno de los
  dos). El Worker tampoco arranca.

La carpeta de la llave maestra lleva un archivo por versión. Para crear la primera, como el usuario del servicio:

```bash
install -d -m 700 /etc/zurqen/llave-maestra
(umask 077 && openssl rand -base64 32 > /etc/zurqen/llave-maestra/1.llave)
```

Guarda una copia **aparte de los respaldos de la base**: juntas, quien las obtenga puede abrir el CSD y la e.firma; y sin
la llave, cada empresa tiene que volver a subirlos. Para cambiarla, agrega `2.llave` y reinicia la API y el Worker: lo
nuevo se cifra con ella. No borres la anterior, que sigue abriendo lo que ya cifró.

La base guarda el modo con que arrancó la primera vez (`nucleo.instalacion`). Desde entonces, la API y el Worker no
arrancan si la configuración dice otro, ni si no pueden leer la base para revisarlo. Para cambiarlo a propósito:

```bash
dotnet run --project backend/src/Zurqen.Worker -- cambiar-modo-de-instalacion --modo Compartida
```

y después se cambia `Zurqen:Instalacion` en la API y el Worker. El comando corre aunque el modo no coincida.

Detrás del proxy HTTPS (S6), `Zurqen:ProxiesDeConfianza` lista sus IPs o redes (`Zurqen__ProxiesDeConfianza__0=10.0.0.5`).
Solo de ellos se acepta `X-Forwarded-For`, así que la IP de la bitácora y del límite de peticiones es la del cliente;
sin la lista no se confía en ningún proxy y la IP es la de la conexión. Un valor que no sea IP ni red detiene el arranque.

## Desarrollo

```bash
dotnet run --project backend/src/Zurqen.Api      # API en http://localhost:5080
dotnet run --project backend/src/Zurqen.Worker   # tareas en segundo plano y comandos de consola
```

```bash
cd frontend
pnpm install
pnpm dev          # web en http://localhost:5173
pnpm tauri dev    # app de escritorio
```

```bash
dotnet test backend                      # pruebas (usan la base zurqen_test) y reglas de arquitectura
backend/herramientas/cobertura.sh        # además une la cobertura y falla bajo 80 %; reporte en backend/TestResults/cobertura/
herramientas/mutaciones.sh               # mutación de lo que cambió; reporte en backend/StrykerOutput/
```

```bash
cd frontend
pnpm test                # pruebas con Vitest
pnpm test:cobertura      # cobertura; falla bajo 80 %; reporte en frontend/coverage/
pnpm test:mutaciones     # StrykerJS de lo que cambió; falla bajo 80 %; reporte en frontend/reports/mutaciones/
```

El mínimo de cobertura y de mutantes detectados es 80 % en backend y frontend (RNF-MAN-02).

Al cambiar un endpoint: `dotnet build backend` regenera `backend/openapi/v1.json` y `pnpm --dir frontend api:tipos`
(también incluido en `pnpm build`) regenera los tipos del frontend. Ambos archivos se versionan.

En desarrollo, Vite hace proxy de `/api` y `/health` a la API (`ZURQEN_API`, por defecto `http://localhost:5080`), así
navegador y API comparten origen y la cookie de sesión funciona. `VITE_API_URL` solo hace falta para las apps de Tauri.

### Primera empresa y contraseñas

Para entrar hace falta una empresa con una persona de Dirección. El Worker la crea y muestra una contraseña temporal
que ZURQEN pide cambiar al entrar; después pide activar el segundo factor con una app de autenticación (Dirección no
puede usar ZURQEN sin él, RF-NUC-02). Si alguien pierde su contraseña, o su teléfono y sus códigos de recuperación:

```bash
dotnet run --project backend/src/Zurqen.Worker -- crear-empresa-inicial --rfc ABC010101AB1 --razon-social "ABC SA DE CV" \
  --regimen-fiscal 601 --codigo-postal 64000 --correo ana@empresa.mx --nombre Ana --apellido-paterno López \
  --apellido-materno Pérez --modulos comercial
dotnet run --project backend/src/Zurqen.Worker -- restablecer-contrasena --correo ana@empresa.mx
dotnet run --project backend/src/Zurqen.Worker -- restablecer-segundo-factor --correo ana@empresa.mx
```

`--modulos` es opcional: son las claves, separadas por comas, de los módulos con los que nace la empresa. Después se activan en
Configuración › Módulos.

Con un comando desconocido, el Worker lista los disponibles; sin comando, corre como host de tareas.
`restablecer-segundo-factor` queda en la bitácora de la empresa de la persona como acción de consola (sin persona ni IP);
por eso exige que tenga una membresía activa.

La bitácora registra todo movimiento (RF-NUC-05): inicios y cierres de sesión, bloqueos y cada cambio de datos, con
quién lo hizo y sobre quién. Se consulta en Configuración › Bitácora, o en `GET /api/v1/nucleo/bitacora`, con el
permiso Ver la bitácora.

Para móvil: `pnpm tauri android init` / `pnpm tauri ios init` (iOS requiere macOS con Xcode). Las apps nativas llegan
después de la V2; la V1 es solo web.

## Integración continua

Cada PR y cada push a `main` corren `.github/workflows/ci.yml`: build sin advertencias, migraciones de cada módulo en
una base vacía, pruebas contra PostgreSQL 17 con el rol `zurqen_app`, reglas de dependencia entre módulos y capas,
cobertura y pruebas de mutación con mínimo de 80 % (los reportes quedan como artefactos de la ejecución), contrato
OpenAPI y tipos del frontend al día, lint y auditoría de dependencias. Dependabot propone actualizaciones cada semana; la
[plantilla de PR](.github/pull_request_template.md) trae la lista de autorrevisión de la Definition of Done.

Antes de abrir un PR, lo mismo que revisa CI:

```bash
dotnet build backend -warnaserror && backend/herramientas/migraciones.sh verificar && backend/herramientas/cobertura.sh
pnpm --dir frontend build && pnpm --dir frontend lint && pnpm --dir frontend test:cobertura
```

Las pruebas de mutación tardan más; córrelas al cerrar el PR (`backend/herramientas/mutaciones.sh`,
`pnpm --dir frontend test:mutaciones`). Solo mutan lo que cambió respecto de `origin/main` (en un PR apilado, pasa la
rama padre: `backend/herramientas/mutaciones.sh feat/otra-rama`, `pnpm --dir frontend test:mutaciones -- feat/otra-rama`);
lo demás ya pasó en su PR. `--todo` muta todo el código, como CI cada lunes.
