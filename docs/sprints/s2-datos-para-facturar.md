# S2 · Datos para facturar — plan de trabajo

> Sprint del lunes 28 de diciembre de 2026 al miércoles 20 de enero de 2027 (17 días hábiles; el 1 de enero es feriado).
> Se adelantó tres semanas con el ajuste del 16 de diciembre (ver el [S1](s1-acceso-seguro.md#ajuste-del-16-de-diciembre)) y
> creció siete días con el ajuste del 17 de diciembre (plataforma modular, ver abajo). Índice: [docs/](../README.md) ·
> Plan general: [Arquitectura y sprints](../arquitectura-y-sprints.md).

## Objetivo

Al cerrar el S2, Dirección puede dejar la empresa lista para facturar desde el navegador: módulos activados, datos
fiscales, logotipo, sucursales, CSD y e.firma guardados cifrados, series de folios por sucursal, catálogos del SAT
cargados, clientes y productos. Todo lo que el S3 necesita para timbrar la primera factura queda hecho; nada del S3 se
adelanta.

**Ajuste del 17 de diciembre de 2026.** ZURQEN pasa a ser una plataforma de módulos activables con sucursales
([Diseño](../diseno.md#módulos-activables-y-sucursales)). Esa base va al inicio del S2, antes de crear Fiscal y
Comercial, para que nazcan activables y las series nazcan por sucursal. El sprint suma dos PRs (módulos activables y
sucursales) y siete días hábiles, que salen del colchón antes del S3.

| Historia | Requisitos | Prioridad |
| --- | --- | --- |
| HU-NUC-06 Módulos activables | RF-NUC-13, RNF-MAN-03 | Debe |
| HU-NUC-03 Empresa con CSD y e.firma | RF-NUC-06, RF-NUC-07, RF-NUC-08, RF-NUC-10 | Debe |
| HU-NUC-07 Sucursales | RF-NUC-14 | Debe |
| HU-FAC-02 (base) Folios sin huecos | RF-NUC-09 | Debe |
| HU-COM-02 Catálogo con claves SAT | RF-FIS-01, RF-COM-03 | Debe |
| HU-COM-01 Clientes con datos fiscales | RF-COM-01, RF-COM-02 | Debe |
| HU-COM-04 Direcciones de entrega o servicio | RF-COM-07 | Debe |

Requisitos no funcionales que el S2 debe cumplir: RNF-SEG-02 (RLS y aislamiento), RNF-SEG-03 (CSD y e.firma cifrados,
nunca al navegador ni a registros), RNF-MAN-01 (almacenamiento y llaves detrás de interfaces, reglas de dependencia en CI), RNF-MAN-03 (un módulo nuevo no
cambia el Núcleo ni los demás).

## Entradas del S1 (sin ellas el S2 no arranca)

El código actual es del S0. El S2 supone que el S1 entregó:

- [ ] Núcleo movido a `backend/src/Modulos/Nucleo/` y al esquema `nucleo`; `Zurqen.Worker` creado.
- [ ] Proyecto de pruebas de arquitectura (`Zurqen.Arquitectura.Tests`) con las reglas de dependencia.
- [ ] Inicio de sesión con las funciones de cada empresa (nace con Ventas, Administración y Dirección) y autorización por acción configurable por
  función (RF-NUC-01 a 03), con los permisos `ConfigurarEmpresa` y `ConfigurarCertificados` ya declarados.
- [ ] Bitácora inmutable (RF-NUC-05): el S2 la usa al cambiar CSD o e.firma.
- [ ] Secretos con `dotnet user-secrets`: la llave maestra del S2 se guarda igual.
- [ ] **Núcleo compartido** (decisión D1, cerrada en el [S1](s1-acceso-seguro.md)): `Entidad`, `Resultado`, `Error`, `IManejador`, `Pagina` e `IModulo`
  fuera de `Zurqen.Nucleo`, para que Fiscal y Comercial los usen sin depender de la implementación del Núcleo.

Si algo de esta lista se mueve al S2, sale del alcance la misma cantidad de trabajo (ver "Qué se recorta").

## Decisiones técnicas a cerrar el día 1 (D8 a D10 ya cerradas)

| # | Decisión | Propuesta |
| --- | --- | --- |
| D1 | Regla 4: Núcleo y Fiscal no dependen de ningún módulo, pero ambos necesitan las clases base y el RFC | **Cerrada en el S1**: `Zurqen.Compartido` ya existe con las clases base. En el S2 solo se le agrega el objeto de valor `Rfc` |
| D2 | Núcleo debe validar el régimen fiscal y el código postal de la empresa contra los catálogos de Fiscal sin depender de Fiscal | Puerto `ICatalogosSat` en `Zurqen.Compartido`, implementado por Fiscal; el host lo compone. Núcleo y Comercial validan por ese puerto |
| D3 | Los catálogos del SAT son iguales para todas las empresas | Tablas globales en el esquema `fiscal`, **sin** `empresa_id` ni RLS, con `GRANT SELECT` a `zurqen_app` (sin escritura). Se documenta como excepción en `CLAUDE.md` y en Arquitectura |
| D4 | Folios sin huecos: la serie (Núcleo) y el documento (Facturación, Comercial) viven en DbContexts distintos y deben confirmarse en la misma transacción | Una conexión y una transacción por solicitud, compartidas por los DbContexts de los módulos. `IFoliador` en `Zurqen.Nucleo.Contratos` toma el folio con `UPDATE … SET siguiente_folio = siguiente_folio + 1 … RETURNING`, que bloquea la fila hasta el commit; si el documento se revierte, el folio no se consume |
| D5 | Cifrado de CSD y e.firma | Cifrado de sobre: AES-256-GCM con una llave de datos por secreto, envuelta por la llave maestra de `IProveedorLlaves` (`user-secrets` en local, archivo legible solo por el usuario del servicio en el servidor). Cada registro guarda la versión de la llave maestra para poder rotarla |
| D6 | Dónde vive el logotipo | `IAlmacenArchivos` con implementación en disco (ruta configurable fuera del repositorio); solo PNG o JPEG de hasta 1 MB, se verifica el contenido y no solo la extensión. Sin SVG (riesgo de XSS en el PDF y en la interfaz) |
| D7 | Bibliotecas del frontend | TanStack Query para consultas (ya previsto en Arquitectura) y React Hook Form; los errores de campo salen del ProblemDetails del servidor, sin repetir la validación en esquemas a mano |
| D8 | Activar un módulo: ¿cambio de esquema o dato? | **Cerrada el 17 de diciembre**: dato en `nucleo.modulos_de_empresa`; el esquema de todos los módulos siempre está migrado (ver [Módulos activables](../arquitectura-y-sprints.md#módulos-activables)) |
| D9 | El enum `Permiso` del Núcleo obligaría al Núcleo a conocer los permisos de todos los módulos | **Cerrada el 17 de diciembre**: cada módulo declara sus permisos en su `Contratos` y los publica en su manifiesto; los nombres son únicos en la plataforma y en la base siguen guardándose por nombre, sin migrar datos. `VerFacturas`, `Timbrar` y `Cancelar` se mudan a Facturación cuando ese módulo exista (S3) |
| D10 | Lugar de expedición del CFDI | **Cerrada el 17 de diciembre**: el código postal de expedición es de la sucursal; la empresa conserva el de su domicilio fiscal. La "Matriz" de cada empresa toma por omisión el código postal del domicilio fiscal |

## Preguntas para Dirección (Definition of Ready, antes del 28 de diciembre)

- [ ] ¿Se importan los clientes y productos de las hojas de cálculo actuales? (decisión abierta del diseño). Si sí, se
  agrega una importación por CSV como historia aparte; si no hay capacidad, pasa al S4.
- [ ] ¿Los precios del catálogo se capturan antes o después de IVA? Propuesta: antes de IVA, como van en el CFDI.
- [ ] ¿Hay clientes extranjeros (RFC `XEXX010101000`)? Propuesta: fuera de la V1, que factura solo en pesos y a clientes nacionales.
- [ ] ¿La empresa está en región fronteriza (IVA 8 %)? Define la tasa por defecto de los productos.
- [ ] Datos reales a la mano para la demo de cierre: constancia de situación fiscal y, solo en el servidor, CSD y e.firma.
  En desarrollo se usan los certificados de prueba que publica el SAT.

## Plan día por día

Cada bloque entrega una historia de la base de datos a la pantalla y termina en un PR propio, con CI en verde y
los requisitos citados. El frontend de cada historia va en su mismo PR.

| Día | Fecha | Trabajo | PR |
| --- | --- | --- | --- |
| 1 | lun 28 dic | Planeación con Dirección (45 min). Cerrar D2–D7. Manifiesto en `IModulo` (clave, nombre, dependencias, permisos, aportes a plantillas) y su prueba de arquitectura | 1 |
| 2 | mar 29 dic | `nucleo.modulos_de_empresa`, activar y desactivar con dependencias y bitácora, política `ModuloActivo:<clave>` | 1 |
| 3 | mié 30 dic | Permisos declarados por módulo: catálogo y plantillas armados desde los manifiestos (D9) | 1 |
| 4 | jue 31 dic | Módulos activos en `/sesion`, manifiesto de los módulos del frontend, Configuración › Módulos | 1 |
| 5 | lun 4 ene | Crear el módulo Fiscal (`Modulos/Fiscal/Zurqen.Fiscal`, esquema `fiscal`, módulo base) y pruebas de arquitectura para Fiscal | 2 |
| 6 | mar 5 ene | Importador de catálogos del SAT y consulta con búsqueda | 2 |
| 7 | mié 6 ene | `Rfc` en `Zurqen.Compartido`. Base del frontend (TanStack Query, tabla con cursor, selector de catálogo, errores de campo). Datos fiscales de la empresa | 3 |
| 8 | jue 7 ene | Logotipo con `IAlmacenArchivos`, pantalla de Configuración › Empresa | 3 |
| 9 | vie 8 ene | Sucursales: tabla, "Matriz" en cada empresa, código postal de expedición validado, `IConsultaSucursales` | 4 |
| 10 | lun 11 ene | Configuración › Sucursales y prueba de aislamiento | 4 |
| 11 | mar 12 ene | `IProveedorLlaves` y lectura de certificados (dominio puro, pruebas con certificados de prueba del SAT) | 5 |
| 12 | mié 13 ene | Guardado de CSD y e.firma, endpoints, bitácora, RLS, pantalla y aviso de vencimiento | 5 |
| 13 | jue 14 ene | `IFoliador` con transacción compartida, series por sucursal, prueba de concurrencia, pantalla de series | 6 |
| 14 | vie 15 ene | Módulo Comercial (activable) y clientes | 7 |
| 15 | lun 18 ene | Productos y servicios | 8 |
| 16 | mar 19 ene | Prueba de punta a punta en el navegador con un usuario de cada función; colchón | — |
| 17 | mié 20 ene | Revisión con demo y retrospectiva | — |

## Detalle por PR

### PR 1 · `feat/nucleo-modulos-activables` — RF-NUC-13, RNF-MAN-03

- `IModulo` suma el manifiesto: clave (la de su ruta), nombre y descripción, si es base, claves de los módulos de los
  que depende, permisos que declara y su valor en cada plantilla de función. Prueba de arquitectura: las dependencias
  del manifiesto incluyen las referencias a `Contratos`, el Núcleo no conoce ningún módulo y ningún nombre de
  permiso se repite.
- Permisos por módulo (D9): el Núcleo arma `CatalogoDePermisos` y `MatrizDePermisos` con lo que publican los
  manifiestos. Los permisos que ya existen conservan su nombre; los de Facturación siguen en el Núcleo hasta el S3.
  Permiso nuevo `AdministrarModulos`, candado de Dirección.
- `nucleo.modulos_de_empresa` (`empresa_id`, clave, activo, activado y desactivado en/por) con RLS, `FORCE`, permisos y
  prueba de aislamiento. Las empresas nuevas nacen solo con la base; el comando de consola que crea empresas acepta
  `--modulos` desde que existe el primer módulo que se activa (Comercial, PR 7).
- Activar pregunta a `IModulosContratados` (RF-NUC-16); en el S2 solo existe la implementación de la instalación
  dedicada, que permite todos. Activar exige dependencias activas (422 con la lista que falta); desactivar se niega si otro módulo activo depende
  (422 con la lista). Ambos quedan en la bitácora. Desactivar no borra datos.
- Política `ModuloActivo:<clave>` en cada grupo `/api/v1/<modulo>` que no sea base, evaluada en cada petición: 403 con
  "El módulo X no está activo en esta empresa". `AutorizacionApiTests` verifica que todo módulo no base la declare.
- Configuración › Funciones solo muestra los permisos de módulos activos; los ajustes guardados de un módulo inactivo
  se conservan pero no conceden nada.
- `GET /api/v1/nucleo/modulos` (catálogo con estado) y `PUT /api/v1/nucleo/modulos/{clave}` (activar o desactivar);
  `/sesion` regresa las claves activas.
- Frontend: cada `modulos/<modulo>/` exporta su manifiesto (clave, rutas, menú); la app monta solo los activos y una
  ruta de un módulo inactivo lleva a una página que lo explica. Configuración › Módulos con dependencias visibles y
  confirmación al desactivar.
- Pruebas: dependencias en ambos sentidos, 403 de un módulo inactivo, permisos de un módulo inactivo que no conceden,
  menú del frontend con y sin módulo.

Decisiones al implementarlo:

- **`Permiso` es un nombre**: `Permiso` pasa a `Zurqen.Compartido` como un valor con el nombre del permiso; cada módulo
  tiene su enum en su `Contratos` (`PermisoDelNucleo`) y declara cada permiso en su manifiesto con grupo, nombre,
  descripción y las plantillas que lo tienen por omisión (Dirección, todos). El arranque y una prueba de arquitectura
  rechazan nombres repetidos. El OpenAPI describe `Permiso` como texto con los nombres de todos los manifiestos, así que
  el frontend sigue generando su tipo.
- **Sin fila, inactivo**: `nucleo.modulos_de_empresa` solo tiene filas de módulos que se activaron alguna vez; desactivar
  marca la fila y `zurqen_app` no tiene `DELETE`. Activar y desactivar bloquean la fila de la empresa hasta guardar,
  para que dos cambios simultáneos no dejen un módulo activo sin su dependencia. Pedir el estado que ya tiene no cambia
  nada ni va a la bitácora (`modulo.activado`, `modulo.desactivado`, con clave, nombre y estado).
- **`IModulosActivos` en `Zurqen.Nucleo.Contratos`**: las claves activas de la empresa (incluidas las base), leídas una
  vez por petición; las usan la sesión, los permisos disponibles y la política, y las usarán las tareas y consumidores
  de los demás módulos. `IModulosContratados` responde que sí a todo en la instalación dedicada.
- **La política la pone el host**: `MapearModulos` (Compartido) publica cada módulo bajo `/api/v1/<clave>` y agrega
  `ModuloActivo:<clave>` al grupo de los que no son base; un módulo no la declara por su cuenta. El 403 nombra al módulo
  y se evalúa después del segundo factor y antes que el permiso.
- **Ajustes de módulos inactivos**: la matriz solo cuenta los permisos disponibles; los ajustes guardados de un módulo
  inactivo se conservan y vuelven a aplicar al reactivarlo. Pedir un permiso de un módulo inactivo es un 400.
- **Frontend**: cada definición dice a qué módulo del servidor pertenece (Configuración, al Núcleo). El menú muestra
  los activos en la sesión; los que aún no tienen página siguen como aviso de lo que viene. Configuración › Módulos
  explica qué impide activar o desactivar cada uno antes del clic, y el servidor igual lo valida.
- **`ModuloActivado` todavía no se publica**: no hay outbox ni consumidor; llega con Impuestos, como dice la
  arquitectura. Las pruebas de punta a punta usan dos módulos de prueba (sin rutas) que solo existen en la fábrica de la
  API.

### PR 2 · `feat/fiscal-catalogos` — RF-FIS-01

- Catálogos del Anexo 20 que usa la V1: `c_RegimenFiscal` (con columnas persona física/moral), `c_UsoCFDI` (con los
  regímenes de receptor permitidos, que el S3 usa para RF-FIS-04), `c_ClaveProdServ`, `c_ClaveUnidad`, `c_CodigoPostal`
  (con estado y huso horario, para la fecha local del CFDI en el S3), `c_FormaPago`, `c_MetodoPago`, `c_Moneda`,
  `c_Impuesto`, `c_TipoFactor`, `c_TasaOCuota`, `c_ObjetoImp`, `c_TipoDeComprobante`, `c_Exportacion`, `c_TipoRelacion`.
- Cada fila con `vigente_desde` / `vigente_hasta`; cada importación registra versión y fecha de publicación del SAT.
- Importación idempotente desde el `catCFDI.xls` oficial con un comando del Worker
  (`dotnet run --project backend/src/Zurqen.Worker -- importar-catalogos --archivo <archivo>`); la lógica vive en Fiscal.
- `GET /api/v1/fiscal/catalogos/{catalogo}?buscar=&vigentesAl=` paginado; búsqueda por clave o descripción con índice
  `pg_trgm` en `c_ClaveProdServ` (≈52 mil filas) y `c_CodigoPostal` (≈95 mil).
- Implementación de `ICatalogosSat` (D2). Fiscal se declara módulo base en su manifiesto.
- Pruebas: parser con un extracto del archivo del SAT, reimportación sin duplicar, vigencia, búsqueda, y que
  `zurqen_app` no pueda escribir en `fiscal`.

Decisiones al implementarlo:

- **Rol `zurqen_catalogos`**: el Worker corre con `zurqen_app`, que solo lee `fiscal`, así que el comando escribe con su
  propia conexión (`ConnectionStrings:CatalogosSat`) y un rol que puede insertar y actualizar los catálogos, pero no
  borrarlos. La API y el Worker arrancan sin esa cadena. Las pruebas de importación usan el mismo rol, nunca
  `zurqen_owner`. El rol se crea antes de migrar (README y CI).
- **Una tabla para todos los catálogos**: `fiscal.claves_de_catalogo` (catálogo, clave, descripción, vigencia y
  `atributos` en `jsonb` con lo propio de cada uno: persona física y moral, regímenes del receptor, huso horario…).
  `ICatalogosSat` y la API entregan `ClaveSat` con esos atributos; `CatalogoSat` documenta cuáles tiene cada catálogo.
  La unicidad es por `identidad`, que es la clave salvo en `c_TasaOCuota` (no tiene clave: se distingue por impuesto,
  factor, tipo, valores y uso) y `c_Estado` (país y clave).
- **Se agrega `c_Estado`**: la descripción de cada código postal es el nombre de su estado.
- **El archivo se lee por texto, no por posición**: el bloque de versión y los encabezados se ubican por su texto, con
  la segunda fila de encabezados donde la hay; Excel guarda muchas claves como número, así que se completan los ceros
  (`1` → `01` en `c_FormaPago`). `c_CodigoPostal` viene en dos hojas. Con el archivo del 4 de diciembre de 2026 se leen
  95,748 códigos postales y 52,513 claves de productos en unos 3 segundos.
- **Idempotente y sin borrar**: una fila igual no se toca; una que cambió se actualiza; una que el SAT deja de publicar
  se conserva. Cada catálogo se guarda en su transacción y deja su registro en `fiscal.importaciones_de_catalogo`
  (versión, revisión, fecha de publicación, archivo, filas, nuevas y cambiadas). Al ser global, no va a la bitácora.
- **Búsqueda**: texto normalizado (minúsculas, sin acentos) con clave, descripción y, en productos, las "palabras
  similares" del SAT; cada palabra buscada debe aparecer (`LIKE` con índice `pg_trgm`). Sin `vigentesAl`, la consulta
  entrega las vigentes hoy en el centro de México; `todas=true` incluye las vencidas.
- **Permiso `VerCatalogosSat`** (grupo Fiscal), que Ventas y Administración tienen por omisión.
- **`Rfc` pasa al PR 3**, donde lo usan los datos fiscales de la empresa.
- **Cursor inválido**: `CursorDePagina` respondía 500 con un texto que no es Base64; ahora es 400, en todos los listados.

### PR 3 · `feat/nucleo-empresa` — RF-NUC-06, RF-NUC-10

- `Rfc` como objeto de valor: 12 caracteres (moral) o 13 (física), letras con Ñ y &, fecha válida, homoclave;
  reconoce los genéricos `XAXX010101000` y `XEXX010101000`. Pruebas con casos válidos e inválidos.
- `Empresa.ActualizarDatosFiscales` regresa `Resultado`: régimen fiscal vigente y compatible con el tipo de persona del RFC,
  código postal existente en `c_CodigoPostal`, nombre tal como en la constancia (sin "S.A. de C.V." para CFDI 4.0: se avisa en la interfaz).
- `GET/PUT /api/v1/nucleo/empresa`, `PUT/GET /api/v1/nucleo/empresa/logotipo` (escribir exige `ConfigurarEmpresa`).
- Frontend: base compartida (D7) y Configuración › Empresa con vista previa del logotipo.
- El ajuste "El número de empleado es obligatorio" (RF-NUC-11, S1 · PR 10) se mueve de Configuración › Usuarios a
  Configuración › Empresa.
- Pruebas: dominio, manejadores con dobles, endpoint de logotipo (tipo y tamaño), almacén en disco con carpeta temporal.

Decisiones al implementarlo:

- **Leer también exige `ConfigurarEmpresa`**: hoy solo la pantalla de Configuración usa los datos completos; lo que los
  demás necesitan (nombre y RFC) ya viene en `/sesion`.
- **RFC**: se valida forma, fecha y tipo de persona, no el dígito verificador: hay RFC expedidos por el SAT que no lo
  cumplen. Los genéricos son válidos como `Rfc`, pero no para una empresa.
- **Régimen y código postal son 400 por campo**, con todos los errores juntos, para que cada uno salga en su campo. Un RFC
  que ya tiene otra empresa es 409.
- **`crear-empresa-inicial` solo valida la forma**: puede correr antes de importar los catálogos. Régimen y código postal
  se revisan contra el SAT al guardar los datos fiscales en la pantalla.
- **Logotipo**: el tipo sale del contenido (firma PNG o JPEG), nunca del nombre ni de lo que declara el navegador. La
  empresa guarda la clave, el tipo y el peso; cada logotipo tiene una clave nueva. El archivo se escribe antes de
  confirmar la transacción y el anterior se borra después: si algo falla puede quedar un archivo huérfano, nunca una
  empresa que apunte a un archivo que no existe. Pasar de 2 MB corta la petición con 413.
- **`Zurqen:Archivos:Carpeta`**, obligatoria fuera de desarrollo en la API y el Worker, con la misma ruta. Dentro, una
  carpeta por empresa; solo la lee el usuario del servicio.
- **Base del frontend (D7)**: `ProveedorDeConsultas` (caché propia por persona y empresa; un 4xx no se reintenta), `Campo` y
  `mostrarErrores` (errores del ProblemDetails en su campo) y `SelectorDeCatalogo` para los catálogos cortos. La tabla con
  cursor llega con su primer uso (PR 7) y el selector con búsqueda, con el suyo (PR 8).

### PR 4 · `feat/nucleo-sucursales` — RF-NUC-14

- `Sucursal`: clave (única en la empresa), nombre, código postal de expedición vigente en `c_CodigoPostal` (por
  `ICatalogosSat`), activa. `nucleo.sucursales` con RLS, `FORCE`, permisos y prueba de aislamiento.
- La migración crea la "Matriz" de cada empresa existente; las empresas nuevas nacen con ella. Toma el código postal
  del domicilio fiscal (D10) y se puede cambiar. No se desactiva la única sucursal activa.
- `IConsultaSucursales` en `Zurqen.Nucleo.Contratos` (la usan las series en el PR 6 y Facturación en el S3 para el
  lugar de expedición y la hora local).
- `/api/v1/nucleo/sucursales`: alta, edición, desactivar, listado; escribir exige `ConfigurarEmpresa`. Bitácora.
- Frontend: Configuración › Sucursales.
- Sin límites por persona (RF-NUC-15, posterior).

Decisiones al implementarlo:

- **La "Matriz" es una sucursal como las demás**: se le puede cambiar la clave, el nombre y el código postal, y
  desactivarla si hay otra activa. Ninguna regla la busca por su nombre.
- **Su código postal se copia una sola vez**, al crear la empresa o en la migración. Cambiar después el domicilio fiscal
  no mueve el de ninguna sucursal: el lugar de expedición solo cambia cuando alguien lo decide en Sucursales. En el alta de
  la empresa no se revisa contra el SAT, porque puede correr antes de importar los catálogos; al editarla, sí.
- **Clave**: hasta 10 letras sin acento, números o guiones, en mayúsculas. Es única en la empresa aunque la sucursal esté
  desactivada (409).
- **También se puede volver a activar** (`POST /sucursales/{id}/activar`), porque la clave sigue ocupada y las series
  seguirán colgando de ella. No hay `DELETE`, ni en la API ni en los permisos de `zurqen_app`.
- **Siempre queda una activa** (422): cambiar el estado bloquea la fila de la empresa antes de leer, igual que los
  módulos (`NucleoDbContext.BloquearEmpresaAsync`), para que dos bajas simultáneas no dejen a la empresa sin ninguna.
- **Leer también exige `ConfigurarEmpresa`**, porque solo las usa su pantalla. El PR 6 abre la lectura a
  `AdministrarSeries`, que las necesita en la pantalla de series.
- **`IConsultaSucursales.ObtenerAsync` regresa también las desactivadas**, con `Activa`, porque los documentos ya emitidos
  las siguen mostrando. Quien emite uno nuevo revisa que esté activa.
- **Bitácora**: `sucursal.creada`, `sucursal.editada`, `sucursal.activada` y `sucursal.desactivada`. La "Matriz" de una
  empresa nueva va dentro de `empresa.creada`.

### PR 5 · `feat/nucleo-certificados` — RF-NUC-07, RF-NUC-08

- Lectura del `.cer` (X.509 DER): RFC del sujeto (OID 2.5.4.45), número de certificado (20 dígitos), vigencia,
  emisor del SAT. Distingue CSD de e.firma por su uso de llave: un CSD subido como e.firma, o al revés, se rechaza con 422.
- Descifrado del `.key` (PKCS#8 cifrado) con la contraseña y comprobación de que la llave privada corresponde al
  certificado firmando y verificando un texto de prueba.
- Rechazos con mensaje claro: contraseña incorrecta (422), RFC distinto al de la empresa (422), certificado vencido o aún
  no vigente (422), archivo que no es certificado (400).
- Tabla `nucleo.certificados` (`empresa_id`, tipo, número, RFC, vigencia, `.cer`, `.key` y contraseña cifrados (D5),
  versión de llave, activo). Uno activo por tipo; el anterior queda inactivo para auditoría. RLS, `FORCE`, permisos y
  prueba de aislamiento.
- `POST /api/v1/nucleo/certificados/{csd|efirma}` (multipart, exige `ConfigurarCertificados`) y `GET` con datos públicos
  (número, vigencia, días para vencer). Nunca regresa el `.key` ni la contraseña.
- Bitácora: alta y reemplazo de CSD y e.firma (RF-NUC-05).
- Aviso de vencimiento: los días para vencer se calculan al consultar; la pantalla y el inicio muestran un aviso desde
  30 días antes. Los recordatorios por Worker llegan con RF-IMP-05 (S6).
- La e.firma queda marcada para uso exclusivo de servicios del SAT; su consumo (descarga masiva) es del S5.
- Pruebas de RNF-SEG-03: el cuerpo del multipart no aparece en registros, el DTO no tiene campos secretos, el texto
  guardado en la base no contiene el `.key` en claro.

Decisiones al implementarlo:

- **Dónde vive la llave maestra**: fuera de desarrollo, en la carpeta `Zurqen:LlaveMaestra:Carpeta`, un archivo por versión
  (`1.llave`, `2.llave`…) con 32 bytes en base64. La versión más alta cifra lo nuevo; las anteriores siguen abriendo lo
  suyo. La API y el Worker no arrancan si falta, si otro usuario del servidor puede leer el archivo o si la llave viene en la
  configuración. En desarrollo va en `user-secrets` (`Zurqen:LlaveMaestra:Valor`); sin ella todo funciona menos subir
  certificados.
- **El cifrado es de la plataforma** (`ICifradorDeSecretos` en `Zurqen.Compartido`): lo usarán también las credenciales
  del PAC (S3). Cada secreto se ata a su empresa y a su certificado, así que copiado a otra fila no se abre.
- **El `.cer` no se cifra**: es público y viaja en cada CFDI. Se cifran el `.key`, tal como lo entregó el SAT, y la contraseña.
- **CSD o e.firma**: se distinguen por el uso de la llave del certificado; solo la e.firma cifra datos o acuerda llaves.
- **Emisor**: se reconoce por el nombre del SAT, sin comprobar la firma de su autoridad certificadora. Un certificado falso no
  pasa del PAC ni del SAT, y así no hay que mantener los certificados raíz del SAT en ZURQEN.
- **Lo que no es un certificado del SAT o una llave es 400 en su campo**, con todos los errores juntos. Lo que sí lo es pero no
  sirve (otro tipo, otro RFC, vencido, contraseña incorrecta, llave de otro certificado) es 422.
- **La petición no pasa de 48 KB**: así ASP.NET Core la mantiene en memoria y la llave nunca se escribe en un temporal del disco.
- **Un certificado no se edita ni se borra**: `zurqen_app` solo puede cambiar la columna `activo`. Cambiar de llave maestra (volver
  a cifrar lo guardado) necesitará su propio permiso y un comando; no está en el S2.
- **Subir otra vez el mismo certificado** lo reemplaza: es como se recupera la empresa si se pierde la llave maestra.
- **Si cambia el RFC de la empresa**, sus certificados no se desactivan: quedan como "de otro RFC" y la pantalla pide subir los
  nuevos. Quien selle (S3) revisa que el CSD esté vigente y sea del RFC de la empresa.
- **Avisos**: los días se cuentan en el centro de México. En el inicio los ve quien tiene `ConfigurarCertificados`, que es
  quien puede cambiarlos.
- **Bitácora**: `csd.registrado`, `csd.reemplazado`, `efirma.registrada` y `efirma.reemplazada`, con número, RFC y vigencia.
- **Pendiente**: probar con los certificados de prueba que publica el SAT y con uno real en el servidor. Las pruebas usan
  certificados hechos con la misma forma y una llave cifrada con openssl en el formato de las del SAT (PBES2 con 3DES).

### PR 6 · `feat/nucleo-folios` — RF-NUC-09

- Conexión y transacción por solicitud compartidas entre DbContexts (D4); `IUnidadDeTrabajo` las confirma o revierte juntas.
- `IFoliador.TomarSiguienteAsync(serieId)` en `Zurqen.Nucleo.Contratos`; error 409 si la serie está inactiva.
- Series de una sucursal (D10): editar prefijo solo si aún no se ha tomado un folio, desactivar, una serie
  predeterminada por tipo de documento en cada sucursal.
- Pruebas contra PostgreSQL real: 50 tomas concurrentes dan folios 1–50 sin huecos ni duplicados; una transacción
  revertida no consume folio.
- Frontend: Configuración › Series.

Decisiones al implementarlo:

- **Una conexión y una transacción por petición**: cada módulo registra su DbContext con `AgregarContexto` y lo hereda de
  `ContextoDeModulo` (`Zurqen.Compartido`), que lo inscribe en la `TransaccionCompartida` de la petición. La unidad de trabajo
  común guarda todos los contextos usados y confirma una vez; si uno choca con un índice único, se revierte todo. Lo que no se
  confirma se revierte al terminar la petición.
- **También resuelve la bitácora de los demás módulos**: su registro se guarda en la transacción del cambio, aunque el
  cambio sea de otro DbContext.
- **El foliador recibe también el tipo de documento**: `TomarSiguienteAsync(serieId, tipoDocumento)`. Así un pago nunca
  toma el folio de una serie de facturas (422). Regresa además la sucursal, de donde salen el lugar y la hora de expedición.
- **Una sucursal desactivada tampoco da folios** (409), aunque sus series sigan activas.
- **El folio se toma al final**, con el documento ya validado: quien pida otro de la misma serie espera a que se confirme.
- **Tomar un folio no va aparte a la bitácora**: queda en el movimiento del documento que lo usa.
- **Toda serie empieza en el folio 1.** Continuar la numeración de otro sistema no está en el requisito.
- **El prefijo es único por empresa y tipo de documento**, no por sucursal y contando las desactivadas: prefijo y folio
  identifican al documento. Dos sucursales usan prefijos distintos.
- **La predeterminada**: la primera serie activa de un tipo en una sucursal lo es sola, y elegir otra se la quita a la
  anterior. No se desactiva mientras haya otra activa de su tipo (422); si es la última, sí. Un índice único parcial
  garantiza que no haya dos.
- **Una serie se desactiva, no se borra** (`zurqen_app` ya no tiene `DELETE` sobre `nucleo.series`), y se puede volver a activar:
  sigue en el folio en que iba. Ni la sucursal ni el tipo de una serie cambian.
- **Candado de la empresa**: `BloquearEmpresaAsync` usa `FOR NO KEY UPDATE` en lugar de `FOR UPDATE`. Sigue poniendo en fila
  los cambios de series, sucursales o módulos, pero ya no choca con quien inserta documentos de la empresa.
- **Series anteriores**: la migración las pone en la sucursal activa más antigua, con la primera de cada tipo como predeterminada.
- **Leer las sucursales** se abre a `AdministrarSeries`; cambiarlas sigue siendo de `ConfigurarEmpresa`.
- **Bitácora**: `serie.creada`, `serie.editada`, `serie.activada`, `serie.desactivada` y `serie.predeterminada-elegida`.

### PR 7 · `feat/comercial-clientes` — RF-COM-01, RF-COM-02

- Módulo Comercial (`Zurqen.Comercial` y `Zurqen.Comercial.Contratos`, esquema `comercial`) y sus reglas de arquitectura.
  Activable: su manifiesto declara sus permisos (clientes, productos) y su valor en las plantillas; sus rutas exigen
  `ModuloActivo:comercial`.
- `Cliente`: RFC, nombre fiscal, régimen fiscal, código postal, uso de CFDI por defecto, correo y teléfono opcionales,
  borrado lógico. Tipo de persona derivado del RFC. Público en general (`XAXX010101000`) con régimen 616 y uso S01.
- RFC único por empresa entre los clientes activos: índice único parcial y 409 con mensaje claro.
- `IConsultaClientes` en Contratos (la usan Facturación en el S3 y cotizaciones en el S4).
- `/api/v1/comercial/clientes`: alta, edición, baja lógica, listado por cursor con búsqueda por RFC o nombre.
- Prueba de aislamiento de `clientes` y prueba de que dos empresas sí pueden tener el mismo RFC de cliente.
- Frontend: Comercial › Clientes (lista con búsqueda y formulario).

Decisiones al implementarlo:

- **Permisos**: `VerClientes` y `AdministrarClientes`; Ventas y Administración tienen los dos por omisión. Para leer basta
  cualquiera. Los de productos se declaran en el PR 8, con sus pantallas.
- **Baja**: `POST /clientes/{id}/desactivar`. El cliente dado de baja ya no se lista, edita ni reactiva (404), y su RFC queda
  libre para darlo de alta otra vez. La fila se conserva: `zurqen_app` no tiene `DELETE` sobre `comercial.clientes`.
- **`IConsultaClientes` también regresa a los dados de baja**, con su estado: los documentos que ya los usan deben poder leerlos.
- **Público en general** exige 616 y S01, y también un código postal vigente. En el CFDI va el del lugar de expedición: lo
  pone el S3 al timbrar.
- **Clientes extranjeros** (`XEXX010101000`): se rechazan, según la propuesta de que queden fuera de la V1. Falta que Dirección
  lo confirme.
- **Régimen y uso de CFDI** se validan contra el catálogo vigente y el tipo de persona. Que el uso se permita para el régimen
  (RF-FIS-04) lo valida Fiscal en el S3.
- **El teléfono se guarda con 10 dígitos**: se aceptan espacios, guiones, paréntesis, puntos y `+52`.
- **La búsqueda** ignora mayúsculas y acentos, y encuentra cualquier parte del RFC o del nombre. Sin índice de trigramas: con
  RLS, PostgreSQL no lo usaría para `LIKE`.
- **Sin llave foránea a `nucleo.empresas`**: un módulo no toca las tablas de otro (regla 1). RLS limita cada fila a su empresa.
- **Reglas comunes**: el correo, el texto de búsqueda y las reglas de código postal y régimen pasaron a `Zurqen.Compartido`,
  porque ya las usan dos módulos.
- **`crear-empresa-inicial --modulos comercial`** crea la empresa con esos módulos activos. No agrega dependencias: si falta
  una, lo dice.
- **Bitácora**: `cliente.creado`, `cliente.editado` y `cliente.desactivado`. Guardar sin cambios no deja movimiento.
- **Pantalla**: `TablaConCursor` (listado con "Cargar más") y `PaginaConSecciones` (inicio de un módulo) son compartidas.

Ajuste del 19 de diciembre de 2026 (`feat/comercial-clientes-sin-datos-fiscales`): ZURQEN es para empresas de cualquier ramo, y
muchas cotizan a prospectos o venden a quien no pide factura. Se hizo antes de que Facturación y las cotizaciones usaran
`IConsultaClientes`.

- **Solo el nombre es obligatorio**, y es como lo conoce la empresa: puede ser el comercial. Los clientes que ya existían
  tomaron su nombre fiscal. El nombre puede repetirse.
- **Los datos fiscales van todos o ninguno** (`datosFiscales`, o null): así basta con que existan para saber que están completos,
  y una restricción de la tabla lo garantiza. Se validan igual que antes, y se pueden agregar o quitar al editar.
- **Quien facture (S3) revisa que el cliente tenga `DatosFiscales`**, además de que esté activo, y vuelve a validar sus claves.
- **El RFC sigue sin repetirse** entre los clientes activos, y puede haber varios sin RFC.
- **CN01 (nómina) y CP01 (pagos) ya no se admiten** como uso por defecto: ninguna factura a un cliente los lleva.
- **La búsqueda** incluye el nombre, el RFC y el nombre fiscal.
- **Queda para después**, cada uno con su requisito: varios contactos y direcciones por cliente, crédito y condiciones de venta,
  clientes extranjeros y campos propios de cada empresa.

Ajuste del 22 de diciembre de 2026 (`feat/comercial-direcciones-de-cliente`, RF-COM-01 y RF-COM-07, HU-COM-04): los datos
fiscales piden el domicilio fiscal completo, y la dirección donde se entrega o se presta un servicio no siempre es esa. Se hizo
antes de que las cotizaciones (S4) y Pedidos (después de la V2) usaran direcciones.

- **Domicilio fiscal completo** dentro de `DatosFiscales`: calle, número exterior (S/N si no tiene), número interior opcional,
  colonia, código postal y municipio o alcaldía. El estado no se captura: es la descripción del código postal en `c_CodigoPostal`.
  Va completo o no va, y una restricción de la tabla lo garantiza. Del público en general (`XAXX010101000`) basta el código postal.
- **Los clientes que ya existían conservan solo su código postal** hasta que se editen; la lista los marca con «Falta el domicilio
  fiscal». Quien facture en el S3 decide si lo exige.
- **`Direccion`** es un objeto de valor de `Zurqen.Compartido` (con `DireccionCapturada` y sus reglas), para que la usen otros
  módulos. País no se guarda todavía: los clientes extranjeros siguen fuera de la V1.
- **Direcciones de entrega o servicio** en `comercial.direcciones_de_cliente`, de 0 a n por cliente: nombre para reconocerla,
  dirección, referencias, quién recibe y su teléfono, y si es para entregas, servicios o ambos (al menos uno). La primera queda
  como predeterminada (`clientes.direccion_predeterminada_id`, sin llave foránea para no formar un ciclo); al dar de baja la
  predeterminada pasa a serlo la activa más antigua. Se dan de baja, nunca se borran (`zurqen_app` no tiene `DELETE`).
- **Rutas** bajo `/clientes/{id}/direcciones`: listar (`VerClientes` o `AdministrarClientes`), agregar, editar, `predeterminar`
  y `desactivar` (`AdministrarClientes`). Bitácora: `direccion_de_cliente.creada`, `.editada`, `.predeterminada` y
  `.desactivada`. Los errores de la dirección llegan como `direccion.<campo>` (y los del domicilio, `domicilio.<campo>`).
- **`IConsultaClientes.ListarDireccionesAsync`** regresa las activas, la predeterminada primero. Quien las use en un documento
  (cotización, pedido) guarda el id **y una copia** de la dirección: cambiarla o darla de baja no altera lo ya emitido.
- **Pantalla**: el domicilio fiscal va en la sección de datos fiscales, con el estado a la vista; el botón «Direcciones» de cada
  cliente abre sus direcciones, con «Usar el domicilio fiscal» para copiarlo al agregar una.
- RLS con `FORCE`, permisos a `zurqen_app` y prueba de aislamiento de la tabla nueva.

### PR 8 · `feat/comercial-productos` — RF-COM-03

- `Producto`: descripción, número de identificación opcional, clave de producto o servicio y clave de unidad vigentes,
  precio unitario en pesos antes de IVA (`numeric(18,6)`, texto en JSON), objeto de impuesto e impuestos por defecto
  (traslado de IVA a tasa 16 %, 8 %, 0 % o exento, validados contra `c_TasaOCuota`).
- Las retenciones quedan modeladas pero sin reglas hasta que el despacho las confirme (pregunta abierta, S3).
- `IConsultaProductos` en Contratos; `/api/v1/comercial/productos` con el mismo patrón que clientes.
- Prueba de aislamiento de `productos`.
- Frontend: Comercial › Productos y servicios, con selector de clave SAT con búsqueda y montos en formato es-MX.

Decisiones al implementarlo:

- **Permisos**: `VerProductos` y `AdministrarProductos`; Ventas y Administración tienen los dos por omisión. Para leer basta
  cualquiera.
- **Baja**: igual que en clientes (`POST /productos/{id}/desactivar`, sin reactivación ni `DELETE` para `zurqen_app`).
  `IConsultaProductos.ObtenerAsync` recibe varios ids, para leer de una vez las partidas de un documento, y regresa también a los
  dados de baja, con su estado.
- **Precio**: mayor que cero, porque el SAT no admite conceptos en cero, con hasta seis decimales. Se aceptan comas de miles
  bien puestas; `1,5` se rechaza en lugar de leerse como quince. La regla es `MontoEnTexto` (`Zurqen.Compartido`).
- **Objeto de impuesto**: solo 01 a 04. Del 05 al 08 son casos especiales (PODEBI, IEPS) que ZURQEN no calcula, y se rechazan con
  un mensaje que lo dice. El IVA es obligatorio con 02 y no se admite con los demás.
- **IVA**: la tasa debe estar vigente en `c_TasaOCuota` como traslado; exento no está en ese catálogo y no se busca ahí. El SAT
  publica el 8 % como «IVA Crédito aplicado del 50%». Que el 8 % solo se use con claves del estímulo de la región fronteriza
  (RF-FIS-04) se valida en el S3.
- **Retenciones**: `ImpuestoDeProducto` ya distingue traslado y retención, pero todavía no se capturan ni tienen columnas.
- **El número de identificación puede repetirse**: es un dato del CFDI, no la llave del producto.
- **La búsqueda** ignora mayúsculas y acentos, e incluye la descripción, el número de identificación y la clave del SAT.
- **Sugerencias de claves** (`GET /fiscal/catalogos/{catalogo}/sugerencias?buscar=`): las 20 más parecidas. Primero la clave exacta,
  luego las descripciones que empiezan con lo escrito y luego las más cortas. El listado por clave dejaba «Kilogramo» en el
  lugar 118 y «Metro» en el 268.
- **Bitácora**: `producto.creado`, `producto.editado` y `producto.desactivado`. Guardar sin cambios no deja movimiento.
- **Pantalla**: `BuscadorDeCatalogo` (catálogos largos del SAT, también con teclado) y `enPesos` son compartidos.
- RLS con `FORCE`, permisos a `zurqen_app` y prueba de aislamiento de la tabla nueva.

## Ajustes después del recorrido de la demo (22 de diciembre de 2026)

El recorrido de la demo dejó cinco hallazgos, que se hacen antes del S3 en tres PRs: direcciones completas de la empresa y sus
sucursales; funciones propias de cada empresa y un permiso aparte para cambiar precios; y el rediseño de Configuración.

### PR 9 · `feat/nucleo-direcciones-completas` — RF-NUC-06, RF-NUC-14

- **Domicilio fiscal de la empresa y dirección de cada sucursal completos**, con el mismo objeto de valor `Direccion` que usan
  los clientes. Los errores llegan como `domicilio.<campo>` y `direccion.<campo>`.
- **Lo ya registrado conserva su código postal** y la pantalla dice que falta completarlo; al guardar los datos fiscales o editar
  la sucursal, se pide. No impide facturar: el CFDI solo lleva el código postal.
- **El comando `crear-empresa-inicial` sigue pidiendo solo el código postal**, y la "Matriz" nace con él: puede correr antes de
  importar los catálogos del SAT. Dirección completa las dos direcciones en Configuración.
- **En la base**, `CodigoPostal` sigue en su columna y el resto de la dirección va en columnas opcionales, todas o ninguna (lo
  garantiza una restricción de cada tabla).
- **Pantalla**: el formulario de sucursal ofrece «Usar el domicilio fiscal» si la empresa ya lo tiene completo.

### PR 10 · `feat/nucleo-funciones-propias` — RF-NUC-03, RF-COM-03

- **Funciones propias** (`POST`, `PUT` y `DELETE` en `/permisos/funciones`, con el permiso `ConfigurarPermisos`): se agregan con
  la plantilla Ventas o Administración, o sin permisos. Una función con plantilla sigue tomando de ella los permisos nuevos que
  lleguen con otros módulos.
- **El nombre no se repite** en la empresa, sin contar mayúsculas ni acentos.
- **Eliminar** solo se puede si nadie la tiene, contando a las personas desactivadas. La función Dirección no se duplica, no se
  renombra y no se elimina; Ventas y Administración sí se pueden renombrar o eliminar.
- **Bitácora**: `funcion.creada`, `funcion.renombrada` y `funcion.eliminada`, con los permisos que tenía.
- **Permiso «Cambiar precios»** (`CambiarPrecios`, en Ventas y Administración por omisión): el precio se cambia aparte, en
  `PUT /productos/{id}/precio`, con su acción `producto.precio-cambiado`. `AdministrarProductos` edita todo menos el precio, y dar
  de alta un producto exige los dos permisos.
- **Una función a la que se le había quitado `AdministrarProductos`** recibe `CambiarPrecios` si su plantilla lo tiene: hay que
  revisarla en Funciones y permisos.
- **Cambiar el precio en una cotización** es otra regla, y se decide en el S4.

### PR 11 · `feat/frontend-submenus` — RF-NUC-03, RF-NUC-10, RF-NUC-11

- **Submenú arriba del contenido** en Configuración y Comercial, en lugar de las tarjetas: un botón por grupo que despliega sus
  secciones. Solo muestra las que la persona puede abrir. Con un solo grupo, como Comercial, sus secciones van directo en la
  barra; con una sola sección, la abre sin submenú.
- **Grupos de Configuración**, con las mismas rutas de antes:
  - Empresa: Datos fiscales y logotipo, Sucursales.
  - Facturación: CSD y e.firma, Series de folios.
  - Personas y accesos: Usuarios, Funciones y permisos, Número de empleado obligatorio.
  - Sistema: Módulos, Bitácora.
- **Número de empleado obligatorio** tiene su propia ruta (`/configuracion/numero-de-empleado`) y conserva el permiso
  `ConfigurarEmpresa`.
- **Sin permiso para ninguna sección**, la página lo explica en vez de quedar vacía.
- **Teléfono**: la barra inferior muestra todas sus opciones, con la misma letra, y no tapa el contenido.
- **Logotipo**: un archivo que no es de verdad una imagen se rechaza al elegirlo, sin una vista previa rota.

### PR 12 · `feat/frontend-selector-de-funciones` — RF-NUC-03

- **Funciones de una persona**, al darla de alta y al editarla: una lista desplegable en la que también se escribe para buscar,
  en lugar de una casilla por función. Así cabe una empresa con 30 funciones o más.
- Se puede elegir más de una; las elegidas quedan a la vista y se quitan con un clic.
- La función que no se puede dar ni quitar (Dirección) sigue apareciendo, con el motivo.
- El control es `SelectorMultiple`, en `compartido/formularios`, para usarlo en otros módulos.

## Lista de verificación de cada PR

- [ ] Requisitos citados en el PR y en los nombres o comentarios de las pruebas.
- [ ] Pruebas de dominio y de integración; RLS, `FORCE`, permisos a `zurqen_app` y prueba de aislamiento en cada tabla nueva.
- [ ] Migración aplicada a la base local y a `zurqen_test`.
- [ ] Endpoints con `Produces*` en OpenAPI y tipos del frontend regenerados (`pnpm --dir frontend api:tipos`).
- [ ] Probado en el navegador con un usuario de cada función que aplique.
- [ ] Textos y errores en español de México; ningún secreto en el repositorio.
- [ ] `docs/` actualizado si cambió una decisión (D2–D7 al menos una vez).

## Demo del miércoles 20 de enero

1. Con Comercial desactivado, la ruta de clientes responde 403 y no está en el menú; Dirección lo activa en
   Configuración › Módulos y aparece.
2. Dirección captura los datos fiscales; un RFC mal formado y un régimen de persona moral para un RFC de persona física se rechazan.
3. Sube el logotipo y lo ve en Configuración.
4. Sube el CSD de prueba: se rechazan la contraseña incorrecta, un RFC de otra empresa y una e.firma subida como CSD;
   el CSD correcto muestra número y vigencia, y aparece en la bitácora.
5. Sube la e.firma de prueba.
6. Agrega una segunda sucursal con otro código postal de expedición.
7. Crea las series de factura, pago y cotización de cada sucursal; se muestra la prueba de concurrencia de folios en CI.
8. Ventas da de alta un prospecto solo con su nombre y después agrega sus datos fiscales; el mismo RFC en otro cliente se rechaza.
9. Da de alta un producto buscando su clave SAT y su unidad.
10. Un usuario de Ventas no puede ver ni cambiar el CSD.

## Riesgos del sprint y qué se recorta

| Riesgo | Mitigación |
| --- | --- |
| El S1 deja pendientes (sobre todo `Zurqen.Compartido` o la autorización) | Se resuelven el día 1 y se recorta en el orden de abajo |
| Formatos de llave del SAT que .NET no descifra | Probar el día 5 con los certificados de prueba del SAT y uno real en el servidor; si falla, BouncyCastle detrás de la misma interfaz |
| El archivo de catálogos del SAT cambia de formato | El importador valida encabezados y falla con un mensaje claro; los catálogos se revisan cada mes |
| Mover los permisos a los manifiestos (PR 1) rompe la autorización del S1 | Los nombres no cambian y las pruebas de autorización del S1 (`AutorizacionApiTests`, plantillas y candados) deben pasar sin tocarlas; si el PR 1 pasa de cuatro días, Configuración › Módulos queda solo por API y su pantalla pasa al colchón |
| Transacción compartida entre DbContexts más compleja de lo previsto | Es base del S3 y del S4: no se recorta; si consume el día 7, se recorta lo de abajo |

Si falta tiempo, se recorta en este orden, porque el S3 no lo necesita: (1) edición de series en la interfaz (se crean por API),
(2) búsqueda difusa de catálogos (queda búsqueda por prefijo), (3) aviso visual de vencimiento en el inicio (queda en Configuración),
(4) importación de clientes por CSV si se aprobó, (5) alta de sucursales adicionales en pantalla (queda la "Matriz"
editable y el alta por API). No se recorta nada que el S3 necesite: catálogos, datos fiscales, CSD, folios,
logotipo, clientes y productos.

## Lo que el S2 deja listo para el S3

- `ICatalogosSat`, `IFoliador`, `IConsultaSucursales`, `IConsultaClientes` e `IConsultaProductos` en sus Contratos.
- Activación de módulos lista para que Facturación nazca activable y dependa de Comercial.
- CSD descifrable dentro del servidor para sellar (el sellado en sí es RF-FAC-02, S3).
- Usos de CFDI con sus regímenes permitidos y códigos postales con huso horario, ya importados.
- Pendiente fuera del sprint: elegir el PAC y contratar su sandbox antes del 25 de enero, cuando empieza el S3. El
  sandbox se prueba en paralelo durante el S2, porque el colchón antes del S3 quedó en el 21 y 22 de enero.
