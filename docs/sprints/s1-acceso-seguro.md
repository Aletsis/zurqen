# S1 · Acceso seguro — plan de trabajo

> Sprint del lunes 4 al viernes 15 de enero de 2027 (10 días hábiles). Índice: [docs/](../README.md) ·
> Plan general: [Arquitectura y sprints](../arquitectura-y-sprints.md) · Sprint siguiente: [S2](s2-datos-para-facturar.md).

## Objetivo

Al cerrar el S1, cada persona de la empresa entra a ZURQEN desde el navegador con su correo, su contraseña y, si es
de Dirección, un segundo factor; solo ve y hace lo que sus funciones permiten, y las acciones sensibles quedan en una
bitácora que nadie puede editar. Por dentro, el código queda organizado como monolito modular, con las reglas de
dependencia verificadas en CI y sin secretos en el repositorio: la base que el S2 pide en sus "Entradas del S1".

| Historia | Requisitos | Prioridad |
| --- | --- | --- |
| HU-NUC-01 Iniciar sesión de forma segura | RF-NUC-01, RF-NUC-02 | Debe (RF-NUC-02: Debería, por confirmar) |
| HU-NUC-02 Acceso según funciones | RF-NUC-03, RF-NUC-05 | Debe |
| Base técnica (sin historia de usuario) | RNF-MAN-01 | Debe |

RF-NUC-04 (aislamiento por empresa) ya se entregó en el S0; el S1 no debe romperlo al mover tablas ni al agregar usuarios.
Requisitos no funcionales que el S1 debe cumplir: RNF-SEG-01 (cookies solo por HTTPS fuera de desarrollo),
RNF-SEG-02 (RLS y aislamiento en cada tabla nueva), RNF-SEG-04 (bloqueo tras 5 intentos, cierre por inactividad a los
60 minutos), RNF-SEG-05 (dependencias nuevas sin vulnerabilidades altas), RNF-CUM-01 (bitácora sin poder borrarse) y
RNF-MAN-01 (reglas de dependencia en CI).

## Punto de partida (S0)

Ya existe y no se rehace: CI con PostgreSQL real, migraciones en base vacía, contrato OpenAPI y tipos del frontend al
día, auditoría de dependencias y Dependabot; RLS con `app_empresa_actual()` en `empresas` y `series`; patrones del
Núcleo (`Entidad`, `Resultado<T>`, `IManejador`, `Pagina<T>`, `IModulo`). Lo que falta para el S1:

- Todo vive en `backend/src/Zurqen.Nucleo`, esquema `public`; no hay `Contratos`, `Worker` ni pruebas de arquitectura.
- La empresa activa llega por `X-Empresa-Id` (solo Development); en producción no hay forma de autenticarse.
- `appsettings.Development.json` tiene la contraseña de `zurqen_app`.

## Decisiones técnicas a cerrar el día 1

| # | Decisión | Propuesta |
| --- | --- | --- |
| D1 | Clases base que necesitan todos los módulos (es la D1 del plan del S2, adelantada) | Proyecto `backend/src/Compartido/Zurqen.Compartido` (no es módulo: sin tablas ni endpoints) con las mismas carpetas por capa: `Entidad`, `EntidadDeEmpresa`, `Resultado`, `Error`, `IManejador`, `IUnidadDeTrabajo`, `Pagina`, `SolicitudDePagina`, `IEmpresaActual`, `IModulo`, `ResultadoHttp` y `EmpresaRlsInterceptor`. Las pruebas de arquitectura lo permiten a todos y le prohíben referenciar módulos |
| D2 | Mover el Núcleo al esquema `nucleo` | Aún no hay datos en producción: se regenera una sola migración `Inicial` en `nucleo`, con su historial en `nucleo.__ef_migraciones`, y se recrean las bases locales. `app_empresa_actual()` queda en `public` porque la usan todos los esquemas. Cada módulo tendrá su propio historial de migraciones |
| D3 | Mecanismo de autenticación | ASP.NET Core Identity (`UserManager`, `SignInManager`) con cookie `HttpOnly`, `Secure` fuera de desarrollo y `SameSite=Strict`, expiración deslizante de 60 min y bloqueo de 15 min tras 5 intentos (RNF-SEG-04). Endpoints propios en `/api/v1/nucleo/sesion`, no `MapIdentityApi` (trae registro abierto y mensajes en inglés). Sin registro público. Los tokens Bearer para las apps Tauri se agregan después de la V2 |
| D4 | Usuarios y RLS: al iniciar sesión todavía no hay empresa activa, y en SaaS una persona tendrá varias empresas | `nucleo.usuarios` (credenciales de Identity) es global, **sin** `empresa_id`, como excepción documentada en `CLAUDE.md`. `nucleo.membresias` (`empresa_id`, `usuario_id`, `funciones`, `activa`) lleva RLS normal más una segunda política `usuario_id = app_usuario_actual()` para que, al iniciar sesión, la persona vea solo sus empresas. Los usuarios de una empresa se listan siempre a través de `membresias`; ningún endpoint lista `usuarios` directamente |
| D5 | Autorización por acción | Enum `Permiso` (por ejemplo `ConfigurarEmpresa`, `AdministrarUsuarios`, `VerBitacora`, `AdministrarSeries`, más los de sprints futuros) y matriz función → permisos en `Dominio` del Núcleo. Filtro `.RequerirPermiso(Permiso.X)` en cada endpoint y política de respaldo que exige sesión: lo no marcado se niega. Las funciones se leen por petición (no viajan en la cookie), así que quitar una función aplica de inmediato. Una prueba recorre todos los endpoints y falla si alguno no declara permiso o `AllowAnonymous` explícito |
| D6 | Segundo factor | TOTP (RFC 6238, apps como Google Authenticator) con el soporte de Identity y 10 códigos de recuperación de un solo uso. El QR se dibuja en el navegador a partir de la URI `otpauth://`. Una persona de Dirección sin segundo factor activo solo puede llegar a la pantalla para activarlo |
| D7 | Bitácora inmutable | `nucleo.bitacora` (`empresa_id`, usuario, acción, entidad, id, antes/después en `jsonb` sin secretos, IP, fecha) con RLS. `zurqen_app` solo tiene `INSERT` y `SELECT`, y un trigger rechaza `UPDATE`, `DELETE` y `TRUNCATE` incluso para el dueño. Se escribe en la misma transacción que el cambio con `IBitacora` publicada en `Zurqen.Nucleo.Contratos`. La IP sale de `ForwardedHeaders` con la lista de proxies de confianza configurada (el proxy HTTPS llega en el S6). Los intentos fallidos con un correo desconocido no tienen empresa: van al registro estructurado, nunca con la contraseña |
| D8 | Mismo origen y CSRF | En desarrollo, Vite hace proxy de `/api` y `/health` a `:5080`, así navegador y API comparten origen y la cookie `SameSite=Strict` basta; en producción el backend sirve la SPA (S6). Además, los métodos que cambian estado exigen un encabezado propio (`X-Zurqen`), que obliga a una petición previa CORS desde otro origen. `VITE_API_URL` queda para Tauri |
| D9 | Secretos y llaves | `dotnet user-secrets` en `Zurqen.Api` y `Zurqen.Worker` para la cadena de conexión; `appsettings.Development.json` queda sin contraseñas. Las llaves de Data Protection (cifran la cookie y los tokens de Identity) se guardan en una carpeta configurable fuera del repositorio, legible solo por el usuario del servicio en el servidor. CI sigue con variables de entorno |
| D10 | Alcance del Worker en el S1 | Host genérico que compone módulos (sin endpoints) y ejecuta comandos de consola; el primero es `crear-empresa-inicial`, que llama al caso de uso del Núcleo. La tabla outbox y su entrega se construyen con el primer evento que tenga consumidor (`EmpresaCreada` o `CfdiTimbrado` hacia Impuestos); se anota como pendiente en Arquitectura |

## Preguntas para Dirección (Definition of Ready, antes del 4 de enero)

- [ ] ¿El segundo factor es obligatorio para Dirección? (RF-NUC-02 está "por confirmar"). Propuesta: obligatorio para
  Dirección, opcional para Ventas y Administración.
- [ ] Matriz de permisos. Propuesta: Ventas — clientes, productos y cotizaciones; Administración — facturas, timbrado,
  cancelación, cobros, gastos, pagos de impuestos y series; Dirección — todo lo anterior más datos de la empresa,
  CSD y e.firma, usuarios y funciones, bitácora y estimados. Una persona con varias funciones suma sus permisos.
- [ ] ¿Quién ve la bitácora? Propuesta: solo Dirección.
- [ ] Contraseña olvidada: todavía no hay canal de correo (RF-IMP-05 deja otros canales por definir). Propuesta: en la
  V1, Dirección genera una contraseña temporal que se cambia al entrar; sin recuperación por correo.
- [ ] Lista de personas que usarán ZURQEN y sus funciones, para el alta inicial y la demo.

## Plan día por día

Cada bloque termina en un PR propio con CI en verde y los requisitos citados; el frontend de cada historia va en su mismo PR.

| Día | Fecha | Trabajo | PR |
| --- | --- | --- | --- |
| 1 | lun 4 | Planeación con Dirección (45 min). Cerrar D1–D10. Crear `Zurqen.Compartido` y mover las clases base; mover el Núcleo a `Modulos/Nucleo/` y crear `Zurqen.Nucleo.Contratos` | 1 |
| 2 | mar 5 | Esquema `nucleo` y migración regenerada (D2); `Zurqen.Worker`; `Zurqen.Arquitectura.Tests`; CI, README y `CLAUDE.md` con las rutas nuevas | 1 |
| 3 | mié 6 | Mañana: secretos fuera del repositorio y Data Protection (D9). Tarde: `Usuario`, `Membresia` y `Funcion` en el dominio, tablas de Identity y `membresias` con RLS | 2 · 3 |
| 4 | jue 7 | Iniciar y cerrar sesión, sesión actual, bloqueo e inactividad, claim `empresa_id`, límite de peticiones en el inicio de sesión, comando `crear-empresa-inicial` | 3 |
| 5 | vie 8 | Frontend: proxy de Vite, pantalla de inicio de sesión, contexto de sesión, rutas protegidas y regreso al inicio de sesión ante 401 | 3 |
| 6 | lun 11 | Segundo factor: activar con QR, verificar al entrar, códigos de recuperación, obligatorio para Dirección; pantallas | 4 |
| 7 | mar 12 | Bitácora: tabla inmutable, `IBitacora`, registro de inicio de sesión y del segundo factor, consulta paginada | 5 |
| 8 | mié 13 | Permisos (D5), filtro `RequerirPermiso`, prueba que recorre los endpoints; series protegidas | 6 |
| 9 | jue 14 | Administración de usuarios: alta con contraseña temporal, funciones, desactivar, restablecer segundo factor (todo a bitácora); pantallas de Usuarios y Bitácora | 6 |
| 10 | vie 15 | Prueba de punta a punta en el navegador con un usuario de cada función, colchón, revisión con demo y retrospectiva | — |

## Detalle por PR

### PR 1 · `feat/nucleo-modulos` — RNF-MAN-01

- `Zurqen.Compartido` (D1) y Núcleo en `backend/src/Modulos/Nucleo/Zurqen.Nucleo` con `Zurqen.Nucleo.Contratos` (vacío por ahora salvo lo que pida el PR 5).
- Migración `Inicial` regenerada en el esquema `nucleo` (D2), con las mismas políticas RLS y permisos; la prueba de
  aislamiento existente debe pasar sin cambios de fondo.
- `Zurqen.Worker` (D10): host genérico que recorre los `IModulo`; ningún endpoint.
- `Zurqen.Arquitectura.Tests` con NetArchTest: un módulo solo referencia `Contratos` de otro; Núcleo, Fiscal y
  Compartido no dependen de módulos; `Dominio` no referencia EF Core ni ASP.NET; los hosts no contienen tipos de negocio.
  Las reglas se escriben por convención para que Fiscal y Comercial (S2) queden cubiertos al crearse.
- CI: rutas nuevas en `dotnet ef`, migraciones por módulo en un paso que recorra los módulos.
- `CLAUDE.md`, README y Arquitectura: estado actual, comandos y la excepción de D4 (se documenta aquí, se usa en el PR 3).

### PR 2 · `fix/secretos` — RNF-SEG-01

- `UserSecretsId` en Api y Worker; `appsettings.Development.json` sin contraseñas; README con los comandos
  `dotnet user-secrets set`.
- Data Protection persistida en `Zurqen:Llaves:Carpeta` (D9); al faltar en producción, la API no arranca y lo dice.
- La API rechaza arrancar fuera de Development si la cadena de conexión usa `postgres` o `zurqen_owner`.

### PR 3 · `feat/nucleo-inicio-sesion` — RF-NUC-01, RNF-SEG-04

- Dominio: `Usuario` (correo, nombre, activo), `Membresia` con una o varias `Funcion` (Ventas, Administración,
  Dirección; al menos una), sin dependencias de Identity. La entidad de Identity vive en `Infraestructura` y comparte el id.
- Tablas `nucleo.usuarios` (global, D4) y `nucleo.membresias` (RLS con `FORCE`, dos políticas, permisos a
  `zurqen_app`); `app_usuario_actual()` en `public`, fijada por el mismo interceptor de conexión.
- `POST /api/v1/nucleo/sesion` (correo y contraseña), `DELETE /api/v1/nucleo/sesion`, `GET /api/v1/nucleo/sesion`
  (usuario, empresa, funciones, si debe activar el segundo factor o cambiar la contraseña),
  `PUT /api/v1/nucleo/sesion/contrasena`. El grupo `/api/v1` exige sesión salvo `POST sesion`.
- Mensaje único para correo o contraseña incorrectos (sin revelar si el correo existe); 423 con la hora de desbloqueo.
  Contraseñas de al menos 12 caracteres, sin reglas de composición. Límite de peticiones por IP en `POST sesion`.
- `EmpresaActualMiddleware`: la empresa sale del claim; `X-Empresa-Id` sigue solo en Development para las pruebas.
- Comando `dotnet run --project backend/src/Zurqen.Worker -- crear-empresa-inicial` que da de alta la empresa y una
  persona de Dirección con contraseña temporal (fija `app.empresa_id` antes de insertar, por el `WITH CHECK`).
- Frontend: proxy de Vite (D8), `Iniciar sesión`, cambio de contraseña obligatorio, menú con el nombre y `Cerrar sesión`,
  rutas protegidas y aviso de sesión vencida.
- Pruebas: dominio, manejadores con dobles, integración de bloqueo al quinto intento, expiración deslizante,
  aislamiento de `membresias` entre dos empresas y que una persona sin membresía activa no pueda entrar.

### PR 4 · `feat/nucleo-segundo-factor` — RF-NUC-02

- `POST /api/v1/nucleo/sesion/segundo-factor/activacion` (regresa la URI `otpauth://` una sola vez),
  `.../activacion/confirmar` (código de 6 dígitos, regresa los 10 códigos de recuperación), `.../verificacion` al entrar
  y `.../recuperacion` con un código de un solo uso.
- Dirección sin segundo factor: la sesión queda limitada a activarlo (D6); el resto de los endpoints responde 403 con
  un mensaje que lo explica.
- Los intentos fallidos de código cuentan para el mismo bloqueo de RNF-SEG-04.
- Frontend: activar con QR y lista de códigos para guardar, pedir el código al entrar, usar un código de recuperación.
- Pruebas: con un reloj falso, código válido, vencido y repetido; un código de recuperación no sirve dos veces.

### PR 5 · `feat/nucleo-bitacora` — RF-NUC-05, RNF-CUM-01

- Tabla `nucleo.bitacora` inmutable (D7) con RLS, `FORCE`, solo `INSERT`/`SELECT` a `zurqen_app` y trigger contra
  `UPDATE`/`DELETE`/`TRUNCATE`; prueba de aislamiento.
- `IBitacora.Registrar(accion, entidad, id, antes, despues)` en `Zurqen.Nucleo.Contratos`; el usuario y la IP salen del
  contexto de la petición, no del llamador.
- Acciones del S1: inicio de sesión, bloqueo, activación y restablecimiento del segundo factor. Las de RF-NUC-05 que
  llegan después ya tienen su lugar: cambios de permisos (PR 6), CSD y e.firma (S2), timbrado (S3), cancelación (S5) y
  pago de impuestos (S5).
- `GET /api/v1/nucleo/bitacora` paginado por cursor, con filtro por usuario, acción y fechas.
- Pruebas: `zurqen_app` no puede actualizar ni borrar (error de PostgreSQL), una transacción revertida no deja registro,
  `antes`/`despues` no contienen campos marcados como secretos.

### PR 6 · `feat/nucleo-funciones` — RF-NUC-03

- `Permiso` y matriz función → permisos (D5) con la versión que apruebe Dirección; `RequerirPermiso` en todos los
  endpoints, incluidos los de series del S0.
- `/api/v1/nucleo/usuarios`: listar (por `membresias`), alta con contraseña temporal, cambiar funciones, desactivar
  (cierra sus sesiones al cambiar el sello de seguridad), restablecer segundo factor. Solo con `AdministrarUsuarios`.
- Reglas en el dominio: nadie se quita a sí mismo la función de Dirección, y siempre queda al menos una persona activa
  de Dirección (422).
- Cada cambio va a la bitácora con antes y después.
- Frontend: Configuración › Usuarios y Configuración › Bitácora; el menú oculta lo que la persona no puede usar (el
  servidor igual lo niega).
- Pruebas: matriz completa (cada función contra cada permiso), prueba que recorre los endpoints, 403 para Ventas en
  usuarios y bitácora, cambio de funciones con efecto inmediato.

## Lista de verificación de cada PR

- [ ] Requisitos citados en el PR y en los nombres o comentarios de las pruebas.
- [ ] Pruebas de dominio y de integración; RLS, `FORCE`, permisos a `zurqen_app` y prueba de aislamiento en cada tabla
  nueva (o la excepción de D4 documentada).
- [ ] Migración aplicada a la base local y a `zurqen_test`.
- [ ] Endpoints con `Produces*` y permiso declarado; tipos del frontend regenerados (`pnpm --dir frontend api:tipos`).
- [ ] Probado en el navegador con un usuario de cada función que aplique.
- [ ] Textos y errores en español de México; ningún secreto ni contraseña en el repositorio o en los registros.
- [ ] `docs/` y `CLAUDE.md` actualizados si cambió una decisión.

## Demo del viernes 15

1. Con `crear-empresa-inicial`, se da de alta la empresa y la persona de Dirección; entra y cambia la contraseña temporal.
2. ZURQEN le pide activar el segundo factor; lo activa con la app del teléfono y guarda los códigos de recuperación.
3. Cierra sesión y vuelve a entrar con contraseña y código.
4. Da de alta a una persona de Ventas y a una con Administración y Dirección a la vez.
5. Ventas entra: no ve Usuarios ni Bitácora, y si llama a la API directamente recibe 403.
6. Cinco contraseñas incorrectas bloquean la cuenta; se muestra la hora de desbloqueo.
7. Dirección quita una función a alguien y el cambio aplica en su siguiente clic.
8. La bitácora muestra todo lo anterior con usuario, fecha e IP; se muestra en CI que la base rechaza editarla o borrarla.
9. En CI: pruebas de arquitectura en verde y una prueba que falla a propósito si un módulo referencia la implementación de otro.

## Riesgos del sprint y qué se recorta

| Riesgo | Mitigación |
| --- | --- |
| La reestructura (PR 1) se come más de dos días | Es la base de todo lo demás y del S2: no se recorta; se recorta lo de abajo |
| Identity y RLS se estorban (Identity consulta usuarios antes de que haya empresa) | D4 separa credenciales globales de membresías con RLS; se prueba el día 3 antes de construir endpoints encima |
| Cookies entre `:5173` y `:5080` en desarrollo | El proxy de Vite (D8) elimina el problema; se configura el día 5 antes que cualquier pantalla |
| Dirección no confirma la matriz de permisos a tiempo | Se implementa la propuesta; la matriz es una tabla en código y cambiarla es un PR pequeño |

Si falta tiempo, se recorta en este orden, porque el S2 no lo necesita: (1) pantalla de Bitácora (queda la consulta por
API), (2) restablecer segundo factor desde la interfaz (queda un comando del Worker), (3) filtros de la bitácora (queda
listado por fecha), (4) límite de peticiones por IP (queda el bloqueo por cuenta). No se recorta: reestructura y pruebas
de arquitectura, secretos, inicio de sesión, permisos y bitácora en la base, que son entradas del S2.

## Lo que el S1 deja listo para el S2

- Las seis entradas que pide el [plan del S2](s2-datos-para-facturar.md#entradas-del-s1-sin-ellas-el-s2-no-arranca):
  Núcleo en `Modulos/Nucleo` y esquema `nucleo`, `Zurqen.Worker`, pruebas de arquitectura, sesión con funciones y
  permisos, bitácora, `user-secrets` y `Zurqen.Compartido` (la D1 del S2 queda cerrada).
- `IBitacora` en `Zurqen.Nucleo.Contratos`, lista para registrar el alta y el reemplazo de CSD y e.firma.
- Permisos `ConfigurarEmpresa` y `ConfigurarCertificados` declarados para los endpoints del S2.
- Pendiente fuera del sprint: elegir el PAC y contratar su sandbox antes del 1 de febrero.
