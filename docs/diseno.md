# ZURQEN — Documento de diseño

> Parte del documento de diseño del 15 de diciembre de 2026 y se actualiza con cada PR que cambia un requisito o una
> decisión. Índice: [docs/](README.md).

15 de diciembre de 2026 · Alexis Barron Luna

## Resumen y alcance

ZURQEN es una plataforma de gestión para pequeñas y medianas empresas mexicanas de distintos ramos, armada con
módulos que cada empresa activa según su negocio: facturación, impuestos y contabilidad primero, y después punto de
venta, pedidos, almacenes, recursos humanos y los que vaya pidiendo el mercado. Una empresa puede tener varias
sucursales. Primero la usará la propia empresa (persona física en RESICO, negocio mixto de productos y servicios, de 1 a
3 usuarios) y después se venderá como SaaS; por eso los datos se aíslan por empresa desde el primer día.

**V1 · facturar y controlar impuestos** (marzo de 2027, navegador web, servidor propio)

- Cotización simple en PDF con logotipo, que se convierte en factura sin recapturar.
- Facturas de contado (PUE) y a crédito (PPD) con descuentos, retenciones y complemento de pagos, factura global y cancelación con
  motivo del SAT, todo en pesos.
- Descarga automática del SAT de las facturas de proveedores.
- Estimado mensual de ISR (RESICO) e IVA, recordatorios de fechas límite, registro de impuestos pagados y alertas de huecos.

**V2 · contabilidad y reportes** (junio de 2027): contabilidad formal completa (catálogo, pólizas, balanza, estados financieros, XML del SAT) y reportes de cómo va el negocio: ingresos contra gastos, cuentas por cobrar y por pagar, flujo de efectivo.

**Desde la V1, como base de la plataforma** (decisión del 17 de diciembre de 2026): módulos que cada empresa activa o
desactiva, y sucursales con su propio código postal de expedición y sus series de folios. Ver
[Módulos activables y sucursales](#módulos-activables-y-sucursales).

**Después de la V2**: anticipos, facturas recurrentes, notas de crédito, apps de escritorio y móviles,
migración a la nube y venta como SaaS. **Módulos futuros** (sin versión ni orden decididos): punto de venta, pedidos,
almacenes e inventarios, compras, recursos humanos y nómina, Carta Porte y CRM de oportunidades. Cada uno se diseña
cuando entre al plan; lo que la V1 deja listo es la forma de agregarlos sin tocar los demás. Ya está decidido cómo se
resolverán las variantes, la facturación del punto de venta y los suministros: ver
[Crecimiento del catálogo, las ventas y los almacenes](arquitectura-y-sprints.md#crecimiento-del-catálogo-las-ventas-y-los-almacenes).

## Plataformas y stack tecnológico

Decisión: backend en **.NET 10 (ASP.NET Core) con PostgreSQL**, y una sola interfaz web. La V1 se usa solo desde el navegador; después de la V2 la misma interfaz se empaqueta con **Tauri 2** para Windows, Linux, macOS, Android e iOS. Así la lógica contable y fiscal vive en el ecosistema más maduro para CFDI en México, y un solo empaquetador cubrirá las cinco plataformas nativas.

El punto que decide es Linux: .NET MAUI no lo soporta, así que una solución 100% .NET necesita un segundo empaquetador solo para Linux. Tauri 2 cubre los cinco sistemas con el mismo proyecto.

| Criterio | A. .NET backend + Tauri 2 (recomendada) | B. Todo .NET (Blazor + MAUI) | C. Todo Rust (Axum + Tauri 2) |
| --- | --- | --- | --- |
| Web | SPA servida por el backend | Blazor WebAssembly | SPA o Leptos (WASM) |
| Windows / macOS | Tauri 2 | MAUI Blazor Hybrid | Tauri 2 |
| Linux | Tauri 2 | Requiere Photino.Blazor aparte | Tauri 2 |
| Android / iOS | Tauri 2 | MAUI Blazor Hybrid | Tauri 2 |
| Lenguajes | C# + TypeScript (+ Rust mínimo en el shell) | Solo C# | Rust (+ TypeScript si la UI es SPA) |
| Contabilidad y CFDI | `decimal` nativo, EF Core, muchos SDK de PAC en C# | Igual que A | Menos librerías CFDI; más código propio |
| Tamaño del instalador | Pequeño (usa el WebView del sistema) | Mediano a grande | Pequeño |
| Riesgo principal | Dos lenguajes en el equipo | Dos empaquetadores de escritorio; madurez de MAUI | Curva de Rust y ecosistema fiscal más chico |

**Componentes**

- API: ASP.NET Core 10 con Minimal APIs, versión `/api/v1`.
- Datos: PostgreSQL 17 o posterior con EF Core; montos en `numeric` y nunca en punto flotante.
- Interfaz: React + TypeScript + Vite, adaptable a pantallas chicas.
- Tareas en segundo plano: un worker de .NET (timbrado con reintentos, descarga del SAT, recordatorios).
- Archivos: disco cifrado del servidor en la V1, almacenamiento S3 compatible al pasar a la nube.
- Autenticación: ASP.NET Core Identity con segundo factor (propuesta técnica; un proveedor OIDC aparte se evalúa al vender como SaaS).
- Nativo (después de la V2): Tauri 2 para instaladores de escritorio y apps móviles.

## Arquitectura

ZURQEN es un monolito modular: una sola API con módulos separados por dominio, que pueden convertirse en servicios independientes si el volumen lo exige, sin pagar hoy la complejidad de microservicios.

```mermaid
flowchart LR
    subgraph clientes [Clientes]
        web["Navegador web<br/>V1"]
        nativas["Apps Tauri 2<br/>después de la V2"]
    end
    subgraph servidor [Servidor propio]
        api["API ASP.NET Core 10<br/>monolito modular"]
        worker["Worker .NET<br/>timbrado, descarga SAT,<br/>recordatorios"]
        db[("PostgreSQL 17<br/>RLS por empresa")]
        archivos[("Archivos cifrados")]
    end
    pac["PAC"]
    sat["SAT"]
    web --> api
    nativas -.-> api
    api --> db
    api --> archivos
    worker --> db
    worker --> pac
    worker --> sat
```

*Una interfaz y una API: web en la V1, apps nativas después.*

La interfaz habla con la API; solo el worker habla con el PAC y con el SAT, así una falla del timbrado o de la descarga nunca bloquea la pantalla del usuario.

- **Flujo entre módulos**: cotización → CFDI de ingreso → timbrado → cobro (complemento) → estimado de impuestos del mes; en la V2 cada paso genera también su póliza. Los módulos se avisan con eventos (por ejemplo `CfdiTimbrado`), no con llamadas directas.
- **Capas por módulo**: dominio (reglas e invariantes, sin dependencias), aplicación (casos de uso), infraestructura (EF Core, PAC, SAT) y endpoints.
- **Clientes**: navegador web en la V1; las apps nativas usarán la misma interfaz y Tauri solo añadirá lo nativo (impresión, archivos, notificaciones).

## Módulos activables y sucursales

ZURQEN crece como Odoo: por módulos que cada empresa activa. A diferencia de Odoo, que crea las tablas de un módulo al
instalarlo en cada base, aquí todas las empresas comparten una base con RLS, así que **activar un módulo es un dato,
no un cambio de esquema**: el código y las tablas de todos los módulos están siempre instalados y migrados, y cada
empresa guarda cuáles tiene activos. Así una migración nunca depende de qué activó cada empresa.

**Módulos**

- Cada módulo declara un manifiesto: clave, nombre, descripción, de qué módulos depende, sus permisos y lo que aporta
  a las plantillas de funciones (Ventas, Administración, Dirección).
- Núcleo y Fiscal son la base: siempre activos, no se pueden desactivar. Los demás nacen desactivados en cada empresa
  nueva y los activa quien tiene el permiso "Administrar módulos" (candado de Dirección).
- Activar un módulo exige que sus dependencias estén activas (Facturación necesita Comercial; Impuestos necesita
  Facturación). Desactivarlo se niega mientras otro módulo activo dependa de él.
- Con el módulo desactivado, sus pantallas desaparecen del menú, sus permisos no se muestran ni aplican, la API
  rechaza sus rutas con 403 y sus tareas y consumidores de eventos ignoran a esa empresa.
- **Desactivar nunca borra datos**: los CFDI y demás documentos se conservan (5 años como mínimo) y vuelven a verse
  al reactivar el módulo.
- Al activarse, el módulo prepara sus datos iniciales de esa empresa (por ejemplo, Impuestos su calendario de
  obligaciones y Contabilidad su catálogo de cuentas base) con el evento `ModuloActivado`.
- Cada cambio de activación queda en la bitácora (RF-NUC-05).
- Sin módulos de terceros ni carga de código en tiempo de ejecución: todos los módulos se compilan con la plataforma.
- En el SaaS (instalación compartida) se cobra por paquetes: cada paquete incluye cierta cantidad de módulos y el
  cliente puede agregar más con un costo por módulo. Una empresa solo activa los módulos que tiene contratados. En una
  instalación dedicada, como la V1, no hay paquetes: todos los módulos están disponibles.

**Sucursales**

- Cada empresa nace con la sucursal "Matriz" y puede registrar más. La empresa sigue siendo el límite de aislamiento
  (RLS); la sucursal es un dato operativo dentro de ella.
- La sucursal tiene nombre, clave y dirección completa, y su código postal es el de expedición: el lugar de expedición del CFDI y su hora local salen
  de la sucursal, no del domicilio fiscal de la empresa.
- Las series de folios son de una sucursal. Después, los almacenes, las cajas del punto de venta y los empleados de
  RRHH también colgarán de una sucursal.
- Limitar a una persona a ciertas sucursales queda para cuando llegue el primer módulo que opere por sucursal (punto de
  venta o almacenes). Al limitar a una persona se elige el modo: solo no opera en las demás sucursales (las sigue
  viendo) o tampoco las ve.

## Clientes, catálogo y cotización

El negocio pidió una cotización simple: un PDF con logotipo para entregar al cliente y que después se convierta en factura. No lleva autorizaciones, envío por correo, versiones ni seguimiento de oportunidades.

- **Clientes**: empresas, personas físicas, prospectos y público en general. Solo el nombre es obligatorio; los datos fiscales (RFC, nombre fiscal exacto, régimen fiscal, uso de CFDI por defecto y domicilio fiscal completo, con el estado tomado del código postal) van completos o se agregan después, y hacen falta para facturar a su nombre. Del público en general basta el código postal.
- **Direcciones de entrega o servicio**: cada cliente puede tener varias, aparte de su domicilio fiscal, con una predeterminada. Las usarán las cotizaciones y, después de la V2, Pedidos; cada documento guarda el id de la dirección y una copia de cómo estaba al usarla, para que cambiarla o darla de baja no altere lo ya emitido.
- **Catálogo**: productos y servicios por proyecto, con clave SAT de producto o servicio, clave de unidad, precio en pesos e impuestos por defecto.
- **Cotización**: partidas del catálogo con cantidad, precio e impuestos calculados con el mismo motor que la factura, para que el total coincida al centavo; PDF con logotipo.
- **Conversión a factura**: copia cliente, partidas e impuestos y guarda la referencia a la cotización de origen.

Después de aceptada, una cotización puede cobrarse completa, con anticipo, en parcialidades o de forma recurrente según el producto o servicio. La V1 cubre contado y crédito con parcialidades; anticipos y recurrentes quedan para después de la V2.

## Facturación CFDI 4.0

ZURQEN genera el XML del CFDI 4.0, lo sella con el CSD de la empresa y lo timbra a través de un PAC autorizado por el SAT; el XML timbrado es el documento legal y el PDF solo su representación impresa.

**Comprobantes de la V1** (todos en pesos mexicanos)

| Tipo | Uso | Notas |
| --- | --- | --- |
| Ingreso (I) | Venta de productos o servicios | PUE (contado) o PPD (crédito con parcialidades) |
| Ingreso (I), factura global | Ventas a público en general de un periodo | Se capturan a mano o se importan de un archivo; por sucursal |
| Pago (P) | Complemento de recepción de pagos 2.0 | Obligatorio por cada cobro de una factura PPD; controla parcialidad y saldo insoluto |

El egreso (notas de crédito) queda para después de la V2: el negocio casi nunca corrige facturas, y cuando lo hace cancela y vuelve a emitir.

**Factura global** (RF-FAC-14 y 15)

- Una por sucursal y periodo: diaria, semanal, quincenal o mensual, con su mes y año. Siempre de contado (PUE).
- Cada venta es un concepto, con el folio de su ticket o nota. Se captura el total que pagó el cliente, con el IVA incluido, y ZURQEN separa
  la base y el impuesto. Un ticket con productos de distinto IVA se captura una vez por cada IVA, con el mismo folio.
- Una venta está en una sola factura global vigente de su sucursal, contando los borradores. Se libera al quitarla, al eliminar el borrador
  o al descartar la factura.
- El archivo puede ser Excel (.xlsx o .xls) o CSV, con las columnas Folio, Total e IVA (16, 8, 0 o Exento), en cualquier orden, de hasta
  2 MB. Si una fila está mal no se agrega ninguna, y se dicen todas las filas con error (hasta 50).
- Hasta 2,000 ventas por factura. La periodicidad bimestral no está.

**Flujo de emisión**

1. Validar datos del receptor (RFC, nombre, régimen y código postal) contra lo capturado; el SAT rechaza si no coinciden con su padrón.
2. Calcular importes con las reglas de redondeo del Anexo 20 y armar el XML con catálogos SAT vigentes.
3. Generar la cadena original y el sello con el CSD (.cer/.key) de la empresa.
4. Enviar al PAC para timbrado; guardar UUID, sello del SAT y fecha de certificación.
5. Generar el PDF y dejar XML y PDF listos para descargar y entregar al cliente.

**Cancelación** (V1): con motivo del SAT (01 con el UUID que la sustituye, 02, 03 o 04) y seguimiento del estatus mientras el receptor acepta o rechaza cuando aplica; el estimado de impuestos del mes se recalcula al confirmarse.

**Integración con el PAC**: una interfaz `IProveedorTimbrado` con implementaciones intercambiables (SW Sapien y Facturama), que cada empresa elige y configura en pantalla, un ambiente de pruebas por PAC y reintentos automáticos ante fallas de red sin duplicar timbres.

**Facturas recibidas** (V1): el worker descarga periódicamente del SAT, con la e.firma guardada cifrada, los CFDI que los proveedores emitieron a la empresa, sin duplicar UUID, y los registra como gastos con su IVA.

**Catálogos SAT**: forma y método de pago, uso de CFDI, régimen fiscal, claves de producto y unidad, moneda, impuestos y tasas; se actualizan desde las publicaciones del SAT con versión y fecha de vigencia.

## Impuestos

Es lo más urgente para el negocio junto con facturar: saber cuánto se va a pagar, no pasar una fecha límite y tener registro de lo pagado. ZURQEN no presenta declaraciones; da estimados informativos para planear el pago.

- **Estimado mensual**: ISR de RESICO persona física sobre lo efectivamente cobrado en el mes, e IVA cobrado menos IVA acreditable de gastos pagados. Cada estimado muestra los CFDI y cobros que lo componen.
- **Calendario y recordatorios**: obligaciones con su fecha límite por periodo, precargadas con las que confirme el despacho; aviso dentro de ZURQEN unos días antes.
- **Registro de pagos**: obligación, periodo, monto, fecha y comprobante en PDF; la obligación queda cumplida.
- **Alertas de huecos**: facturas a crédito sin cobrar después de un plazo, cobros sin complemento de pago y, si se confirma que existen, gastos sin factura.

### Retenciones al facturar

Investigadas el 25 de diciembre de 2026 en los textos oficiales. **Falta que el despacho las valide.** Solo retiene el cliente que es
persona moral; con una persona física no se propone ninguna.

**ISR.** Una persona física en RESICO (626) lleva retención de 1.25 % sobre el pago sin IVA, en productos, servicios y renta de bienes
([Ley del ISR](https://www.diputados.gob.mx/LeyesBiblio/pdf/LISR.pdf), artículo 113-J). Vender mercancía también cuenta: el artículo habla de
actividades empresariales, que incluyen las comerciales ([Código Fiscal](https://www.diputados.gob.mx/LeyesBiblio/pdf/CFF.pdf), artículo 16).
Excepción: si el SAT tiene a la persona marcada como no obligada a que le retengan ISR, el CFDI no debe llevar esa retención
([Anexo 29](https://www.sat.gob.mx/minisitio/NormatividadRMFyRGCE/documentos2026/rmf/anexos/Anexo_29_RMF2026-09012026.pdf), nodo «Retenciones»).
ZURQEN no puede consultar esa marca, así que la indica la empresa.

**IVA.** Depende de lo que se vende, no del régimen. Por eso se indica en cada producto o servicio.

| Operación de una persona física | Retención de IVA |
| --- | --- |
| Venta de productos | Ninguna |
| Servicio de carácter empresarial | Ninguna |
| Servicio personal (honorarios), comisión o renta de bienes | Dos terceras partes del IVA |
| Autotransporte terrestre de bienes (también si lo presta una persona moral) | 4 % del valor del servicio |
| Desperdicios | Sí hay retención; falta confirmar cuánto |

Fundamento: [Ley del IVA](https://www.diputados.gob.mx/LeyesBiblio/pdf/LIVA.pdf), artículos 1o.-A y 14; su
[Reglamento](https://www.diputados.gob.mx/LeyesBiblio/regley/Reg_LIVA_250914.pdf), artículo 3; y el criterio 3/IVA/N del
[Anexo 7](https://www.sat.gob.mx/minisitio/NormatividadRMFyRGCE/documentos2026/rmf/anexos/Anexo_7_RMF2026-09012026.pdf).

Ejemplo para validar, con $10,000.00 a una persona moral e IVA de 16 %:

| | Producto o servicio empresarial | Servicio personal |
| --- | --- | --- |
| IVA trasladado | $1,600.00 | $1,600.00 |
| ISR retenido | $125.00 | $125.00 |
| IVA retenido | $0.00 | $1,066.67 |
| Total | $11,475.00 | $10,408.33 |

**En la factura.** Se ven antes de timbrar. Quitar la de ISR muestra un aviso, queda en la bitácora y no impide timbrar; al elegir
otro cliente se vuelve a proponer. Si después de guardar cambia el tipo de retención del producto o la marca de la empresa, hay que
guardar otra vez la factura antes de timbrarla. Lo que no lleva objeto de impuesto 02 va sin retenciones, porque el CFDI no admite ahí
el desglose: que el despacho confirme qué hacer si a una persona moral se le vende algo así.

Falta comprobar con el PAC la tasa de seis decimales con la que se escriben las dos terceras partes, e investigar las retenciones de
quien factura en otros regímenes, que hacen falta para el SaaS.

## Contabilidad (V2)

La contabilidad es de partida doble y se alimenta sola: cada factura, cancelación, cobro y gasto genera su póliza a partir de reglas configurables, y solo los ajustes se capturan a mano. Hoy la lleva un despacho externo; cómo trabajará con ZURQEN se define antes del S7.

**Catálogo de cuentas**

- Estructura jerárquica (mayor, subcuenta, auxiliar) con naturaleza deudora o acreedora.
- Cada cuenta lleva su código agrupador del SAT (Anexo 24), requisito para la contabilidad electrónica.
- Catálogo base precargado para empresas de servicios y comercio; editable por empresa.

**Pólizas**

- Tipos: ingreso, egreso y diario, con folio por tipo y por mes.
- Cada movimiento puede ligar el UUID del CFDI que lo respalda, como pide el SAT.
- Las pólizas automáticas usan reglas (plantillas de asiento) por tipo de documento: venta de contado, venta a crédito, cobro, nota de crédito, gasto con IVA acreditable.
- Una póliza contabilizada no se edita: se corrige con otra póliza de ajuste o de reversa.

**IVA en flujo de efectivo**: el IVA de una venta a crédito va a IVA trasladado no cobrado y pasa a IVA trasladado cobrado cuando entra el pago (complemento de pagos); lo mismo para el acreditable en compras.

**Cierres**: cierre mensual que bloquea el periodo y cierre anual que traspasa resultados al capital.

**Reportes de la V2**

- Balanza de comprobación, auxiliares de cuentas y libro diario.
- Estado de resultados y balance general.
- Antigüedad de saldos de clientes y proveedores.
- Contabilidad electrónica en XML: catálogo de cuentas, balanza mensual y pólizas del periodo o auxiliares cuando el SAT los requiera.
- De cómo va el negocio: ingresos contra gastos por mes con la utilidad, cuentas por cobrar y por pagar, y flujo de efectivo.

## Modelo de datos

Toda tabla de negocio lleva `empresa_id`, llaves UUID v7, campos de auditoría (creado/modificado por y cuándo) y borrado lógico; los documentos fiscales timbrados nunca se borran.

| Entidad | Módulo | Campos clave |
| --- | --- | --- |
| Empresa | Núcleo | RFC, nombre, régimen fiscal, domicilio fiscal, logotipo, CSD y e.firma cifrados, PAC configurado |
| Usuario, Función | Núcleo | Nombre, apellido paterno, apellido materno (opcional), correo y nombre de usuario (al menos uno de los dos; el nombre de usuario solo en instalación dedicada), con una o varias de las funciones que define cada empresa; toda empresa nace con Ventas, Administración y Dirección |
| Sucursal | Núcleo | Clave, nombre, código postal de expedición, activa; toda empresa nace con "Matriz" |
| Módulo de la empresa | Núcleo | Clave del módulo, activo, cuándo y quién lo activó o desactivó |
| Serie | Núcleo | Sucursal, tipo de documento, prefijo, siguiente folio, activa, predeterminada |
| Membresía | Núcleo | Usuario, empresa, activa, funciones y número de empleado (único en la empresa): une a una persona (global) con cada empresa en la que trabaja |
| Instalación | Núcleo | Modo (dedicada o compartida) con que se instaló el servidor; una sola fila global, sin `empresa_id` |
| Bitácora | Núcleo | Usuario, origen (web o consola del Worker), acción, entidad, antes/después sin secretos, IP, fecha; solo se agrega, nunca se edita |
| Catálogo SAT | Fiscal | Nombre, clave, descripción, vigencia desde/hasta |
| Cliente | Comercial | Nombre, correo, teléfono; datos fiscales opcionales: RFC, nombre fiscal, régimen, uso de CFDI, domicilio fiscal (calle, números, colonia, CP, municipio, estado) |
| Dirección de cliente | Comercial | Cliente, nombre, dirección (como la fiscal), referencias, quién recibe y su teléfono, para entregas o servicios, activa; el cliente apunta a su predeterminada |
| Producto / Servicio | Comercial | Clave SAT, clave de unidad, precio, objeto de impuesto, impuestos por defecto |
| Cotización + Partida | Comercial | Folio, cliente, fecha, totales; cantidad, precio e impuestos por partida |
| CFDI + Concepto + Impuesto | Facturación | Tipo, serie/folio, UUID, estatus SAT, forma y método de pago, XML, PDF, cotización de origen |
| Venta de la factura global | Facturación | Factura, folio del ticket, total con IVA, IVA; el folio no se repite entre las facturas globales vigentes de una sucursal |
| Pago + Documento pagado | Facturación | Fecha, monto, forma de pago, parcialidad, saldo anterior e insoluto |
| CFDI recibido | Facturación | UUID, emisor, fecha, total, IVA, XML, fecha de pago |
| Obligación fiscal | Impuestos | Tipo, periodo, fecha límite, estado (pendiente, pagada) |
| Pago de impuesto | Impuestos | Obligación, monto, fecha, comprobante PDF |
| Estimado mensual | Impuestos | Periodo, ISR, IVA, fecha de cálculo, documentos que lo componen |
| Cuenta contable (V2) | Contabilidad | Código, nombre, nivel, padre, naturaleza, código agrupador SAT |
| Póliza + Movimiento (V2) | Contabilidad | Tipo, folio, fecha, periodo; cuenta, cargo, abono, UUID de respaldo |

Los montos se guardan con 6 decimales en precios unitarios y 2 en importes ya redondeados, igual que en el XML, para evitar diferencias de centavos entre cotización, factura y póliza.

## Multiempresa, seguridad y cumplimiento

ZURQEN usa una sola base de datos con aislamiento por fila: cada registro lleva `empresa_id` y PostgreSQL Row-Level Security impide leer datos de otra empresa aunque el código tenga un error. Con una empresa hoy, agregar la segunda es solo dar de alta otro registro.

**Multiempresa**

- La cookie de sesión indica la empresa activa (claim `empresa_id`); el backend fija `app.empresa_id` en cada conexión y
  las políticas RLS filtran todo. Sin empresa activa no se ve ninguna fila.
- Al venderse como SaaS, un usuario podrá tener acceso a varias empresas y cambiar entre ellas sin volver a iniciar sesión.

**Seguridad**

- Funciones: cada empresa define las suyas y nace con Ventas, Administración y Dirección; una persona puede tener
  varias. Cada endpoint exige un permiso por acción (timbrar, cancelar, configurar CSD); los de cada función parten de
  una plantilla y Dirección los ajusta, salvo los candados que le impiden quedarse fuera (RF-NUC-03). Cada módulo
  declara sus permisos, y solo cuentan los de los módulos activos en la empresa (RF-NUC-13).
- Modo de instalación (RNF-SEG-06): dedicada, como la V1 (un solo dueño), o compartida al venderse como SaaS. Lo fija la
  configuración del servidor y no la petición; la base guarda el modo con que se instaló y el servidor no arranca si la
  configuración dice otro. En una dedicada también se entra con nombre de usuario, porque no hay clientes ajenos con
  quienes choquen los nombres (RF-NUC-12).
- Segundo factor de autenticación (TOTP con códigos de recuperación), obligatorio para Dirección porque ZURQEN se usará
  desde internet; Dirección decide si las demás funciones también lo exigen (RF-NUC-02).
- El CSD y la e.firma, con sus contraseñas, se guardan cifrados con una llave maestra protegida en el servidor (gestor de secretos al pasar a la nube); nunca viajan al navegador.
- Servidor propio expuesto solo por HTTPS; la base de datos no acepta conexiones de fuera; respaldos diarios fuera del servidor con prueba de restauración mensual.
- Bitácora inmutable de todo movimiento (RF-NUC-05): inicios y cierres de sesión y cada cambio de datos, como timbrado,
  cancelación, cambios de catálogo y pólizas.

**Cumplimiento**

- Conservar XML, pólizas y soporte al menos 5 años (Código Fiscal de la Federación, art. 30).
- Aviso de privacidad y manejo de datos personales conforme a la ley mexicana de protección de datos en posesión de particulares.
- Separación de ambientes: pruebas del PAC en desarrollo y staging; producción solo con CSD reales, y [en cuanto esté lista](arquitectura-y-sprints.md#producción-en-cuanto-esté-lista).

## Roadmap por fases

La V1 sale el 26 de marzo de 2027 y la V2 el 18 de junio, con un desarrollador de tiempo completo. La facturación es la parte de mayor riesgo porque depende del PAC y de que los datos fiscales de los clientes coincidan con el SAT.

```mermaid
flowchart LR
    s0["S0 · Base técnica<br/>dic 2026"] --> v1["V1 · Facturar e impuestos<br/>26 mar 2027"]
    v1 --> v2["V2 · Contabilidad y reportes<br/>18 jun 2027"]
    v2 --> despues["Después · Apps nativas,<br/>nube y SaaS"]
    v2 --> modulos["Después · Módulos nuevos:<br/>punto de venta, pedidos,<br/>almacenes, RRHH…"]
```

*Primero facturar e impuestos; después contabilidad; al final apps, SaaS y más módulos.*

Después de la V2 se planean las apps de escritorio y móviles, la migración a la nube, la venta como SaaS y los módulos
nuevos, en el orden que pida el mercado. El detalle por sprint está en [Arquitectura y sprints](arquitectura-y-sprints.md).

## Decisiones abiertas

- [x] Stack: opción A (.NET 10 + PostgreSQL + Tauri 2).
- [x] Interfaz: React + TypeScript; en la V1 solo en navegador, dentro de Tauri después de la V2.
- [x] Autenticación: ASP.NET Core Identity con cookie y segundo factor TOTP (D3 y D6 del S1).
- [x] Hospedaje: servidor propio en la V1, accesible desde internet; nube después.
- [x] Alcance: V1 facturar e impuestos, V2 contabilidad; solo pesos; cancelación en la V1.
- [x] Plataforma modular (17 de diciembre de 2026): módulos activables por empresa y sucursales desde la V1, sin
  cambiar la fecha de la V1; los módulos futuros (punto de venta, pedidos, almacenes, RRHH) llegan después de la V2.
- [ ] Orden de los módulos futuros y qué ramos atender primero.
- [x] Personas limitadas a ciertas sucursales (17 de diciembre de 2026): se elige por persona si solo no opera en las
  demás o tampoco las ve.
- [x] Cobro del SaaS por módulos (17 de diciembre de 2026): paquetes con cierta cantidad de módulos, más módulos
  adicionales con costo por módulo.
- [ ] Paquetes del SaaS: qué módulos incluye cada uno, si también limitan usuarios o timbres, y si cubren a una empresa
  o a todas las empresas del mismo cliente.
- [x] PAC: SW Sapien y Facturama; cada empresa elige con cuál timbra (23 de diciembre de 2026). Falta pedir sus cuentas de pruebas antes del 4 de enero.
- [x] Facturación (25 de diciembre de 2026): descuentos por partida y sobre el total, textos configurables en el PDF, retención de ISR
  propuesta y editable, retención de IVA por producto, validación del IVA de 8 % y factura global en la V1.
- [ ] [Retenciones](#retenciones-al-facturar): que el despacho valide las reglas y clasifique los servicios de la empresa.
- [ ] Factura global: ya construida; el despacho valida periodicidad, plazo, forma de pago e IVA de 8 % a más tardar el 4 de enero.
- [ ] Responsable y equipo del servidor propio y sus respaldos: antes del S6.
- [ ] Papel del despacho externo en ZURQEN: antes del S7.
- [ ] Migración: ¿se importan clientes y catálogo desde las hojas de cálculo actuales?
- [ ] Precios del SaaS: cuánto cuesta cada paquete y cada módulo adicional.

Arquitectura detallada, convenciones y plan de sprints por módulo: [Arquitectura y sprints](arquitectura-y-sprints.md).

Qué se construye y para quién: [PRD](prd.md). Requisitos verificables con ID y prioridad: [SRS](srs.md).
