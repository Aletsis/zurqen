# ZURQEN

Plataforma de gestión para PyMEs mexicanas de distintos ramos, con módulos que cada empresa activa y varias sucursales:
primero cotización, facturación CFDI 4.0, impuestos y contabilidad electrónica SAT; después punto de venta, pedidos,
almacenes, RRHH y más.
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
dotnet test backend                                   # usa zurqen_test con zurqen_app (y zurqen_catalogos para importar)
backend/herramientas/cobertura.sh                     # pruebas + cobertura; falla bajo 80 % de líneas o ramas
backend/herramientas/mutaciones.sh [base|--todo]     # mutación de lo que cambió desde origin/main; falla bajo 80 %
dotnet run --project backend/src/Zurqen.Api           # http://localhost:5080
dotnet run --project backend/src/Zurqen.Worker        # host de tareas y comandos de consola (sin endpoints)
dotnet run --project backend/src/Zurqen.Worker -- importar-catalogos --archivo <catCFDI.xls>   # catálogos del SAT
cd backend && dotnet ef migrations add <Nombre> --project src/Modulos/<Modulo>/Zurqen.<Modulo> --output-dir Infraestructura/Datos/Migraciones
backend/herramientas/migraciones.sh aplicar           # dotnet ef database update de cada módulo, en orden
backend/herramientas/migraciones.sh verificar         # falla si un modelo tiene cambios sin migración
pnpm --dir frontend dev                               # http://localhost:5173
pnpm --dir frontend api:tipos                         # tipos TS desde backend/openapi/v1.json (lo escribe dotnet build)
pnpm --dir frontend build && pnpm --dir frontend lint
pnpm --dir frontend test:cobertura                    # Vitest + cobertura; falla bajo 80 %
pnpm --dir frontend test:mutaciones [-- base|--todo] # StrykerJS, igual que el backend
pnpm --dir frontend tauri dev                         # app de escritorio
```

`dotnet ef` solo funciona desde `backend/`: es una herramienta local declarada en `backend/dotnet-tools.json`
(la primera vez, `dotnet tool restore`).
Para migrar `zurqen_test`, define `ZURQEN_MIGRACIONES_CS` con el rol `zurqen_owner` (ver README).
Un módulo nuevo se agrega a `MODULOS` en `backend/herramientas/migraciones.sh` (el script falla si falta) y a los
dos hosts.

## Arquitectura: monolito modular

Módulos: Núcleo y Fiscal (base compartida), Comercial, Facturación, Impuestos (V1) y Contabilidad (V2); después de la
V2, punto de venta, pedidos, almacenes, RRHH y otros, con la misma forma. Un módulo nuevo no cambia el Núcleo ni a los
demás (RNF-MAN-03).
Hosts: `Zurqen.Api` (HTTP) y `Zurqen.Worker` (outbox, timbrado, descarga SAT, recordatorios y comandos de consola).
`Zurqen.Compartido` (`backend/src/Compartido/`) lleva las clases base de todos los módulos; no es módulo: sin tablas,
endpoints ni entidades de negocio, y no referencia ningún módulo.

Reglas de dependencia, verificadas en CI por `backend/tests/Zurqen.Arquitectura.Tests` (descubre los proyectos
por carpeta: `src/Modulos/<Modulo>/Zurqen.<Modulo>[.Contratos]/`):

1. Un módulo solo referencia el proyecto `Zurqen.<Modulo>.Contratos` de otro, nunca su implementación ni sus tablas.
2. Consultas entre módulos: síncronas, por interfaces en `Contratos`.
3. Efectos en otro módulo: eventos de integración escritos en la tabla outbox dentro de la misma transacción;
   el Worker los entrega con reintentos y cada consumidor es idempotente.
4. Núcleo y Fiscal no dependen de ningún otro módulo.
5. Los hosts solo componen módulos; sin lógica de negocio.

Dentro de un módulo: `Dominio/` (sin EF Core ni ASP.NET), `Aplicacion/` (sin `Infraestructura` ni `Endpoints`),
`Infraestructura/`, `Endpoints/`. Cada módulo implementa `IModulo` (registra servicios y rutas bajo
`/api/v1/<modulo>`); los hosts solo los recorren.
Estado actual (S3): existen el Núcleo (`backend/src/Modulos/Nucleo/`, esquema `nucleo`, `NucleoDbContext`) con
`Zurqen.Nucleo.Contratos`, y Fiscal (`backend/src/Modulos/Fiscal/`, esquema `fiscal`, `FiscalDbContext`, catálogos del
SAT) con `Zurqen.Fiscal.Contratos`, Comercial (`backend/src/Modulos/Comercial/`, esquema `comercial`,
`ComercialDbContext`, clientes y productos) con `Zurqen.Comercial.Contratos`, y Facturación (`backend/src/Modulos/Facturacion/`,
esquema `facturacion`, `FacturacionDbContext`, facturas, su XML sellado y su timbre) con `Zurqen.Facturacion.Contratos`. Los demás módulos consultan los catálogos por
`ICatalogosSat` (`Zurqen.Compartido`, D2 del S2), nunca por las tablas de Fiscal.

Plataforma modular (decidida el 17 de diciembre de 2026; se construye en el S2, PRs 1 y 4, ver
`docs/arquitectura-y-sprints.md#módulos-activables`):

- Activar un módulo es un dato de la empresa (`nucleo.modulos_de_empresa`), nunca un cambio de esquema: las migraciones
  de todos los módulos se aplican siempre. Núcleo y Fiscal son base y siempre están activos.
- Cada módulo publica un manifiesto en `IModulo` (clave, dependencias, permisos, aportes a las plantillas). Las rutas
  de un módulo no base exigen `ModuloActivo:<clave>`, que agrega el host (`MapearModulos`), no el módulo; sus tareas y
  consumidores de eventos ignoran a las empresas que no lo tienen activo (`IModulosActivos` en
  `Zurqen.Nucleo.Contratos`). Desactivar nunca borra datos.
- Sucursales en el Núcleo: toda empresa nace con "Matriz". La empresa sigue siendo el único límite de RLS; lo que es de
  una sucursal (series y, después, almacenes o cajas) lleva `sucursal_id`. El lugar de expedición del CFDI sale de la
  sucursal, que los demás módulos leen por `IConsultaSucursales` (`Zurqen.Nucleo.Contratos`). El código postal de la
  sucursal no sigue al del domicilio fiscal, y una sucursal se desactiva, nunca se borra.
- `Empresa.Domicilio` y `Sucursal.Direccion` son una `Direccion` completa o null (la empresa y su "Matriz" nacen solo con el
  código postal): no supongas que existen. `CodigoPostal` siempre está y es lo único que necesita el CFDI.

Patrones del Núcleo, a seguir en los demás módulos (las clases base están en `Zurqen.Compartido`):

- Entidades heredan de `Entidad` (UUID v7) o `EntidadDeEmpresa`; setters privados y fábricas que regresan
  `Resultado<T>`. Conceptos con reglas propias son objetos de valor (ej. `Prefijo`; el RFC es `Rfc`, en `Zurqen.Compartido`).
- Errores esperados: `ErrorDeValidacion` (400), `ErrorNoEncontrado` (404), `ErrorDeConflicto` (409),
  `ErrorDeRegla` (422). Solo `ResultadoHttp` los traduce a ProblemDetails.
- Un caso de uso = un `IManejador<TSolicitud, TRespuesta>` que depende de interfaces (repositorio,
  `IUnidadDeTrabajo`); se prueba con dobles en memoria. Los endpoints solo traducen HTTP ↔ caso de uso.
- Cada DbContext hereda de `ContextoDeModulo` y se registra con `AgregarContexto` (`Zurqen.Compartido`): todos los de una
  petición comparten conexión y transacción (D4 del S2), e `IUnidadDeTrabajo` los guarda y confirma juntos. No abras
  transacciones con `Database.BeginTransaction`: antes de bloquear filas, llama `db.Transaccion.IniciarAsync`.
- Folios (RF-NUC-09): solo por `IFoliador.TomarSiguienteAsync` (`Zurqen.Nucleo.Contratos`), al final del caso de uso y con el
  documento ya validado; el folio se consume solo si se guarda. Una serie se desactiva, nunca se borra, y hay una
  predeterminada por tipo de documento en cada sucursal.
- Archivos por `IAlmacenArchivos` (`Zurqen.Compartido`, D6 del S2), siempre de la empresa activa; la tabla guarda la clave.
  Guarda el archivo nuevo antes de confirmar la transacción y borra el anterior después. El tipo se decide por el
  contenido, nunca por el nombre.
- Reglas que dependen de varias filas (módulos y sus dependencias, al menos una sucursal activa, un certificado activo
  por tipo, una serie predeterminada): llama `NucleoDbContext.BloquearEmpresaAsync` desde el repositorio antes de leerlas; el candado dura hasta
  guardar.
- Secretos de las empresas (CSD, e.firma y sus contraseñas; después, los del PAC): siempre con `ICifradorDeSecretos`
  (`Zurqen.Compartido`, D5 del S2) y un contexto que diga de qué empresa y de qué registro son. Nunca van en un DTO, en la
  bitácora ni en registros, y el comando que los lleva no es un `record` (su `ToString` los escribiría).
- El CSD y la e.firma viven en `nucleo.certificados`: uno activo por tipo, y solo cambia la columna `activo`. La e.firma es solo para
  servicios del SAT, nunca para sellar. Quien los use revisa antes su vigencia y que sean del RFC de la empresa.
- Lo demás que el Núcleo publica en sus Contratos: `IConsultaEmpresa` (RFC, razón social, régimen y logotipo del emisor), `IConsultaSeries`,
  `IConsultaCertificados` (por qué no se puede sellar, nunca el certificado ni su llave) e `IPermisosDeLaSesion`, para cuando un permiso depende de los
  datos y no solo del endpoint.
- Facturas (RF-FAC-01): la factura guarda una copia de su cliente y de cada producto, con sus ids; un cambio posterior en Comercial
  no la toca, y guardar el borrador vuelve a copiarlos. Un borrador no tiene folio y es lo único que se elimina. Lo desactivado o dado
  de baja no se elige, pero el borrador que ya lo tenía se sigue editando. Lo que solo impide timbrar va en `avisos`, no como
  error. Otro precio que el del catálogo exige `CambiarPrecios`. El público en general va en la factura global.
- Factura global (RF-FAC-14 y 15): es una `Factura` más, sin `ClienteId` y con `Global` (periodo) y `VentaDeGlobal` en vez de partidas de
  productos; se emite, timbra, imprime y descarta igual. La venta se captura con su total **con IVA**, que solo parte
  `ICalculadoraDeImpuestos.Desglosar`. `facturacion.ventas_apartadas` (índice único por empresa, sucursal y folio) impide que una venta esté en
  dos: la aparta desde el borrador y la suelta al quitarla, eliminar el borrador o descartar la factura. `LeerVentasDeArchivo` lee y revisa
  Excel o CSV sin guardar nada; sus errores van todos en `archivo`, como "Fila N: motivo". Máximo 2,000 ventas.
- Emisión (RF-FAC-02, `EmitirFactura`): en una transacción bloquea la factura, revisa los avisos, toma el folio, genera el XML desde la
  copia guardada (`XmlDelCfdi`), lo sella con `ISelladorConCsd` (`Zurqen.Nucleo.Contratos`; la llave no sale del Núcleo), lo valida con el
  XSD y lo guarda en `facturacion.comprobantes`, donde `zurqen_app` solo inserta y lee. Emitida ya no se edita ni se elimina. Al PAC se le mandan
  esos bytes, nunca un XML generado otra vez.
- Timbrado (RF-FAC-03 a 05 y 11): la API nunca llama al PAC (solo «Probar conexión»); lo hace la tarea `TimbrarPendientes`. Primero
  aparta la factura y confirma, luego llama al PAC sin transacción abierta y después guarda. Quien toca una factura apartada revisa que siga
  siendo su turno. Una respuesta que no se entiende es `SinRespuesta`, nunca un rechazo: así jamás se timbra dos veces. Estados:
  `Borrador`, `PorTimbrar`, `Timbrada`, `Rechazada`, `Vencida` (72 h) y `Descartada`. Solo se corrige, se vuelve a emitir (con su mismo folio) o se
  descarta lo que se sabe que no está timbrado (`puedeCorregirse`). `facturacion.timbres` solo admite `INSERT`/`SELECT`, y un trigger rechaza
  cambiar una factura timbrada.
- PDF y XML (RF-FAC-06, `ArchivosDeFactura`): el PDF se arma solo con el XML timbrado (`CfdiImpreso`) y la copia del logotipo que se guarda al
  emitir, nunca con los datos actuales de la empresa o del cliente. Se guardan después de confirmar el timbre y una falla ahí no lo afecta: el
  XML se descarga siempre de la base y el PDF que falte se genera otra vez.
- Textos del PDF (RF-FAC-13): `TextosDelPdf`, uno por empresa; sin él solo se muestran las observaciones. Lo que lleva el PDF y no el CFDI
  (`ImpresionDelComprobante`) se copia al `Comprobante` al emitir: un dato nuevo del PDF va ahí, nunca leído de la configuración actual.
- PAC (RF-FAC-10): uno por empresa en `facturacion.cuentas_de_pac`; la factura guarda con qué cuenta se emitió y termina con ella aunque la
  empresa cambie de PAC. Otro PAC es otra implementación de `IProveedorTimbrado`, registrada en el módulo. `Zurqen:Pac:Produccion` habilita ese
  ambiente en el servidor (apagado hasta el S6). El PAC simulado solo existe en Development.
- PAC que sella (`IProveedorQueSella`, hoy Facturama): la empresa sube su CSD en el portal del PAC, así que no se le pide en ZURQEN.
  `Comprobante` guarda el CFDI sin sello y la `Solicitud` exacta que se manda; lo que regresa se compara por contenido
  (`ComparacionDeCfdi`). Facturama siempre se busca antes de mandar, y sin poder confirmar no se manda; también agrega ahí
  la serie que falte. Sus pruebas usan
  `FacturamaDeMentira`, nunca la red.
- SW Sapien (`PacSwSapien`): recibe el XML sellado. Hecho sin cuenta, solo ofrece Pruebas hasta comprobarlo («Por comprobar» del plan del
  S3). Solo es `Rechazado` un código conocido del comprobante, y una vencida nunca se da por no timbrada. Sus pruebas usan `SwDeMentira`. Lo
  común de los PAC por HTTP va en `HttpDelPac`.
- Tareas del Worker: `ITareaPorEmpresa`, registrada con `AgregarTareaPorEmpresa<T>(modulo, cada)` (`Zurqen.Nucleo.Contratos`). Corre en cada
  empresa con el módulo activo, bajo RLS, y dos Workers pueden correrla a la vez. Un módulo con trabajo a medias implementa
  `IRevisionAlDesactivar` para que no lo desactiven mientras tanto.
- La fecha del CFDI sale de `IHoraDeExpedicion` (`Zurqen.Fiscal.Contratos`), con el huso de `c_CodigoPostal`; se guarda como
  `timestamp without time zone`.
- Los XSD y XSLT del SAT son copias exactas en `Zurqen.Facturacion/Infraestructura/Cfdi/Sat` (ver su `LEEME.md`): nada se lee del SAT al
  facturar. Un complemento nuevo agrega ahí su plantilla.
- Un texto que va en el CFDI se revisa con `ReglasDeTextoDelCfdi` (sin `|` ni caracteres de control).
- Reglas que usan varios módulos van en `Zurqen.Compartido`: `CorreoElectronico`, `TextoDeBusqueda` (sin mayúsculas ni
  acentos), `ReglasDeCodigoPostal`, `ReglasDeRegimenFiscal` y
  `ReglasDeUsoDeCfdi` (el uso debe admitirse con el régimen, RF-FIS-04).
- Un módulo no tiene llaves foráneas a las tablas de otro, ni siquiera a `nucleo.empresas`.
- Clientes: se dan de baja, nunca se borran, y su RFC queda libre. Los demás módulos los leen por `IConsultaClientes`
  (`Zurqen.Comercial.Contratos`), que también regresa a los dados de baja: revisa `Activo` antes de usarlos en algo nuevo.
  Solo el nombre es obligatorio; `DatosFiscales` va completo o es null (con el domicilio fiscal completo, salvo el público
  en general, que solo lleva el código postal), y sin él no se les factura a su nombre. Las direcciones de entrega o
  servicio (`direcciones_de_cliente`, una predeterminada, se dan de baja) se leen con `ListarDireccionesAsync`; un documento
  que use una guarda su id y una copia de cómo estaba. Las direcciones en México son `Direccion` (`Zurqen.Compartido`).
- Productos y servicios: también se dan de baja, nunca se borran. Se leen por `IConsultaProductos` (`Zurqen.Comercial.Contratos`),
  por lote de ids y con los dados de baja: revisa `Activo`. El precio se cambia aparte
  (`CambiarPrecios`) y el alta exige los dos permisos. Solo objetos de impuesto 01 a 04, y el IVA solo con 02. Cada producto dice qué IVA le
  retiene un cliente persona moral (`RetencionDeIva`), que exige IVA de 16 % o de 8 %.
- Crecimiento ya decidido (variantes, punto de venta, almacenes; `docs/arquitectura-y-sprints.md#crecimiento-del-catálogo-las-ventas-y-los-almacenes`):
  - Las partidas guardan el id del producto y una copia de sus datos, y la factura guarda su documento de origen. No supongas que
    una partida equivale a un solo producto: con variantes llevará un desglose.
  - Solo Facturación crea CFDI; los módulos que venden le mandan sus ventas con un evento de `Zurqen.Facturacion.Contratos`.
  - No agregues a `comercial.productos` existencias, costos, series, lotes ni suministros: serán de los artículos de Almacenes.
- Montos que llegan como texto: `MontoEnTexto` (`Zurqen.Compartido`) los lee y los escribe; con letra, `ImporteConLetra`. Búsquedas de un listado: la entidad
  implementa `IConBusqueda` y el repositorio usa `ConPalabras`.
- Una clave de `ICatalogosSat` puede tener varias filas vigentes (`c_TasaOCuota`): léelas con `ListarVigentesAsync`.
- Listados con `SolicitudDePagina` / `Pagina<T>` (cursor opaco sobre el id); los documentos, con `PaginarDesdeLaMasReciente`.
- Todo movimiento (RF-NUC-05): cada caso de uso que cambia datos llama `IBitacora.Registrar` (`Zurqen.Nucleo.Contratos`) antes de guardar el cambio, con
  `antes`/`despues`; las propiedades con secretos llevan `[Secreto]` y nunca van en tipos anónimos. La tabla
  `nucleo.bitacora` solo admite `INSERT`/`SELECT` y un trigger rechaza cambiarla o borrarla.

## Multiempresa (no romper)

- Toda tabla de negocio lleva `empresa_id`, RLS habilitado **y** `FORCE ROW LEVEL SECURITY`, con la política
  `empresa_id = public.app_empresa_actual()` en `USING` y `WITH CHECK`. Crea las políticas en la misma migración que
  la tabla y otorga permisos a `zurqen_app` (incluido `USAGE` sobre el esquema del módulo).
- Excepción (S1, D4): `nucleo.usuarios` es global (una persona, una contraseña para todas sus empresas) y su RLS no usa
  `empresa_id`: cada quien ve su propia fila (`id = app_usuario_actual()`) y las de quienes tienen membresía en la
  empresa activa. Antes de iniciar sesión, la búsqueda por correo solo pasa por la función `SECURITY DEFINER`
  `nucleo.buscar_usuario_para_inicio_de_sesion(correo)`. No copies este patrón a otras tablas.
- Excepción (S1 · PR 11, RNF-SEG-06): `nucleo.instalacion` es global, de una sola fila, sin `empresa_id` ni RLS: guarda el
  modo de instalación, que no es de ninguna empresa. `zurqen_app` solo tiene `SELECT`, `INSERT` y `UPDATE`. No es un
  patrón para datos de negocio.
- Excepción (S2 · PR 2, D3): los catálogos del SAT (`fiscal.claves_de_catalogo` y `fiscal.importaciones_de_catalogo`) son
  globales, sin `empresa_id` ni RLS. `zurqen_app` solo tiene `SELECT`; los escribe el comando `importar-catalogos` con
  el rol `zurqen_catalogos` (`ConnectionStrings:CatalogosSat`), que puede insertar y actualizar, pero no borrar.
- Excepción (S3, D4): `nucleo.empresas_con_modulo(clave)` es `SECURITY DEFINER` y regresa solo los ids de las empresas que tienen activo un
  módulo, para que el Worker sepa cuáles recorrer. Lo demás lo lee ya con cada empresa activa. No copies este patrón.
- `nucleo.membresias` también deja leer las membresías propias en otras empresas: al listar las de la empresa activa,
  filtra por `empresa_id`.
- `EmpresaRlsInterceptor` fija `app.empresa_id` en cada conexión; sin empresa activa no se ve ninguna fila.
- La API corre con `zurqen_app` (sin `BYPASSRLS`). Nunca uses `postgres` ni `zurqen_owner` en la API ni en las pruebas:
  esos roles ocultarían una fuga de datos.
- Cada tabla nueva necesita una prueba de aislamiento entre dos empresas, como en
  `backend/tests/Zurqen.Nucleo.Tests/AislamientoMultiempresaTests.cs`.
- La empresa activa viene del claim `empresa_id` de la cookie de sesión (`zurqen_sesion`). El encabezado `X-Empresa-Id`
  solo se acepta en Development y con sesión iniciada.

## Sesión y seguridad de la API

- Todo `/api/v1` exige sesión por la política de respaldo; lo público se marca con `AllowAnonymous` explícito.
  Quien tiene contraseña temporal solo puede usar los endpoints con la política `Sesion` (D4 del S1).
- Segundo factor (RF-NUC-02, D6): quien debe tenerlo y no lo ha activado solo puede usar `Sesion` y
  `ActivarSegundoFactor`; la regla se evalúa en cada petición (`ManejadorDelSegundoFactor`), no en la cookie. Con
  segundo factor activo, la contraseña solo abre un inicio pendiente (cookie `zurqen_segundo_factor`, 5 min).
- Funciones (RF-NUC-03, D4): cada empresa define las suyas en `nucleo.funciones` y nace con Ventas, Administración y
  Dirección; puede agregar, renombrar y eliminar otras. Las membresías apuntan a ellas por id (`nucleo.funciones_de_membresia`); nunca compares funciones por
  nombre. La función con plantilla Dirección es la de sistema: una por empresa, conserva los candados y siempre exige
  segundo factor.
- Permisos (RF-NUC-03, D5): cada endpoint declara `.RequerirPermiso(PermisoDelNucleo.X)` (el enum de permisos de su
  módulo, en su `Contratos`; `Permiso` y `RequerirPermiso` en `Zurqen.Compartido`), `AllowAnonymous` o una de las políticas
  `Sesion`/`ActivarSegundoFactor`; `AutorizacionApiTests` falla si alguno no lo declara. Para aceptar cualquiera de
  varios permisos, `.RequerirAlgunPermiso(Permiso.A, Permiso.B)` (política `Permiso:A|B`). La política `Permiso:<nombre>`
  se arma sobre la predeterminada: no combines `RequireAuthorization()` con un objeto `AuthorizationPolicy`, porque
  ASP.NET Core descarta la predeterminada (y con ella la contraseña temporal y el segundo factor). Los permisos de una
  función son los de su plantilla más los ajustes de `nucleo.permisos_de_funcion`, y se leen en cada petición. Un
  permiso nuevo se agrega al enum del módulo y a su manifiesto (`DeclaracionDePermiso`: grupo, nombre y descripción que
  muestra la pantalla, y las plantillas que lo tienen por omisión; Dirección los tiene todos), sin migrar datos (D9 del
  S2). Los nombres son únicos en la plataforma (lo verifican el arranque y `Zurqen.Arquitectura.Tests`) y no se
  renombran: así se guardan. Solo cuentan los permisos de los módulos activos; los ajustes de los demás se conservan.
- Los métodos que cambian estado exigen el encabezado `X-Zurqen` (D8); el cliente del frontend lo agrega solo.
- Modo de instalación (RNF-SEG-06): `Zurqen:Instalacion` (`Dedicada` o `Compartida`) lo lee `ExigirModoDeInstalacion`
  al arrancar y lo registra como `InstalacionConfigurada`; nunca se deduce de la petición. `CandadoDeInstalacion`
  (`IHostedService` del Núcleo) guarda el modo la primera vez y detiene la API y el Worker si después no coincide; los
  comandos de consola no arrancan el host, así que `cambiar-modo-de-instalacion` corre aunque no coincida. Las
  pruebas no cambian el modo de `zurqen_test` (dedicada): los hosts que arrancan en paralelo dejarían de arrancar.
- Comandos de consola del Worker: implementa `IComandoDeConsola` en `Endpoints/Consola/` del módulo y regístralo como
  singleton (`dotnet run --project backend/src/Zurqen.Worker -- <comando> --clave valor`).
- Los módulos registran autorización con `AddAuthorizationCore`; solo la API agrega `AddAuthorization()`.

## Convenciones

- Dinero: `decimal` en C#; `numeric(18,6)` para precios unitarios y `numeric(18,2)` para importes; nunca `double`/`float`.
  En JSON los montos viajan como texto (`"1234.50"`). Solo el servidor calcula totales.
- Impuestos: un único motor, `ICalculadoraDeImpuestos` (`Zurqen.Fiscal.Contratos`), usado por cotización y CFDI. Redondea a centavos
  cada partida y los totales suman lo redondeado: no recalcules ni redondees importes en otro lado. Aplica las retenciones que se le
  piden, y solo a lo que lleva objeto de impuesto 02.
- Retenciones (RF-FIS-03, `docs/diseno.md#retenciones-al-facturar`; el despacho todavía no las valida): qué se retiene lo decide
  `ReglasDeRetencion` (`Zurqen.Compartido`) según emisor, receptor y producto, y Facturación lo aplica con `RetencionesDeFactura`. Solo
  retiene una persona moral. Quien factura puede quitar la de ISR (`RetencionDeIsrQuitada`, en la bitácora), y eso no va en `avisos`,
  porque no impide timbrar. `SinRetencionDeIsr` es la marca del SAT de una persona física en RESICO; se pierde al cambiar de régimen.
- Descuentos (RF-FAC-12): se capturan en porcentaje o en pesos (`DescuentoPorCalcular`), por partida y sobre el total, y solo el motor los
  calcula; el del total lo reparte en centavos entre las partidas. Los impuestos van sobre lo que queda. Dar uno exige `CambiarPrecios`, porque
  baja el precio; sin él se conserva el que la factura ya tenía. `Descuento` incluye lo que le toca del total; `DescuentoPropio` es lo capturado.
- IVA de 8 % (RF-FIS-05, `ReglasDeEstimuloFronterizo`): exige el `EstimuloFronterizo` que indica la empresa, que el código postal de la
  sucursal sea de esa frontera y que la clave de producto lo admita. Los valores de la región salen de `c_CodigoPostal`: 1 norte, 2 sur.
- Antes de sellar, `IReglasDelCfdi` (`Zurqen.Fiscal.Contratos`) revisa vigencias y combinaciones de catálogos en la fecha del CFDI. Sus
  errores y los del motor van en el campo de su partida, "partidas.0.cantidad".
- IDs: `Guid.CreateVersion7()`. Folios: con `IFoliador`, sin huecos ni duplicados.
- Fechas: `timestamptz`/`DateTimeOffset` en UTC; la fecha del CFDI es la hora local del lugar de expedición.
- Base de datos: nombres en snake_case (EFCore.NamingConventions), un esquema, un DbContext y un historial de
  migraciones (`<esquema>.__ef_migraciones`) por módulo; `app_empresa_actual()` vive en `public` y la crea el Núcleo.
  Un CFDI timbrado o una póliza contabilizada nunca se editan ni se borran.
- API: `/api/v1/<modulo>/<recurso>`, errores con ProblemDetails, enums como texto, paginación por cursor.
  Timbrar y registrar pagos exigen el encabezado `Idempotency-Key`.
- Validación y reglas de negocio regresan resultados (400/409/422); las excepciones son para fallas inesperadas.
- Frontend: los tipos de la API se generan desde `/openapi/v1.json`; no escribas tipos de la API a mano.
  Código por módulo en `frontend/src/modulos/<modulo>/`, lo compartido en `frontend/src/compartido/`.
  Consultas con TanStack Query (`ProveedorDeConsultas`); formularios con React Hook Form y `Campo`, con los errores del
  servidor puestos en su campo por `mostrarErrores`: no repitas las validaciones en el cliente. Catálogos cortos del SAT
  con `SelectorDeCatalogo`; los largos (productos, unidades), con `BuscadorDeCatalogo`; clientes y productos de la empresa, con
  `BuscadorConSugerencias`. Para elegir varias opciones ya cargadas, `SelectorMultiple`. Montos a la vista con `enPesos`. Listados
  por cursor con `TablaConCursor`, búsquedas con `useRetrasado` y un módulo con varias pantallas con `PaginaConSecciones`: declara
  sus secciones por grupo, con sus permisos, y el submenú sale de ahí (`conSubrutas` si una sección tiene rutas propias, como
  `/facturacion/facturas/nueva`). Los ajustes de un módulo van en Configuración (como el PAC), no en su submenú. Un módulo se registra
  en `modulos/index.ts` cuando ya tiene algo que usar. Una captura con página propia lleva `SalirSinGuardar`; sus pruebas se montan con
  `RutasEnMemoria`. Un módulo pone cuánto espera atención en el menú con `contador` (`DefinicionDeModulo`). Una consulta que se repite sola
  (`refetchInterval`) lleva un límite: cada petición renueva la sesión, que debe cerrarse a los 60 minutos sin uso (RNF-SEG-04).
- Pruebas: dominio con pruebas unitarias; persistencia y RLS contra PostgreSQL real (sin bases en memoria);
  CFDI validado contra el XSD del SAT y el sandbox del PAC. Frontend con Vitest y Testing Library, junto al
  archivo que prueban (`*.test.ts(x)`).
- Calidad de las pruebas (RNF-MAN-02): CI exige 80 % de cobertura de líneas y ramas y 80 % de mutantes detectados,
  en backend y frontend. Las pruebas verifican comportamiento y los mensajes que ve el usuario, no solo que el código
  corra. Solo se excluye código generado o de arranque, siempre con su razón: migraciones, `*DbContextFactory`,
  `Program.cs`/`main.tsx`, la configuración de EF y los metadatos OpenAPI de los endpoints (`WithSummary`,
  `Produces*`…; la cuidan `migraciones.sh verificar` y el contrato OpenAPI).
  No bajes los umbrales para que pase un PR.
  Textos y listas fijas de C# van en `const` o en propiedades `=>`, no en `static readonly`: Stryker.NET no sabe qué
  pruebas cubren un campo estático y corre toda la suite por cada mutante. Excepción: objetos caros de crear que deben
  reutilizarse, como `JsonSerializerOptions`.
- Secretos: nunca en el repositorio. En desarrollo, `dotnet user-secrets` (Api y Worker comparten el `UserSecretsId`
  `zurqen`); fuera de desarrollo, variables de entorno del servicio. Las llaves de Data Protection van en
  `Zurqen:Llaves:Carpeta` y los archivos de las empresas en `Zurqen:Archivos:Carpeta` (la misma para API y Worker), ambas
  obligatorias fuera de Development. La llave maestra va en archivos de `Zurqen:LlaveMaestra:Carpeta` (`1.llave`, `2.llave`…, solo
  para el usuario del servicio); en desarrollo, en `Zurqen:LlaveMaestra:Valor` con user-secrets. Los hosts no arrancan fuera de Development con
  `postgres` o `zurqen_owner` en la cadena ni sin `Zurqen:Instalacion` (`SeguridadDelHost` en `Zurqen.Compartido`).

## Git

- Trunk-based: ramas cortas `feat/<modulo>-<tema>` o `fix/<tema>`, PR con revisión y CI en verde para entrar a `main`.
- Mensajes de commit en español, en imperativo.

## Definition of Done

Revisado en PR, CI en verde, pruebas de la regla nueva (cobertura y mutación de al menos 80 %), migraciones aplicadas, endpoint en OpenAPI
(con `Produces*`) y tipos del frontend regenerados, probado en el navegador (la V1 es solo web),
RLS y prueba de aislamiento en cada tabla nueva.
