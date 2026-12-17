# S1 · Acceso seguro — plan de trabajo

> Sprint planeado del lunes 4 al viernes 15 de enero de 2027; se adelantó: empezó el
> martes 15 y cierra el miércoles 23 de diciembre de 2026
> (ver "Ajuste del 16 de diciembre"). Índice: [docs/](../README.md) ·
> Plan general: [Arquitectura y sprints](../arquitectura-y-sprints.md) · Sprint siguiente: [S2](s2-datos-para-facturar.md).

## Objetivo

Al cerrar el S1, cada persona de la empresa entra a ZURQEN desde el navegador con su correo, su contraseña y, si su
función lo exige, un segundo factor. Solo ve y hace lo que permiten sus funciones, y Dirección puede ajustar qué permite
cada función. Todo movimiento queda en una bitácora que nadie puede editar. Por dentro, el código queda
organizado como monolito modular, con las reglas de dependencia verificadas en CI y sin secretos en el repositorio:
la base que el S2 pide en sus "Entradas del S1".

| Historia | Requisitos | Prioridad |
| --- | --- | --- |
| HU-NUC-01 Iniciar sesión de forma segura | RF-NUC-01, RF-NUC-02 | Debe |
| HU-NUC-02 Acceso según funciones | RF-NUC-03, RF-NUC-05 | Debe |
| Base técnica (sin historia de usuario) | RNF-MAN-01 | Debe |

RF-NUC-04 (aislamiento por empresa) ya se entregó en el S0; el S1 no debe romperlo al mover tablas ni al agregar usuarios.
Requisitos no funcionales que el S1 debe cumplir: RNF-SEG-01 (cookies solo por HTTPS fuera de desarrollo),
RNF-SEG-02 (RLS y aislamiento en cada tabla nueva), RNF-SEG-04 (bloqueo tras 5 intentos, cierre por inactividad a los
60 minutos), RNF-SEG-05 (dependencias nuevas sin vulnerabilidades altas), RNF-CUM-01 (bitácora sin poder borrarse) y
RNF-MAN-01 (reglas de dependencia en CI).

**Cambios a requisitos que deja este plan** (se aplican en `docs/` dentro del PR que los implementa):

- RF-NUC-02 deja de estar "por confirmar": segundo factor obligatorio para Dirección y configurable por función para las demás.
- RF-NUC-03 agrega que Dirección puede ajustar los permisos de cada función en su empresa, y que cada empresa define
  sus funciones (nace con Ventas, Administración y Dirección). Aplicado en el PR 6.
- Nuevo requisito para el S6 o después: recuperar la contraseña por correo cuando se defina ese canal (RF-IMP-05).

## Punto de partida (S0)

Ya existe y no se rehace: CI con PostgreSQL real, migraciones en base vacía, contrato OpenAPI y tipos del frontend al
día, auditoría de dependencias y Dependabot; RLS con `app_empresa_actual()` en `empresas` y `series`; patrones del
Núcleo (`Entidad`, `Resultado<T>`, `IManejador`, `Pagina<T>`, `IModulo`). Lo que falta para el S1:

- Todo vive en `backend/src/Zurqen.Nucleo`, esquema `public`; no hay `Contratos`, `Worker` ni pruebas de arquitectura.
- La empresa activa llega por `X-Empresa-Id` (solo Development); en producción no hay forma de autenticarse.
- `appsettings.Development.json` tiene la contraseña de `zurqen_app`.

## Decisiones técnicas (cerradas el 15 de diciembre de 2026)

| # | Tema | Decisión |
| --- | --- | --- |
| D1 | Clases base que necesitan todos los módulos (es la D1 del plan del S2, adelantada) | Proyecto `backend/src/Compartido/Zurqen.Compartido`, creado en el PR 1 (que ya mueve el Núcleo, así los archivos se mueven una sola vez). No es módulo: sin tablas, endpoints ni entidades de negocio. Lleva las mismas carpetas por capa: `Entidad`, `EntidadDeEmpresa`, `Resultado`, `Error`, `IManejador`, `IUnidadDeTrabajo`, `Pagina`, `SolicitudDePagina`, `IEmpresaActual`, `IModulo`, `ResultadoHttp` y `EmpresaRlsInterceptor`. Las pruebas de arquitectura lo permiten a todos y le prohíben referenciar módulos |
| D2 | Mover el Núcleo al esquema `nucleo` | Se regenera una sola migración `Inicial` en `nucleo`, con su historial en `nucleo.__ef_migraciones`; las bases locales `zurqen` y `zurqen_test` se borran y se recrean (no hay datos que conservar: el servidor llega en el S6). `app_empresa_actual()` queda en `public` porque la usan todos los esquemas. Cada módulo tendrá su propio historial de migraciones |
| D3 | Mecanismo de autenticación | ASP.NET Core Identity (`UserManager`, `SignInManager`) con cookie `HttpOnly`, `Secure` fuera de desarrollo y `SameSite=Strict`, expiración deslizante de 60 min y bloqueo de 15 min tras 5 intentos (RNF-SEG-04). Endpoints propios en `/api/v1/nucleo/sesion`, no `MapIdentityApi` (trae registro abierto y mensajes en inglés). Sin registro público. Los tokens Bearer para las apps Tauri se agregan después de la V2 |
| D4 | Usuarios y RLS: al iniciar sesión todavía no hay empresa activa, y en SaaS una persona tendrá varias empresas | `nucleo.usuarios` es global (una persona, una contraseña para todas sus empresas) **con RLS propio**: cada quien ve su propia fila (`id = app_usuario_actual()`) y las de quienes tienen membresía en la empresa activa. `nucleo.membresias` (`empresa_id`, `usuario_id`, `activa`) lleva la política normal de empresa más `usuario_id = app_usuario_actual()`; sus funciones van en `nucleo.funciones_de_membresia` (PR 6). Antes de iniciar sesión no hay usuario ni empresa: la búsqueda por correo pasa por la función `nucleo.buscar_usuario_para_inicio_de_sesion(correo)`, `SECURITY DEFINER`, que regresa una sola fila con lo que Identity necesita para verificar. Se implementa un almacén de usuarios de Identity propio que usa esa función; `app_usuario_actual()` la fija el mismo interceptor que fija la empresa. La excepción (tabla global con RLS distinto de `empresa_id`) se documenta en `CLAUDE.md` |
| D5 | Autorización por acción, configurable | Enum `Permiso` (por ejemplo `ConfigurarEmpresa`, `ConfigurarCertificados`, `AdministrarUsuarios`, `ConfigurarPermisos`, `VerBitacora`, `AdministrarSeries`, `VerFacturas`, `Timbrar`, `Cancelar`) y **matriz predeterminada** función → permisos en `Dominio` del Núcleo. Cada empresa guarda solo sus **ajustes** a esa matriz en `nucleo.permisos_de_funcion` (`empresa_id`, función, permiso, concedido) con RLS: un permiso nuevo de un sprint futuro toma su valor predeterminado sin migrar datos. **Candados** fijos en el dominio: Dirección siempre conserva `ConfigurarEmpresa`, `ConfigurarCertificados`, `AdministrarUsuarios` y `ConfigurarPermisos`, para que nadie quede fuera. Desde el PR 6 las funciones son datos de cada empresa: la matriz predeterminada es una plantilla por función y los ajustes se guardan por id de función (ver "Decisiones al implementarlo" del PR 6). Filtro `.RequerirPermiso(Permiso.X)` en cada endpoint y política de respaldo que exige sesión: lo no marcado se niega. Funciones y permisos se leen por petición (no viajan en la cookie), así que un cambio aplica en el siguiente clic. Una prueba recorre todos los endpoints y falla si alguno no declara permiso o `AllowAnonymous` explícito |
| D6 | Segundo factor | TOTP (RFC 6238, apps como Google Authenticator) con el soporte de Identity y 10 códigos de recuperación de un solo uso; el QR se dibuja en el navegador a partir de la URI `otpauth://`. **Obligatorio para Dirección**, sin poder quitarlo; para las demás funciones, Dirección lo vuelve obligatorio o no por función, en la misma pantalla de permisos (columna `segundo_factor_obligatorio` de `nucleo.funciones`). Cualquier persona puede activarlo aunque su función no lo exija. Quien debe tenerlo y no lo ha activado solo puede llegar a la pantalla para activarlo |
| D7 | Bitácora inmutable | `nucleo.bitacora` (`empresa_id`, usuario, acción, entidad, id, antes/después en `jsonb` sin secretos, IP, fecha) con RLS. `zurqen_app` solo tiene `INSERT` y `SELECT`, y un trigger rechaza `UPDATE`, `DELETE` y `TRUNCATE` incluso para el dueño. Se escribe en la misma transacción que el cambio con `IBitacora` publicada en `Zurqen.Nucleo.Contratos`. La IP sale de `ForwardedHeaders` con la lista de proxies de confianza configurada (el proxy HTTPS llega en el S6). Los intentos fallidos con un correo desconocido no tienen empresa: van al registro estructurado, nunca con la contraseña |
| D8 | Mismo origen y CSRF | En desarrollo, Vite hace proxy de `/api` y `/health` a `:5080`, así navegador y API comparten origen y la cookie `SameSite=Strict` basta; en producción el backend sirve la SPA (S6). Además, los métodos que cambian estado exigen un encabezado propio (`X-Zurqen`), que obliga a una petición previa CORS desde otro origen. `VITE_API_URL` queda para Tauri |
| D9 | Secretos y llaves | `dotnet user-secrets` en `Zurqen.Api` y `Zurqen.Worker` para la cadena de conexión; `appsettings.Development.json` queda sin contraseñas. Las llaves de Data Protection (cifran la cookie y los tokens de Identity) se guardan en una carpeta configurable fuera del repositorio, legible solo por el usuario del servicio en el servidor. CI sigue con variables de entorno |
| D10 | Alcance del Worker en el S1 | Host genérico que compone módulos (sin endpoints) y ejecuta comandos de consola: `crear-empresa-inicial`, `restablecer-contrasena` y `restablecer-segundo-factor`, que llaman a casos de uso del Núcleo. La tabla outbox y su entrega se construyen con el primer evento que tenga consumidor (`EmpresaCreada` o `CfdiTimbrado` hacia Impuestos); se anota como pendiente en Arquitectura |

## Respuestas de Dirección

Matriz predeterminada de permisos (Dirección la puede ajustar por función en su empresa, salvo los candados de D5):

| Permiso | Ventas | Administración | Dirección |
| --- | --- | --- | --- |
| Clientes, productos y cotizaciones (S2, S4) | Sí | Sí | Sí |
| Ver facturas y su cobro (S3) | No | Sí | Sí |
| Timbrar y cancelar facturas, registrar cobros (S3–S5) | No | Sí | Sí |
| Gastos y pagos de impuestos (S5) | No | Sí | Sí |
| Administrar series de folios | No | Sí | Sí |
| Ver la bitácora | No | Sí | Sí |
| Datos de la empresa, CSD y e.firma, usuarios y permisos | No | No | Sí (con candado) |
| Estimados de ISR e IVA (S6) | No | No | Sí |
| Segundo factor obligatorio | No | No | Sí (con candado) |

- [x] Segundo factor: obligatorio para Dirección; configurable por función para Ventas y Administración (D6).
- [x] Permisos: Dirección incluye todos; ver facturas y timbrar, como todo lo demás, se configuran por función y por
  empresa (D5). Series: Administración y Dirección.
- [x] Bitácora: la ven Dirección y Administración de forma predeterminada.
- [x] Contraseña olvidada: en el S1, quien tenga `AdministrarUsuarios` genera una contraseña temporal que se cambia al
  entrar; si la única persona de Dirección la olvida, se usa el comando `restablecer-contrasena` del Worker en el servidor.
  La recuperación por correo se planea cuando se defina el canal de correo (RF-IMP-05, S6).
- [ ] Lista de personas que usarán ZURQEN y sus funciones, para el alta inicial y la demo: la pide Dirección antes del
  4 de enero. Si no llega, la demo usa personas de ejemplo.

## Ajuste del 16 de diciembre

El S1 empezó el 15 de diciembre, en cuanto se cerró el diseño: al 16 de diciembre de 2026 los PRs 1 a 5 están en `main` y el PR 6 está listo para
revisión, unas tres semanas antes del calendario original. Con ese adelanto, se decidió mantener la fecha de la V1
(26 de marzo de 2027) y usar el tiempo ganado así:

1. Lo que el S1 había pasado al S2 regresa al S1 como PR 8: la pantalla de Bitácora y restablecer el segundo factor
   de otra persona desde Usuarios. El S2 recupera su día 10 como colchón.
2. El S2 empieza al terminar el S1, el lunes 28 de diciembre.
3. El resto del adelanto queda como colchón antes del S3 (PAC) y del S6 (reglas fiscales y salida), que son los sprints
   de más riesgo. El calendario completo está en [Arquitectura y sprints](../arquitectura-y-sprints.md#calendario).

El 16 de diciembre los PRs 6 a 8 entraron a `main`, así que la prueba de punta a punta de la demo se adelantó a ese
día. Lo que salió de ella se ordenó en cuatro PRs más (ver
[Ajuste tras la prueba de la demo](#ajuste-tras-la-prueba-de-la-demo-16-de-diciembre)).

## Ajuste tras la prueba de la demo (16 de diciembre)

La prueba en el navegador pasó los pasos 1 a 9 de la demo. Dirección pidió además más datos de las personas, entrar
con nombre de usuario en una instalación propia y ajustes de pantalla. Para no hacer crecer el PR 8, que ya estaba en
revisión cuando se hizo la prueba, todo va en PRs aparte, de menor a mayor riesgo:

| PR | Rama | Qué | Requisitos |
| --- | --- | --- | --- |
| 9 | `fix/nucleo-ajustes-demo` | Ajustes de pantalla y mensajes; sin migraciones | RF-NUC-05, RF-NUC-01 |
| 10 | `feat/nucleo-datos-de-personas` | Nombre completo, número de empleado y permiso para editar datos | RF-NUC-11, RF-NUC-03 |
| 11 | `feat/nucleo-modo-de-instalacion` | Instalación dedicada o compartida, fijada por el servidor | RNF-SEG-06 |
| 12 | `feat/nucleo-nombre-de-usuario` | Entrar con nombre de usuario en una instalación dedicada | RF-NUC-12, RF-NUC-01 |

Decisiones de Dirección:

- "Local" y "SaaS" se llaman instalación **dedicada** (un solo dueño y sus empresas) y **compartida**. La V1 es
  dedicada aunque se entre desde internet: lo que importa es que no haya clientes ajenos con quienes choquen los
  nombres de usuario.
- En una dedicada puede haber personas sin correo; entonces tienen nombre de usuario.
- El número de empleado es de cada empresa y único en ella; si es obligatorio lo decide cada empresa.
- Editar los datos de una persona (nombre completo, número de empleado, funciones) se separa de administrar sus
  accesos (alta, correo, nombre de usuario, contraseña, segundo factor, desactivar).
- Se descartó renombrar "funciones" a "roles".

Cada PR sale de `main`. El 10 empieza después del 9 (agrega campos al diálogo de alta) y el 12 después del 10 y el
11; el 11 no depende de los demás.

Cierre del S1:

| Fecha | Trabajo | PR |
| --- | --- | --- |
| jue 17 dic | Ajustes de la demo | 9 |
| vie 18 dic | Datos de las personas | 10 |
| lun 21 dic | Modo de instalación | 11 |
| mar 22 dic | Prueba de punta a punta en el navegador con un usuario de cada función, revisión con demo | — |
| mié 23 dic | Colchón y retrospectiva | — |

El PR 12 va en el colchón antes del S3 (del 12 al 22 de enero): el nombre de usuario solo hace falta cuando ZURQEN se
instale en el servidor (S6), y el S2 ya está completo. Si el S1 termina antes, empieza el 23 de diciembre.

**Ajuste del 17 de diciembre.** Con la decisión de hacer de ZURQEN una plataforma de módulos activables con sucursales,
el S2 crece hasta el 20 de enero y ocupa casi todo el colchón antes del S3. El PR 12 pasa al colchón antes del S6
(del 8 al 12 de marzo), todavía a tiempo para instalar el servidor. Ver el
[plan del S2](s2-datos-para-facturar.md#objetivo).

## Plan día por día (original)

Plan con el que se arrancó; las fechas reales quedan en "Ajuste del 16 de diciembre".

Cada bloque termina en un PR propio con CI en verde y los requisitos citados; el frontend de cada historia va en su mismo PR.
La opción C de D4 y la matriz configurable agregaron cerca de dos días; para compensar, la pantalla de Bitácora y
"restablecer segundo factor" desde la interfaz pasan al S2 (ver "Lo que pasa al S2"). El sprint queda sin colchón:
cualquier atraso se cubre con los recortes de abajo.

| Día | Fecha | Trabajo | PR |
| --- | --- | --- | --- |
| 1 | lun 4 | Planeación con Dirección (45 min): confirmar la matriz. Crear `Zurqen.Compartido` y mover las clases base; mover el Núcleo a `Modulos/Nucleo/` y crear `Zurqen.Nucleo.Contratos` | 1 |
| 2 | mar 5 | Esquema `nucleo` y migración regenerada (D2); `Zurqen.Worker`; `Zurqen.Arquitectura.Tests`; CI, README y `CLAUDE.md` con las rutas nuevas | 1 |
| 3 | mié 6 | Mañana: secretos fuera del repositorio y Data Protection (D9). Tarde: `Usuario`, `Membresia` y `Funcion` en el dominio; tablas `usuarios` y `membresias` con sus políticas, `app_usuario_actual()` y la función de búsqueda por correo (D4) | 2 · 3 |
| 4 | jue 7 | Almacén de usuarios de Identity sobre esas funciones; iniciar y cerrar sesión, sesión actual, bloqueo e inactividad, claim `empresa_id`, límite de peticiones; comandos del Worker | 3 |
| 5 | vie 8 | Frontend: proxy de Vite, pantalla de inicio de sesión, cambio de contraseña obligatorio, contexto de sesión, rutas protegidas y regreso al inicio de sesión ante 401 | 3 |
| 6 | lun 11 | Segundo factor: activar con QR, verificar al entrar, códigos de recuperación, regla de obligatoriedad por función; pantallas | 4 |
| 7 | mar 12 | Bitácora: tabla inmutable, `IBitacora`, registro de sesión y segundo factor, consulta paginada por API | 5 |
| 8 | mié 13 | Permisos: matriz predeterminada, ajustes por empresa, candados, `RequerirPermiso`, prueba que recorre los endpoints; pantalla Configuración › Funciones y permisos | 6 |
| 9 | jue 14 | Administración de usuarios: alta con contraseña temporal, funciones, desactivar, restablecer contraseña (todo a bitácora); pantalla Configuración › Usuarios | 7 |
| 10 | vie 15 | Prueba de punta a punta en el navegador con un usuario de cada función, revisión con demo y retrospectiva | — |

## Detalle por PR

### PR 1 · `feat/nucleo-modulos` — RNF-MAN-01

- `Zurqen.Compartido` (D1) y Núcleo en `backend/src/Modulos/Nucleo/Zurqen.Nucleo` con `Zurqen.Nucleo.Contratos` (vacío por ahora salvo lo que pida el PR 5).
- Migración `Inicial` regenerada en el esquema `nucleo` (D2), con las mismas políticas RLS y permisos; la prueba de
  aislamiento existente debe pasar sin cambios de fondo. README con los pasos para recrear las bases locales.
- `Zurqen.Worker` (D10): host genérico que recorre los `IModulo`; ningún endpoint.
- `Zurqen.Arquitectura.Tests` con NetArchTest: un módulo solo referencia `Contratos` de otro; Núcleo, Fiscal y
  Compartido no dependen de módulos; `Compartido` no tiene entidades de negocio; `Dominio` no referencia EF Core ni
  ASP.NET; los hosts no contienen tipos de negocio. Las reglas se escriben por convención para que Fiscal y Comercial
  (S2) queden cubiertos al crearse.
- CI: rutas nuevas en `dotnet ef`, migraciones por módulo en un paso que recorra los módulos.
- `CLAUDE.md`, README y Arquitectura: estado actual, comandos y la excepción de D4.

### PR 2 · `fix/secretos` — RNF-SEG-01

- `UserSecretsId` en Api y Worker; `appsettings.Development.json` sin contraseñas; README con los comandos
  `dotnet user-secrets set`.
- Data Protection persistida en `Zurqen:Llaves:Carpeta` (D9); al faltar en producción, la API no arranca y lo dice.
- La API rechaza arrancar fuera de Development si la cadena de conexión usa `postgres` o `zurqen_owner`.

### PR 3 · `feat/nucleo-inicio-sesion` — RF-NUC-01, RNF-SEG-04

- Dominio: `Usuario` (correo, nombre, activo), `Membresia` con una o varias `Funcion` (Ventas, Administración,
  Dirección; al menos una), sin dependencias de Identity. La entidad de Identity vive en `Infraestructura` y comparte el id.
- Tablas `nucleo.usuarios` y `nucleo.membresias` con RLS, `FORCE`, sus políticas (D4) y permisos a `zurqen_app`;
  `app_usuario_actual()` en `public`; `buscar_usuario_para_inicio_de_sesion(correo)` con `SECURITY DEFINER`,
  `search_path` fijo y `EXECUTE` solo para `zurqen_app`.
- Almacén de usuarios de Identity propio: la búsqueda por correo usa la función; lo demás pasa por EF con RLS.
  Como `FORCE` también aplica al dueño, `usuarios` lleva una política `FOR SELECT TO` el rol dueño (con el que corre la
  función `SECURITY DEFINER`); `zurqen_app` no la hereda.
- `POST /api/v1/nucleo/sesion` (correo y contraseña), `DELETE /api/v1/nucleo/sesion`, `GET /api/v1/nucleo/sesion`
  (usuario, empresa, funciones, permisos, si debe activar el segundo factor o cambiar la contraseña),
  `PUT /api/v1/nucleo/sesion/contrasena`. El grupo `/api/v1` exige sesión salvo `POST sesion`. Los campos de
  permisos y de segundo factor de `GET sesion` llegan con los PR 6 y 4, que los implementan.
- Mensaje único para correo o contraseña incorrectos (sin revelar si el correo existe); 423 con la hora de desbloqueo.
  Contraseñas de al menos 12 caracteres, sin reglas de composición. Límite de peticiones por IP en `POST sesion`.
- `EmpresaActualMiddleware`: la empresa sale del claim; `X-Empresa-Id` sigue solo en Development para las pruebas.
- Comandos del Worker: `crear-empresa-inicial` (empresa y una persona de Dirección con contraseña temporal; fija
  `app.empresa_id` antes de insertar, por el `WITH CHECK`) y `restablecer-contrasena`.
- Frontend: proxy de Vite (D8), `Iniciar sesión`, cambio de contraseña obligatorio, menú con el nombre y `Cerrar sesión`,
  rutas protegidas y aviso de sesión vencida.
- Pruebas: dominio, manejadores con dobles, bloqueo al quinto intento, expiración deslizante, aislamiento de
  `membresias` y de `usuarios` entre dos empresas (una persona de la empresa 1 no ve a las de la empresa 2 por ningún
  endpoint), que la función de búsqueda regrese solo una fila y nada con un correo inexistente, y que una persona sin
  membresía activa no pueda entrar.

### PR 4 · `feat/nucleo-segundo-factor` — RF-NUC-02

- `POST /api/v1/nucleo/sesion/segundo-factor/activacion` (regresa la URI `otpauth://` una sola vez),
  `.../activacion/confirmar` (código de 6 dígitos, regresa los 10 códigos de recuperación), `.../verificacion` al entrar
  y `.../recuperacion` con un código de un solo uso.
- Regla de obligatoriedad (D6): Dirección siempre; Ventas y Administración según el ajuste de la empresa (no
  obligatorio hasta que exista la pantalla del PR 6). Quien debe tenerlo y no lo tiene queda limitado a activarlo; el
  resto de los endpoints responde 403 con un mensaje que lo explica.
- Los intentos fallidos de código cuentan para el mismo bloqueo de RNF-SEG-04.
- Comando `restablecer-segundo-factor` del Worker (la pantalla llega en el PR 8).
- Frontend: activar con QR y lista de códigos para guardar, pedir el código al entrar, usar un código de recuperación.
- Pruebas: con un reloj falso, código válido, vencido y repetido; un código de recuperación no sirve dos veces;
  Dirección no puede entrar sin segundo factor.

### PR 5 · `feat/nucleo-bitacora` — RF-NUC-05, RNF-CUM-01

- Tabla `nucleo.bitacora` inmutable (D7) con RLS, `FORCE`, solo `INSERT`/`SELECT` a `zurqen_app` y trigger contra
  `UPDATE`/`DELETE`/`TRUNCATE`; prueba de aislamiento.
- `IBitacora.Registrar(accion, entidad, id, antes, despues)` en `Zurqen.Nucleo.Contratos`; el usuario y la IP salen del
  contexto de la petición, no del llamador.
- Acciones del S1: inicio de sesión, bloqueo, activación y restablecimiento del segundo factor. Las de RF-NUC-05 que
  llegan después ya tienen su lugar: cambios de permisos y usuarios (PR 6 y 7), CSD y e.firma (S2), timbrado (S3),
  cancelación (S5) y pago de impuestos (S5).
- `GET /api/v1/nucleo/bitacora` paginado por cursor, con filtro por usuario, acción y fechas (la pantalla llega en el PR 8).
- Pruebas: `zurqen_app` no puede actualizar ni borrar (error de PostgreSQL), una transacción revertida no deja registro,
  `antes`/`despues` no contienen campos marcados como secretos.

Decisiones al implementarlo:

- Acciones: `sesion.iniciada` (con el método: contraseña, autenticador o código de recuperación), `sesion.cuenta-bloqueada`,
  `segundo-factor.activado` y `segundo-factor.restablecido`. Con segundo factor, el inicio se registra al verificar el
  código. Al entrar no hay empresa activa: el caso de uso activa la empresa a la que entra la persona antes de registrar.
- El bloqueo lo guarda Identity en su propia transacción, así que su registro va en otra. Si el bloqueo es por contraseña,
  queda en la empresa a la que la persona habría entrado; sin membresía activa no hay bitácora donde registrarlo y queda
  solo en el registro estructurado.
- Origen `Web` (persona e IP de la petición) o `Consola` (comandos del Worker, sin persona ni IP). Por eso
  `restablecer-segundo-factor` exige que la persona tenga una membresía activa: sin ella no hay dónde registrarlo.
- `ForwardedHeaders` solo acepta proxies de `Zurqen:ProxiesDeConfianza`; con la lista vacía no procesa los encabezados,
  porque ASP.NET Core confiaría en cualquier origen.
- Mientras llega `VerBitacora` (PR 6), `GET /bitacora` exige la función Dirección o Administración, como la matriz
  predeterminada; el PR 6 lo cambia por `RequerirPermiso(Permiso.VerBitacora)`.
- La transacción compartida con módulos que tienen su propio DbContext queda pendiente para el S2 (ver Arquitectura).

### PR 6 · `feat/nucleo-permisos` — RF-NUC-03

- Funciones definidas por cada empresa en `nucleo.funciones`; cada empresa nace con Ventas, Administración y Dirección.
- `Permiso`, plantillas de permisos (tabla de "Respuestas de Dirección") y candados en el dominio (D5).
- Tabla `nucleo.permisos_de_funcion` con RLS, `FORCE`, permisos a `zurqen_app` y prueba de aislamiento.
- `GET/PUT /api/v1/nucleo/permisos` (catálogo de permisos, funciones con sus permisos y ajustes; solo con
  `ConfigurarPermisos`); cambiar un candado responde 422. Cada cambio va a la bitácora con antes y después.
- `RequerirPermiso` en todos los endpoints, incluidos los de series del S0.
- Frontend: Configuración › Funciones y permisos (una función a la vez, con sus permisos agrupados, candados
  deshabilitados y segundo factor obligatorio); el menú oculta lo que la persona no puede usar (el servidor igual lo
  niega).
- Pruebas: permisos efectivos (plantilla más ajustes) para cada función, candados, prueba que recorre los endpoints,
  y que un ajuste aplica en la siguiente petición sin cerrar sesión.

Decisiones al implementarlo:

- **Funciones como datos de cada empresa** (cambio de requisito del 16 de diciembre). Aunque la V1 solo usa Ventas,
  Administración y Dirección, se espera que cada empresa defina las suyas. `nucleo.funciones` (`nombre`, `plantilla`,
  `segundo_factor_obligatorio`) con nombres únicos por empresa; la migración crea las tres de cada empresa existente y
  convierte `membresias.funciones` (`text[]`) en filas de `nucleo.funciones_de_membresia`. Ambas tablas llevan RLS con
  `FORCE` y llave foránea compuesta (`empresa_id`, `funcion_id`), así que una función de otra empresa no se puede
  asignar ni ajustar aunque se conozca su id. Las funciones de una membresía en otra empresa no se ven: para elegir
  empresa basta la membresía.
- **Plantillas**: Ventas, Administración y Dirección. Los permisos de una función son los de su plantilla más los ajustes
  de la empresa; una función sin plantilla empieza sin permisos. Así se conserva que un permiso nuevo tome su valor sin
  migrar datos. La función con plantilla Dirección es la de sistema: una sola por empresa (índice único parcial),
  conserva los candados y siempre exige segundo factor. A ella se amarra también la regla del PR 7 de que siempre quede
  alguien de Dirección.
- El alta, el cambio de nombre y el borrado de funciones (API y pantalla) quedan fuera del S1: el modelo ya los admite
  y se agregan cuando el negocio lo pida. Si se borra una función, sus ajustes se van con ella (`ON DELETE CASCADE`).
- `Permiso` tiene los 9 valores de D5 y vive en `Zurqen.Nucleo.Contratos`, porque los demás módulos protegen sus
  endpoints con él. Cada sprint agrega los suyos con su descripción en `CatalogoDePermisos` y su valor en cada
  plantilla. Candados: los cuatro de la fila "Datos de la empresa, CSD y e.firma, usuarios y permisos", incluido
  `ConfigurarEmpresa` (D5 mencionaba tres).
- `nucleo.permisos_de_funcion` guarda una fila por ajuste (`funcion_id`, `permiso`, `concedido`) y solo lo que difiere de
  la plantilla. Un nombre de permiso que ya no existe se ignora al leer, así que retirar un permiso no rompe nada.
- `RequerirPermiso` (en `Zurqen.Compartido`) declara la política `Permiso:<nombre>`, que el proveedor de políticas del
  Núcleo arma sobre la predeterminada. Combinar `RequireAuthorization()` con un objeto `AuthorizationPolicy` hace que
  ASP.NET Core descarte la predeterminada: el endpoint dejaba de exigir el cambio de contraseña temporal y el segundo
  factor, y las pruebas lo detectaron.
- `AccesoActual` lee una sola vez por petición la persona, su membresía, las funciones y los ajustes; de ahí salen los
  permisos y el segundo factor obligatorio. Si faltan a la vez el segundo factor y el permiso, el 403 explica primero el
  segundo factor.
- `GET /permisos` regresa el catálogo (grupo, nombre y descripción de cada permiso) y las funciones con su plantilla. La
  pantalla dibuja lo que llega y no tiene nombres de permisos propios, así que un permiso nuevo solo toca el backend.
- `PUT /permisos` recibe, por id de función, la lista completa de sus permisos y si exige segundo factor; las funciones
  que no se mandan no cambian. Un candado responde 422 sin guardar nada y una función que no es de la empresa, 400. Si
  nada cambia, no se guarda ni se registra. La bitácora (`permisos.cambiados`, entidad `permisos-de-funcion`) lleva id,
  nombre, permisos y segundo factor de las funciones que cambiaron.
- La pantalla edita una función a la vez (selector arriba, permisos agrupados abajo) en lugar de una tabla de todas
  contra todas, que no cabe con más funciones ni en el teléfono. Marca los candados, lo que difiere de la plantilla y
  las funciones con cambios sin guardar.
- `GET sesion` regresa las funciones (id y nombre) y los permisos efectivos. El frontend oculta Facturación sin
  `VerFacturas` y Configuración sin ninguno de sus permisos, y vuelve a leer la sesión en cada cambio de página: un
  ajuste o un segundo factor que se volvió obligatorio aplica en el siguiente clic aunque la página no llame a la API.
- `GET /bitacora` ya exige `VerBitacora`, y las series, `AdministrarSeries`.

### PR 7 · `feat/nucleo-usuarios` — RF-NUC-03, RF-NUC-05

- `/api/v1/nucleo/usuarios`: listar, alta con contraseña temporal, cambiar funciones, desactivar (cierra sus sesiones al
  cambiar el sello de seguridad) y restablecer contraseña. Solo con `AdministrarUsuarios`.
- Reglas en el dominio: nadie se quita a sí mismo la función de Dirección (la de plantilla Dirección), y siempre queda
  al menos una persona activa con ella (422). Las funciones se asignan por id, solo de la propia empresa.
- Cada cambio va a la bitácora con antes y después.
- Frontend: Configuración › Usuarios (lista, alta, funciones, desactivar, contraseña temporal que se muestra una vez).
- Pruebas: 403 para Ventas, reglas de la última persona de Dirección, que una persona desactivada pierda la sesión.

Decisiones al implementarlo:

- **Solo Dirección toca a Dirección** (cambio de requisito del 16 de diciembre, aplicado en RF-NUC-03). Dirección puede
  conceder `AdministrarUsuarios` a otra función; sin esta regla, esa persona podría darse Dirección. Dar, quitar o
  cambiar las funciones de alguien de Dirección, desactivarlo o restablecer su contraseña exige tener Dirección (422).
- **La última persona de Dirección** no necesita una regla propia: nadie se quita Dirección ni desactiva su propio
  acceso, y quien se la quita o desactiva a otra persona de Dirección debe tenerla y seguir activo. Para que dos
  personas de Dirección no se la quiten una a otra al mismo tiempo, cada cambio bloquea la fila de la función de
  Dirección (`SELECT … FOR UPDATE`) antes de leer quién la tiene; `UnidadDeTrabajoEf` confirma esa transacción al
  guardar.
- **Desactivar apaga la membresía, no a la persona**: conserva sus otras empresas. Se renueva su sello, así que su
  cookie deja de valer en la siguiente revisión (5 min); mientras tanto, cada endpoint con permiso ya responde 403 y
  `GET sesion` responde 401 y borra la cookie. Desactivar a alguien ya desactivado no cambia nada. Volver a activar a
  una persona queda para después: hoy su correo responde 409 en un alta nueva.
- **Una persona, una empresa en la V1**. El alta con un correo que ya existe responde 409 sin decir en qué empresa
  está. Como la contraseña es una para todas las empresas de la persona, restablecerla desde la pantalla responde 422
  si también pertenece a otra; ahí se usa el comando `restablecer-contrasena`. Lo responde la función `SECURITY
  DEFINER` `nucleo.tiene_membresias_en_otras_empresas`, que solo dice sí o no y solo por personas de la empresa
  activa. Nadie restablece su propia contraseña desde Usuarios.
- `GET /usuarios/funciones` regresa id, nombre y si es Dirección: quien administra usuarios puede no tener
  `ConfigurarPermisos` para leer `GET /permisos`.
- RLS de `membresias` también deja ver las membresías propias en otras empresas (`lectura_propia`), así que el listado
  filtra por la empresa activa explícitamente.
- La bitácora registra `usuario.creado`, `usuario.funciones-cambiadas`, `usuario.desactivado` (persona con nombre,
  correo, si está activa y sus funciones) y `usuario.contrasena-restablecida` (si era temporal y hasta cuándo estaba
  bloqueada), nunca la contraseña.
- La pantalla muestra la contraseña temporal una sola vez, tras el alta o el restablecimiento. No ofrece marcar
  Dirección a quien no la tiene, quitársela a uno mismo ni acciones sobre uno mismo o sobre alguien de Dirección si no
  se es de Dirección; el servidor revisa las reglas de todos modos.

### PR 8 · `feat/nucleo-bitacora-pantallas` — RF-NUC-05, RF-NUC-02 (regresa del S2)

- Configuración › Bitácora sobre la consulta paginada del PR 5, con filtros por usuario, acción y fechas. Solo con
  `VerBitacora`.
- Restablecer el segundo factor de otra persona desde Configuración › Usuarios: mismo caso de uso que el comando
  `restablecer-segundo-factor` del Worker, exige `AdministrarUsuarios` y va a la bitácora. Nadie se restablece el suyo
  desde aquí.
- Pruebas: 403 sin el permiso, que la persona restablecida tenga que activarlo de nuevo si su función lo exige, y el
  registro en la bitácora.

Decisiones al implementarlo:

- **Un solo caso de uso para la consola y la pantalla.** `QuitarSegundoFactor` quita el autenticador y los códigos de
  recuperación, renueva el sello (cierra sus sesiones) y registra `segundo-factor.restablecido` con antes y después.
  El comando lo usa con un correo y la empresa de su primera membresía activa (origen `Consola`);
  `POST /usuarios/{id}/restablecer-segundo-factor` lo usa con la empresa activa (origen `Web`, con persona e IP).
- **Las reglas de restablecer la contraseña** (PR 7), porque quitar el segundo factor también debilita la cuenta: nadie
  se lo restablece a sí mismo (debe usar un código de recuperación o pedírselo a otra persona), ni a alguien
  desactivado, y a una persona de Dirección solo se lo quita alguien de Dirección (422). Como el segundo factor es uno
  para todas las empresas de la persona, a quien también pertenece a otra empresa solo se le restablece con el comando.
  Sin segundo factor activo no cambia nada ni se registra. La respuesta es la persona actualizada.
- La pantalla ofrece "Restablecer segundo factor" solo a otra persona que lo tiene activo, y pide confirmarlo.
- **`GET /bitacora/filtros`** regresa las personas de la empresa (activas o no, por nombre) y las acciones que ya hay
  en la bitácora. Exige `VerBitacora` y no `AdministrarUsuarios`: Administración revisa la bitácora sin administrar
  personas. Las acciones salen de los registros, así que las de otros módulos aparecen sin que el Núcleo las conozca.
- **Todo movimiento va a la bitácora** (cambio de requisito del 16 de diciembre, aplicado en RF-NUC-05): antes solo se
  registraban las acciones sensibles. Se agregan `empresa.creada` (comando `crear-empresa-inicial`, con los datos de la
  empresa y su persona de Dirección), `serie.creada`, `segundo-factor.activacion-iniciada` (sin la clave),
  `usuario.contrasena-cambiada` (la persona cambió la suya, incluida la temporal), `sesion.cerrada` y
  `usuario.contrasena-restablecida` también desde el comando `restablecer-contrasena`, que ahora, como
  `restablecer-segundo-factor`, exige una membresía activa para tener dónde registrarlo. Las consultas no se
  registran. `sesion.cerrada` solo se registra con la sesión completa (persona y empresa); si no se pudo guardar, la
  sesión se cierra de todos modos. Los intentos fallidos que no llegan a bloquear la cuenta siguen sin registrarse.
- **Sobre quién fue la acción** (hallazgo de la prueba en el navegador del 16 de diciembre): cada registro cuya
  entidad es `usuario` trae `personaAfectada` (id, nombre y correo, o solo el id si ya no es visible en la empresa), y
  la pantalla muestra "Sobre <persona>" cuando no es quien la hizo; así "Segundo factor restablecido" dice a quién se lo
  quitaron. El filtro por persona trae lo que hizo y lo que se hizo sobre ella.
- La pantalla nombra en español las acciones que conoce (`ACCIONES_DE_BITACORA` en `textos.ts`) y muestra la clave de
  las demás; cada módulo agrega las suyas al llegar. Las fechas se eligen por día completo en la hora local: "hasta"
  incluye ese día, así que se manda la medianoche del día siguiente (el API no la incluye). El antes y el después se
  muestran como JSON bajo "Ver el cambio".

### PR 9 · `fix/nucleo-ajustes-demo` — RF-NUC-05, RF-NUC-01

- La barra lateral queda a la altura de la ventana; solo se desplaza el contenido.
- En la bitácora, el inicio de sesión muestra su método en la línea del registro ("con contraseña y código de la
  app", "con código de recuperación") y no ofrece "Ver el cambio"; igual el cierre de sesión y la cuenta bloqueada.
- "Agregar persona" abre un diálogo: el foco queda dentro, Esc lo cierra y el foco regresa al botón.
- Al cerrar sesión no se recuerda la página: quien entra después llega a Inicio. Solo se regresa a la página si la
  sesión venció.
- Las respuestas 404 de rutas inexistentes y 400 de cuerpos que no son JSON válido salen en español, con detalle,
  desde `Zurqen.Compartido` para todos los módulos.
- Configuración dice que los datos de la empresa, las series, el CSD, la e.firma y el logotipo llegan en el S2.

### PR 10 · `feat/nucleo-datos-de-personas` — RF-NUC-11, RF-NUC-03

- Nombre, apellido paterno y apellido materno (opcional) en `nucleo.usuarios`; los nombres de prueba que ya existen
  pasan completos a "nombre". Donde hoy aparece el nombre (Usuarios, bitácora, filtros, sesión) va el nombre completo.
- Número de empleado en `nucleo.membresias`, único por empresa contando a las personas desactivadas.
- Ajuste de la empresa "El número de empleado es obligatorio", apagado al crearla, que cambia quien tiene
  `ConfigurarEmpresa` desde Configuración › Usuarios (pasa a Configuración › Empresa cuando llegue en el S2). Encendido,
  se exige al dar de alta y al editar; quien no lo tiene aparece con "Falta número de empleado" y puede seguir
  entrando.
- Permiso nuevo `EditarDatosDePersonas`: nombre completo, número de empleado y funciones (la regla de Dirección de
  RF-NUC-03 sigue). `AdministrarUsuarios` se queda con los accesos: alta, correo, contraseña, segundo factor y
  desactivar. Dirección tiene los dos por omisión; Administración ninguno, y Dirección se lo puede conceder.
- `crear-empresa-inicial` recibe los apellidos. Todo cambio va a la bitácora con antes y después.

Decisiones al implementarlo:

- **Un solo endpoint para editar**: `PUT /usuarios/{id}` (`EditarDatosDePersonas`) recibe nombre, apellidos, número
  de empleado y funciones juntos, y reemplaza a `PUT /usuarios/{id}/funciones`. Valida todo a la vez (un 400 trae
  los errores de todos los campos), aplica la regla de Dirección aunque solo cambie el nombre, y si nada cambió no
  guarda ni registra. La bitácora registra `usuario.editado` (en lugar de `usuario.funciones-cambiadas`) con la
  persona completa antes y después. Editar a alguien desactivado responde 422.
- **Leer la lista con cualquiera de los dos permisos**: `GET /usuarios`, `/usuarios/funciones` y `/usuarios/{id}`
  piden `AdministrarUsuarios` o `EditarDatosDePersonas`. `RequerirAlgunPermiso` (en `Zurqen.Compartido`) declara la
  política `Permiso:<a>|<b>`, que el proveedor del Núcleo arma igual sobre la predeterminada; el manejador concede si la
  persona tiene alguno. La pantalla muestra a cada quien solo los botones de su permiso.
- **Número de empleado**: hasta 20 letras, números o guiones; se guarda en mayúsculas sin espacios a los lados
  (`e-9` queda `E-9`). Vacío es "sin número". El índice único `(empresa_id, numero_de_empleado)` cuenta a las
  desactivadas y deja varios nulos; si dos altas simultáneas chocan, el 409 lo explica y pide volver a intentar.
- **El ajuste viaja en la sesión**: `GET /sesion` trae `empresa.numeroDeEmpleadoObligatorio`, y
  `PUT /empresa/numero-de-empleado-obligatorio` (`ConfigurarEmpresa`) lo cambia y registra `empresa.ajustes-cambiados`.
  La pantalla vuelve a leer la sesión al cambiarlo.
- **Personas que ya existían**: su nombre completo queda en "nombre" y el apellido paterno vacío; la pantalla las
  muestra igual y al editarlas pide el apellido.

### PR 11 · `feat/nucleo-modo-de-instalacion` — RNF-SEG-06

- `Zurqen:Instalacion` (`Dedicada` o `Compartida`), obligatoria fuera de Development; la API y el Worker no arrancan
  sin ella o con un valor inválido, y dicen por qué (como `SeguridadDelHost`). Nunca se deduce de la petición.
- Candado en la base: tabla global de una fila, sin `empresa_id` (excepción documentada en `CLAUDE.md`, como los
  catálogos del SAT), que guarda el modo la primera vez; si la configuración dice otro, el servidor no arranca.
- Comando del Worker `cambiar-modo-de-instalacion` para cambiarlo a propósito.
- Endpoint público que solo dice si la instalación acepta nombre de usuario, para la etiqueta de la pantalla de
  inicio. No cambia todavía el inicio de sesión.

Decisiones al implementarlo:

- **En desarrollo, dedicada**: sin `Zurqen:Instalacion`, Development usa `Dedicada`, como la V1; fuera de Development
  es obligatorio. Un valor que no es `Dedicada` ni `Compartida` (sin importar mayúsculas) detiene el arranque en
  cualquier entorno; números y listas no cuentan como modo.
- **El candado es una tarea de arranque del Núcleo**: `CandadoDeInstalacion` (`IHostedService`) guarda el modo con
  `INSERT … ON CONFLICT DO NOTHING`, para que la API y el Worker puedan arrancar a la vez, y lo compara con la
  configuración. Si no coinciden, o si no puede leer la base, el host no arranca. Los comandos del Worker no arrancan el
  host, así que `cambiar-modo-de-instalacion` corre justo cuando no coinciden. Al escribir el OpenAPI en el build no se
  corren las tareas de arranque.
- **`nucleo.instalacion`**: una fila (`CHECK id = 1`) con el modo, cuándo se fijó y cuándo se cambió por última vez.
  `zurqen_app` tiene `SELECT`, `INSERT` y `UPDATE`; no puede borrarla ni vaciarla, y triggers lo impiden también al
  dueño.
- **Sin bitácora**: cambiar el modo no va a la bitácora, que es por empresa; la tabla guarda la fecha del cambio y el
  comando lo dice en la consola. Pedir el modo que ya tiene termina con 1 sin cambiar nada.
- **`GET /api/v1/nucleo/instalacion`** (público) responde `{ "aceptaNombreDeUsuario": true }` solo en una dedicada,
  según la configuración del proceso. Los tipos del frontend ya lo tienen; la pantalla lo usa en el PR 12.

### PR 12 · `feat/nucleo-nombre-de-usuario` — RF-NUC-12, RF-NUC-01 (colchón antes del S6)

- Nombre de usuario en `nucleo.usuarios`, normalizado (minúsculas, letras, números, punto, guion y guion bajo) y único
  en toda la instalación. En una dedicada el correo es opcional, con la regla de tener al menos uno de los dos.
- Al entrar: con `@` se busca por correo; sin `@`, por nombre de usuario solo en una dedicada, con una función
  `SECURITY DEFINER` nueva. En una compartida se rechaza con el mensaje de siempre, sin revelar qué existe; el bloqueo,
  el límite por IP y el segundo factor aplican igual.
- Lo cambia solo quien tiene `AdministrarUsuarios` y queda en la bitácora. Donde no hay correo se muestra el nombre
  de usuario. Los comandos del Worker que piden `--correo` también aceptan `--usuario`.
- `cambiar-modo-de-instalacion` no pasa a compartida mientras haya personas activas sin correo, y las lista.

## Lista de verificación de cada PR

- [ ] Requisitos citados en el PR y en los nombres o comentarios de las pruebas.
- [ ] Pruebas de dominio y de integración; RLS, `FORCE`, permisos a `zurqen_app` y prueba de aislamiento en cada tabla nueva.
- [ ] Migración aplicada a la base local y a `zurqen_test`.
- [ ] Endpoints con `Produces*` y permiso declarado; tipos del frontend regenerados (`pnpm --dir frontend api:tipos`).
- [ ] Probado en el navegador con un usuario de cada función que aplique.
- [ ] Textos y errores en español de México; ningún secreto ni contraseña en el repositorio o en los registros.
- [ ] `docs/` y `CLAUDE.md` actualizados si cambió una decisión o un requisito.

## Demo del martes 22 de diciembre

1. Con `crear-empresa-inicial`, se da de alta la empresa y la persona de Dirección; entra y cambia la contraseña temporal.
2. ZURQEN le pide activar el segundo factor; lo activa con la app del teléfono y guarda los códigos de recuperación.
3. Cierra sesión y vuelve a entrar con contraseña y código.
4. Da de alta, en el diálogo "Agregar persona", a una persona de Ventas y a una con Administración y Dirección a la
   vez, con nombre, apellidos y número de empleado; enciende "El número de empleado es obligatorio".
5. Ventas entra: no ve Usuarios ni Funciones y permisos, y si llama a la API directamente recibe 403.
6. Dirección concede a Ventas "ver facturas" y vuelve obligatorio su segundo factor: en su siguiente clic, Ventas tiene
   que activarlo. Intentar quitarle a Dirección "administrar usuarios" se rechaza.
7. Cinco contraseñas incorrectas bloquean la cuenta; se muestra la hora de desbloqueo.
8. Dirección restablece el segundo factor de la persona de Ventas desde Usuarios; Ventas tiene que activarlo de nuevo.
9. Configuración › Bitácora muestra todo lo anterior con usuario, fecha e IP, sobre quién fue cada acción y cómo se
   inició sesión, y se filtra por persona (lo que hizo y lo que se hizo sobre ella); se muestra en CI que la base
   rechaza editarla o borrarla.
10. En CI: pruebas de arquitectura en verde y una prueba que falla a propósito si un módulo referencia la implementación de otro.
11. Sin `Zurqen:Instalacion`, o con un modo distinto del guardado en la base, el servidor no arranca y dice por qué.

## Riesgos del sprint y qué se recorta

| Riesgo | Mitigación |
| --- | --- |
| El sprint no tiene colchón | Recortes acordados de antemano (abajo); lo recortado se anota en la retro y pasa al colchón del S2 |
| La reestructura (PR 1) se come más de dos días | Es la base de todo lo demás y del S2: no se recorta; se recorta lo de abajo |
| El almacén de usuarios propio de Identity (D4) es más trabajo de lo previsto | Se prueba el día 3 con la función de búsqueda antes de construir endpoints encima; si se atasca, se usa la opción A (usuarios sin RLS) para no frenar el sprint, y C se termina en el S2 |
| Cookies entre `:5173` y `:5080` en desarrollo | El proxy de Vite (D8) elimina el problema; se configura el día 5 antes que cualquier pantalla |

Si falta tiempo, se recorta en este orden, porque el S2 no lo necesita: (0) el PR 11 (pasa al colchón antes del S6
con el PR 12), (1) el PR 8 completo (pasa al colchón del S2, como estaba planeado), (2) filtros de la bitácora (queda listado por fecha), (3) límite de peticiones por IP (queda el bloqueo por cuenta), (4) pantalla de Funciones y permisos (los ajustes
se hacen por API; la matriz predeterminada ya cubre la operación). No se recorta: reestructura y pruebas de arquitectura,
secretos, inicio de sesión con segundo factor, permisos en el servidor, usuarios y bitácora en la base, que son entradas del S2.

## Lo que pasa al S2

Nada: la pantalla de Bitácora y restablecer el segundo factor desde Usuarios, que el plan original pasaba al S2,
regresaron al S1 como PR 8 con el ajuste del 16 de diciembre. El PR 12 (nombre de usuario) va al colchón antes del S6
(ajuste del 17 de diciembre), no al S2. El S2 hereda el ajuste "El número de empleado es obligatorio", que pasa a Configuración › Empresa.

## Lo que el S1 deja listo para el S2

- Las seis entradas que pide el [plan del S2](s2-datos-para-facturar.md#entradas-del-s1-sin-ellas-el-s2-no-arranca):
  Núcleo en `Modulos/Nucleo` y esquema `nucleo`, `Zurqen.Worker`, pruebas de arquitectura, sesión con funciones y
  permisos, bitácora, `user-secrets` y `Zurqen.Compartido` (la D1 del S2 queda cerrada).
- `IBitacora` en `Zurqen.Nucleo.Contratos`, lista para registrar el alta y el reemplazo de CSD y e.firma.
- Permisos `ConfigurarEmpresa` y `ConfigurarCertificados` declarados para los endpoints del S2.
- Pendiente fuera del sprint: elegir el PAC y contratar su sandbox antes del 25 de enero, cuando empieza el S3.
