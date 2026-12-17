# S2 · Datos para facturar — plan de trabajo

> Sprint del lunes 28 de diciembre de 2026 al lunes 11 de enero de 2027 (10 días hábiles; el 1 de enero es feriado).
> Se adelantó tres semanas con el ajuste del 16 de diciembre (ver el [S1](s1-acceso-seguro.md#ajuste-del-16-de-diciembre)). Índice: [docs/](../README.md) ·
> Plan general: [Arquitectura y sprints](../arquitectura-y-sprints.md).

## Objetivo

Al cerrar el S2, Dirección puede dejar la empresa lista para facturar desde el navegador: datos fiscales, logotipo,
CSD y e.firma guardados cifrados, series de folios, catálogos del SAT cargados, clientes y productos. Todo lo que el
S3 necesita para timbrar la primera factura queda hecho; nada del S3 se adelanta.

| Historia | Requisitos | Prioridad |
| --- | --- | --- |
| HU-NUC-03 Empresa con CSD y e.firma | RF-NUC-06, RF-NUC-07, RF-NUC-08, RF-NUC-10 | Debe |
| HU-FAC-02 (base) Folios sin huecos | RF-NUC-09 | Debe |
| HU-COM-02 Catálogo con claves SAT | RF-FIS-01, RF-COM-03 | Debe |
| HU-COM-01 Clientes con datos fiscales | RF-COM-01, RF-COM-02 | Debe |

Requisitos no funcionales que el S2 debe cumplir: RNF-SEG-02 (RLS y aislamiento), RNF-SEG-03 (CSD y e.firma cifrados,
nunca al navegador ni a registros), RNF-MAN-01 (almacenamiento y llaves detrás de interfaces, reglas de dependencia en CI).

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

## Decisiones técnicas a cerrar el día 1

| # | Decisión | Propuesta |
| --- | --- | --- |
| D1 | Regla 4: Núcleo y Fiscal no dependen de ningún módulo, pero ambos necesitan las clases base y el RFC | **Cerrada en el S1**: `Zurqen.Compartido` ya existe con las clases base. En el S2 solo se le agrega el objeto de valor `Rfc` |
| D2 | Núcleo debe validar el régimen fiscal y el código postal de la empresa contra los catálogos de Fiscal sin depender de Fiscal | Puerto `ICatalogosSat` en `Zurqen.Compartido`, implementado por Fiscal; el host lo compone. Núcleo y Comercial validan por ese puerto |
| D3 | Los catálogos del SAT son iguales para todas las empresas | Tablas globales en el esquema `fiscal`, **sin** `empresa_id` ni RLS, con `GRANT SELECT` a `zurqen_app` (sin escritura). Se documenta como excepción en `CLAUDE.md` y en Arquitectura |
| D4 | Folios sin huecos: la serie (Núcleo) y el documento (Facturación, Comercial) viven en DbContexts distintos y deben confirmarse en la misma transacción | Una conexión y una transacción por solicitud, compartidas por los DbContexts de los módulos. `IFoliador` en `Zurqen.Nucleo.Contratos` toma el folio con `UPDATE … SET siguiente_folio = siguiente_folio + 1 … RETURNING`, que bloquea la fila hasta el commit; si el documento se revierte, el folio no se consume |
| D5 | Cifrado de CSD y e.firma | Cifrado de sobre: AES-256-GCM con una llave de datos por secreto, envuelta por la llave maestra de `IProveedorLlaves` (`user-secrets` en local, archivo legible solo por el usuario del servicio en el servidor). Cada registro guarda la versión de la llave maestra para poder rotarla |
| D6 | Dónde vive el logotipo | `IAlmacenArchivos` con implementación en disco (ruta configurable fuera del repositorio); solo PNG o JPEG de hasta 1 MB, se verifica el contenido y no solo la extensión. Sin SVG (riesgo de XSS en el PDF y en la interfaz) |
| D7 | Bibliotecas del frontend | TanStack Query para consultas (ya previsto en Arquitectura) y React Hook Form; los errores de campo salen del ProblemDetails del servidor, sin repetir la validación en esquemas a mano |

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
| 1 | lun 28 dic | Planeación con Dirección (45 min). Cerrar D2–D7. Crear el módulo Fiscal (`Modulos/Fiscal/Zurqen.Fiscal`, esquema `fiscal`, `IModulo`), `Rfc` en `Zurqen.Compartido`, pruebas de arquitectura para Fiscal | 1 |
| 2 | mar 29 dic | Importador de catálogos del SAT y consulta con búsqueda | 1 |
| 3 | mié 30 dic | Base del frontend (TanStack Query, tabla con cursor, selector de catálogo, errores de campo). Datos fiscales de la empresa | 2 |
| 4 | jue 31 dic | Logotipo con `IAlmacenArchivos`, pantalla de Configuración › Empresa | 2 |
| 5 | lun 4 ene | `IProveedorLlaves` y lectura de certificados (dominio puro, pruebas con certificados de prueba del SAT) | 3 |
| 6 | mar 5 ene | Guardado de CSD y e.firma, endpoints, bitácora, RLS, pantalla y aviso de vencimiento | 3 |
| 7 | mié 6 ene | `IFoliador` con transacción compartida, prueba de concurrencia, pantalla de series | 4 |
| 8 | jue 7 ene | Módulo Comercial y clientes | 5 |
| 9 | vie 8 ene | Productos y servicios | 6 |
| 10 | lun 11 ene | Prueba de punta a punta en el navegador; colchón; revisión con demo y retrospectiva | — |

## Detalle por PR

### PR 1 · `feat/fiscal-catalogos` — RF-FIS-01

- Catálogos del Anexo 20 que usa la V1: `c_RegimenFiscal` (con columnas persona física/moral), `c_UsoCFDI` (con los
  regímenes de receptor permitidos, que el S3 usa para RF-FIS-04), `c_ClaveProdServ`, `c_ClaveUnidad`, `c_CodigoPostal`
  (con estado y huso horario, para la fecha local del CFDI en el S3), `c_FormaPago`, `c_MetodoPago`, `c_Moneda`,
  `c_Impuesto`, `c_TipoFactor`, `c_TasaOCuota`, `c_ObjetoImp`, `c_TipoDeComprobante`, `c_Exportacion`, `c_TipoRelacion`.
- Cada fila con `vigente_desde` / `vigente_hasta`; cada importación registra versión y fecha de publicación del SAT.
- Importación idempotente desde el `catCFDI.xls` oficial con un comando del Worker
  (`dotnet run --project backend/src/Zurqen.Worker -- importar-catalogos <archivo>`); la lógica vive en Fiscal.
- `GET /api/v1/fiscal/catalogos/{catalogo}?buscar=&vigentesAl=` paginado; búsqueda por clave o descripción con índice
  `pg_trgm` en `c_ClaveProdServ` (≈52 mil filas) y `c_CodigoPostal` (≈95 mil).
- Implementación de `ICatalogosSat` (D2).
- Pruebas: parser con un extracto del archivo del SAT, reimportación sin duplicar, vigencia, búsqueda, y que
  `zurqen_app` no pueda escribir en `fiscal`.

### PR 2 · `feat/nucleo-empresa` — RF-NUC-06, RF-NUC-10

- `Rfc` como objeto de valor: 12 caracteres (moral) o 13 (física), letras con Ñ y &, fecha válida, homoclave;
  reconoce los genéricos `XAXX010101000` y `XEXX010101000`. Pruebas con casos válidos e inválidos.
- `Empresa.ActualizarDatosFiscales` regresa `Resultado`: régimen fiscal vigente y compatible con el tipo de persona del RFC,
  código postal existente en `c_CodigoPostal`, nombre tal como en la constancia (sin "S.A. de C.V." para CFDI 4.0: se avisa en la interfaz).
- `GET/PUT /api/v1/nucleo/empresa`, `PUT/GET /api/v1/nucleo/empresa/logotipo` (escribir exige `ConfigurarEmpresa`).
- Frontend: base compartida (D7) y Configuración › Empresa con vista previa del logotipo.
- El ajuste "El número de empleado es obligatorio" (RF-NUC-11, S1 · PR 10) se mueve de Configuración › Usuarios a
  Configuración › Empresa.
- Pruebas: dominio, manejadores con dobles, endpoint de logotipo (tipo y tamaño), almacén en disco con carpeta temporal.

### PR 3 · `feat/nucleo-certificados` — RF-NUC-07, RF-NUC-08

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

### PR 4 · `feat/nucleo-folios` — RF-NUC-09

- Conexión y transacción por solicitud compartidas entre DbContexts (D4); `IUnidadDeTrabajo` las confirma o revierte juntas.
- `IFoliador.TomarSiguienteAsync(serieId)` en `Zurqen.Nucleo.Contratos`; error 409 si la serie está inactiva.
- Series: editar prefijo solo si aún no se ha tomado un folio, desactivar, una serie predeterminada por tipo de documento.
- Pruebas contra PostgreSQL real: 50 tomas concurrentes dan folios 1–50 sin huecos ni duplicados; una transacción
  revertida no consume folio.
- Frontend: Configuración › Series.

### PR 5 · `feat/comercial-clientes` — RF-COM-01, RF-COM-02

- Módulo Comercial (`Zurqen.Comercial` y `Zurqen.Comercial.Contratos`, esquema `comercial`) y sus reglas de arquitectura.
- `Cliente`: RFC, nombre fiscal, régimen fiscal, código postal, uso de CFDI por defecto, correo y teléfono opcionales,
  borrado lógico. Tipo de persona derivado del RFC. Público en general (`XAXX010101000`) con régimen 616 y uso S01.
- RFC único por empresa entre los clientes activos: índice único parcial y 409 con mensaje claro.
- `IConsultaClientes` en Contratos (la usan Facturación en el S3 y cotizaciones en el S4).
- `/api/v1/comercial/clientes`: alta, edición, baja lógica, listado por cursor con búsqueda por RFC o nombre.
- Prueba de aislamiento de `clientes` y prueba de que dos empresas sí pueden tener el mismo RFC de cliente.
- Frontend: Comercial › Clientes (lista con búsqueda y formulario).

### PR 6 · `feat/comercial-productos` — RF-COM-03

- `Producto`: descripción, número de identificación opcional, clave de producto o servicio y clave de unidad vigentes,
  precio unitario en pesos antes de IVA (`numeric(18,6)`, texto en JSON), objeto de impuesto e impuestos por defecto
  (traslado de IVA a tasa 16 %, 8 %, 0 % o exento, validados contra `c_TasaOCuota`).
- Las retenciones quedan modeladas pero sin reglas hasta que el despacho las confirme (pregunta abierta, S3).
- `IConsultaProductos` en Contratos; `/api/v1/comercial/productos` con el mismo patrón que clientes.
- Prueba de aislamiento de `productos`.
- Frontend: Comercial › Productos y servicios, con selector de clave SAT con búsqueda y montos en formato es-MX.

## Lista de verificación de cada PR

- [ ] Requisitos citados en el PR y en los nombres o comentarios de las pruebas.
- [ ] Pruebas de dominio y de integración; RLS, `FORCE`, permisos a `zurqen_app` y prueba de aislamiento en cada tabla nueva.
- [ ] Migración aplicada a la base local y a `zurqen_test`.
- [ ] Endpoints con `Produces*` en OpenAPI y tipos del frontend regenerados (`pnpm --dir frontend api:tipos`).
- [ ] Probado en el navegador con un usuario de cada función que aplique.
- [ ] Textos y errores en español de México; ningún secreto en el repositorio.
- [ ] `docs/` actualizado si cambió una decisión (D2–D7 al menos una vez).

## Demo del lunes 11 de enero

1. Dirección captura los datos fiscales; un RFC mal formado y un régimen de persona moral para un RFC de persona física se rechazan.
2. Sube el logotipo y lo ve en Configuración.
3. Sube el CSD de prueba: se rechazan la contraseña incorrecta, un RFC de otra empresa y una e.firma subida como CSD;
   el CSD correcto muestra número y vigencia, y aparece en la bitácora.
4. Sube la e.firma de prueba.
5. Crea las series de factura, pago y cotización; se muestra la prueba de concurrencia de folios en CI.
6. Ventas da de alta un cliente; el mismo RFC otra vez se rechaza.
7. Da de alta un producto buscando su clave SAT y su unidad.
8. Un usuario de Ventas no puede ver ni cambiar el CSD.

## Riesgos del sprint y qué se recorta

| Riesgo | Mitigación |
| --- | --- |
| El S1 deja pendientes (sobre todo `Zurqen.Compartido` o la autorización) | Se resuelven el día 1 y se recorta en el orden de abajo |
| Formatos de llave del SAT que .NET no descifra | Probar el día 5 con los certificados de prueba del SAT y uno real en el servidor; si falla, BouncyCastle detrás de la misma interfaz |
| El archivo de catálogos del SAT cambia de formato | El importador valida encabezados y falla con un mensaje claro; los catálogos se revisan cada mes |
| Transacción compartida entre DbContexts más compleja de lo previsto | Es base del S3 y del S4: no se recorta; si consume el día 7, se recorta lo de abajo |

Si falta tiempo, se recorta en este orden, porque el S3 no lo necesita: (1) edición de series en la interfaz (se crean por API),
(2) búsqueda difusa de catálogos (queda búsqueda por prefijo), (3) aviso visual de vencimiento en el inicio (queda en Configuración),
(4) importación de clientes por CSV si se aprobó. No se recorta nada que el S3 necesite: catálogos, datos fiscales, CSD, folios,
logotipo, clientes y productos.

## Lo que el S2 deja listo para el S3

- `ICatalogosSat`, `IFoliador`, `IConsultaClientes` e `IConsultaProductos` en sus Contratos.
- CSD descifrable dentro del servidor para sellar (el sellado en sí es RF-FAC-02, S3).
- Usos de CFDI con sus regímenes permitidos y códigos postales con huso horario, ya importados.
- Pendiente fuera del sprint: elegir el PAC y contratar su sandbox antes del 25 de enero, cuando empieza el S3. El
  colchón del 12 al 22 de enero sirve para probar ese sandbox antes de escribir el timbrado.
