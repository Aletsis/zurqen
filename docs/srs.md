# SRS · Especificación de requisitos de software

> Parte del documento de diseño del 15 de diciembre de 2026 y se actualiza con cada PR que cambia un requisito o una
> decisión. Índice: [docs/](README.md).

15 de diciembre de 2026 · Alexis Barron Luna

## 1. Introducción

Este SRS traduce el PRD (levantamiento del 15 de diciembre de 2026) a requisitos verificables. Cada requisito tiene ID, prioridad, la historia que lo origina y el sprint en que se entrega; lo que depende de una pregunta abierta del PRD lo indica en su texto. La estructura sigue ISO/IEC/IEEE 29148.

**Alcance**: la V1 cubre Núcleo, Fiscal, Comercial (cotización simple), Facturación e Impuestos, en navegador web, con módulos que cada empresa activa y sucursales.
Los módulos futuros (punto de venta, pedidos, almacenes, RRHH) no tienen requisitos todavía; la V1 solo garantiza que se puedan agregar sin cambiar los existentes (RNF-MAN-03). La sección 3.6 adelanta la V2 (contabilidad y reportes), que se detallará cuando se defina el papel del despacho externo.

**Prioridad**: *Debe*, obligatorio para liberar la versión; *Debería*, importante pero puede moverse un sprint; *Podría*, deseable si sobra capacidad.

**Glosario**

| Término | Significado |
| --- | --- |
| CFDI | Comprobante Fiscal Digital por Internet: la factura electrónica en XML, versión 4.0 |
| PAC | Proveedor Autorizado de Certificación: valida y timbra el CFDI |
| CSD | Certificado de Sello Digital (.cer y .key) con el que se sellan los CFDI |
| e.firma (FIEL) | Firma electrónica avanzada del contribuyente; ZURQEN la usa para descargar CFDI del SAT |
| UUID / folio fiscal | Identificador que asigna el timbrado a cada CFDI |
| PUE / PPD | Pago en una sola exhibición (contado) / en parcialidades o diferido (crédito) |
| Complemento de pagos | CFDI tipo P que acredita el cobro de una factura PPD |
| RESICO | Régimen Simplificado de Confianza (clave 626 del SAT) |
| Descarga masiva | Servicio del SAT para obtener los CFDI emitidos y recibidos de un periodo |
| RLS | Row-Level Security de PostgreSQL: filtra las filas por empresa |
| TOTP | Código de un solo uso que cambia cada 30 segundos, generado por una app de autenticación (RFC 6238); es el segundo factor de ZURQEN |
| Función | Papel de una persona en una empresa (Ventas, Administración, Dirección); define sus permisos |
| Bitácora | Registro inmutable de todo movimiento: quién hizo qué, cuándo, desde qué IP y qué cambió |
| Módulo | Parte de ZURQEN que una empresa activa o desactiva (Comercial, Facturación, Impuestos…); Núcleo y Fiscal son la base y siempre están activos |
| Sucursal | Lugar donde opera una empresa; tiene su código postal de expedición y sus series de folios. Toda empresa nace con "Matriz" |

**Referencias normativas** (verificar la versión vigente en sat.gob.mx antes de implementar)

- Anexo 20 de la Resolución Miscelánea Fiscal: CFDI 4.0, complemento de pagos 2.0 y catálogos.
- Ley del ISR, régimen RESICO de personas físicas, y Ley del IVA: base para los estimados mensuales.
- Anexo 24 de la Resolución Miscelánea Fiscal: contabilidad electrónica (V2).
- Código Fiscal de la Federación, artículos 29, 29-A y 30.
- Ley Federal de Protección de Datos Personales en Posesión de los Particulares.

## 2. Descripción general

ZURQEN es una aplicación web: una API en .NET 10 con PostgreSQL y una interfaz React que se usa desde el navegador. En la V1 corre en un servidor propio de la empresa, accesible desde la oficina y desde internet; después se migrará a la nube.

**Funciones y permisos** (un usuario puede tener varias funciones). La tabla es la plantilla con la que nace cada
empresa; desde el S1, Dirección ajusta los permisos de cada función salvo los candados de RF-NUC-03, y cada sprint
agrega los permisos de sus pantallas.

| Función | Puede | No puede |
| --- | --- | --- |
| Ventas | Clientes, catálogo (consulta), cotizaciones | Timbrar, cancelar, ver impuestos |
| Administración | Clientes, catálogo, cotizaciones, facturas, cancelaciones, cobros, gastos, registro de impuestos pagados | Configurar usuarios, CSD o e.firma |
| Dirección | Todo lo anterior, más usuarios, funciones y permisos, CSD, e.firma y configuración de la empresa | Perder los candados: configurar la empresa, sus certificados, los usuarios y los permisos |
| Despacho externo | Por definir (pregunta abierta del PRD) | — |

**Entorno operativo**

- Cliente: versiones actuales de Chrome, Edge, Firefox y Safari. Apps de escritorio y móviles quedan para después de la V2.
- Servidor V1: equipo propio con .NET 10 y PostgreSQL 17 o posterior, publicado a internet con HTTPS. Es una instalación
  dedicada (RNF-SEG-06): un solo dueño, aunque se entre desde internet.
- Empresa inicial: persona física en RESICO (626), factura en pesos mexicanos, menos de 20 facturas al mes.

**Restricciones**

- Los CFDI cumplen el Anexo 20 vigente y se timbran con un PAC autorizado.
- XML y comprobantes se conservan al menos 5 años (CFF art. 30).
- El CSD y la e.firma nunca salen del servidor y se guardan cifrados.
- Interfaz en español de México, con moneda y fechas en formato es-MX.
- Aunque la V1 atiende a una sola empresa, los datos se aíslan por empresa desde el inicio para la futura venta como SaaS.

## 3. Requisitos funcionales

Cada requisito se verifica con una prueba automatizada o una demo con criterio escrito. Se omite “El sistema debe” al inicio de cada fila.

### 3.1 Núcleo

| ID | Requisito | Prioridad | Origen | Sprint |
| --- | --- | --- | --- | --- |
| RF-NUC-01 | Autenticar a cada usuario con correo y contraseña, por HTTPS; en una instalación dedicada, también con su nombre de usuario (RF-NUC-12) | Debe | HU-NUC-01 | S1 |
| RF-NUC-02 | Pedir un segundo factor al iniciar sesión (código TOTP de una app de autenticación, con 10 códigos de recuperación de un solo uso): obligatorio para Dirección, sin poder quitarlo; para las demás funciones, Dirección lo vuelve obligatorio o no por función. Quien debe tenerlo y no lo ha activado solo puede activarlo; cualquiera puede activarlo aunque no se le exija | Debe | HU-NUC-01 | S1 |
| RF-NUC-03 | Asignar a un usuario una o varias de las funciones de su empresa y autorizar cada acción según ellas, negando lo no permitido. Cada empresa define sus funciones: nace con Ventas, Administración y Dirección, y quien tiene "Configurar funciones y permisos" puede agregar otras (con los permisos de la plantilla Ventas o Administración, o sin ninguno), renombrarlas y eliminar las que nadie tiene; Dirección es única y no se renombra ni se elimina. Los permisos de cada función parten de su plantilla y se pueden ajustar, salvo los candados: Dirección siempre conserva configurar la empresa, sus certificados, los usuarios, los permisos y los módulos. Solo alguien de Dirección da, quita o cambia a una persona de Dirección, y nadie se quita Dirección ni desactiva su propio acceso, así que siempre queda alguien activo con Dirección. Los datos de una persona (nombre, número de empleado y funciones) los cambia quien tiene "Editar datos de personas"; sus accesos (darla de alta, correo, nombre de usuario, contraseña, segundo factor y desactivarla) solo quien tiene "Administrar usuarios" | Debe | HU-NUC-02 | S1 |
| RF-NUC-04 | Aislar los datos por empresa en la base de datos; sin empresa activa ninguna consulta devuelve datos | Debe | HU-NUC-02 | S0 (hecho) |
| RF-NUC-05 | Registrar en una bitácora inmutable todo movimiento: cada acción que cambia datos de la empresa (por ejemplo timbrar, cancelar, cambiar CSD o e.firma, cambiar permisos o usuarios, registrar un pago de impuestos) y cada inicio y cierre de sesión, con quién, fecha, IP y el antes y el después, sin secretos. Las consultas no se registran | Debe | HU-NUC-02 | S1 |
| RF-NUC-06 | Registrar los datos fiscales de la empresa: RFC, nombre, régimen fiscal y domicilio fiscal completo (calle, número exterior e interior, colonia, código postal y municipio o alcaldía; el estado sale del código postal), validando el formato del RFC. Una empresa que solo tiene su código postal puede seguir operando, porque es lo único del domicilio que lleva el CFDI; el resto se pide al guardar sus datos fiscales | Debe | HU-NUC-03 | S2 |
| RF-NUC-07 | Recibir el CSD (.cer, .key y contraseña), comprobar que corresponde al RFC y está vigente, guardarlo cifrado y avisar 30 días antes de su vencimiento | Debe | HU-NUC-03 | S2 |
| RF-NUC-08 | Recibir la e.firma (.cer, .key y contraseña), comprobar que corresponde al RFC y está vigente, guardarla cifrada y usarla solo para servicios del SAT | Debe | HU-NUC-03 | S2 |
| RF-NUC-09 | Asignar folios consecutivos por serie sin huecos ni duplicados, aun con varios usuarios emitiendo a la vez. Cada serie es de una sucursal (RF-NUC-14) y de un tipo de documento; su prefijo no se repite en la empresa para el mismo tipo y solo cambia mientras no tenga folios tomados. Cada sucursal tiene una serie predeterminada por tipo entre las activas. Una serie desactivada no da folios y nunca se borra | Debe | HU-FAC-02 | S2 |
| RF-NUC-10 | Guardar el logotipo de la empresa para usarlo en cotizaciones y facturas | Debe | HU-COM-03 | S2 |
| RF-NUC-11 | Registrar de cada persona su nombre, apellido paterno y apellido materno (opcional) y, en cada empresa a la que pertenece, su número de empleado, único dentro de la empresa. Cada empresa decide si el número de empleado es obligatorio; si lo es, se exige al dar de alta o editar a una persona, sin impedir la entrada a quien aún no lo tiene | Debe | HU-NUC-04 | S1 |
| RF-NUC-12 | En una instalación dedicada (RNF-SEG-06), dar a cada persona un nombre de usuario único en toda la instalación con el que puede entrar; ahí el correo es opcional, pero cada persona tiene correo o nombre de usuario. En una instalación compartida (SaaS) se entra solo con correo, que es obligatorio. Cambiar el nombre de usuario exige "Administrar usuarios" y queda en la bitácora | Debe | HU-NUC-05 | Colchón antes del S6 |
| RF-NUC-13 | Activar y desactivar módulos por empresa. Núcleo y Fiscal siempre están activos; los demás nacen desactivados. Activar exige que sus dependencias estén activas y desactivar se niega mientras otro módulo activo dependa de él o el propio módulo tenga trabajo pendiente (por ejemplo, facturas por timbrar). Con un módulo desactivado, sus pantallas no aparecen, sus permisos no se muestran ni aplican, la API rechaza sus rutas con 403 y sus tareas ignoran a la empresa; sus datos se conservan y vuelven a verse al reactivarlo. Lo hace quien tiene "Administrar módulos" (candado de Dirección) y queda en la bitácora. Solo se activan módulos contratados (RF-NUC-16) | Debe | HU-NUC-06 | S2 |
| RF-NUC-14 | Registrar sucursales con clave, nombre y dirección completa, cuyo código postal es el de expedición y se valida contra el catálogo del SAT; toda empresa nace con la sucursal "Matriz", que no se puede desactivar mientras sea la única activa. El lugar de expedición del CFDI y su hora local salen de la sucursal de la serie | Debe | HU-NUC-07 | S2 |
| RF-NUC-15 | Limitar a una persona a ciertas sucursales de la empresa, en uno de dos modos que se elige por persona: solo no puede crear ni cambiar nada de las demás sucursales (las sigue viendo), o además no ve sus datos. Sin límite, la persona trabaja en todas | Podría | HU-NUC-08 | Posterior |
| RF-NUC-16 | En una instalación compartida, permitir activar solo los módulos que la empresa tiene contratados: los de su paquete más los adicionales que agregó, cada uno con su costo. En una dedicada todos los módulos están disponibles | Podría | HU-NUC-09 | Al vender como SaaS |
| RF-NUC-17 | Notificar lo que pasa en cualquier módulo (por ejemplo, una factura rechazada o un certificado por vencer) por los canales que cada empresa configure: en la plataforma, por correo o por WhatsApp. Se elige qué se notifica, a quién y por qué canal | Debería | HU-NUC-10 | Colchón antes del S4 |

### 3.2 Fiscal

| ID | Requisito | Prioridad | Origen | Sprint |
| --- | --- | --- | --- | --- |
| RF-FIS-01 | Importar los catálogos del SAT que usa el CFDI 4.0 con su fecha de vigencia | Debe | HU-COM-02 | S2 |
| RF-FIS-02 | Calcular por concepto el IVA trasladado con las tasas del catálogo del SAT y las reglas de redondeo del Anexo 20 | Debe | HU-FAC-02 | S3 |
| RF-FIS-03 | Aplicar las retenciones de ISR e IVA según las [reglas de Diseño](diseno.md#retenciones-al-facturar). ISR: si emite una persona física en RESICO (626) y recibe una persona moral, se propone 1.25 % del importe sin IVA; quien factura puede quitarla, con un aviso y registro en la bitácora. No se propone si la empresa indicó que el SAT no la obliga a que le retengan ISR. IVA: solo si recibe una persona moral, según el tipo de retención de cada producto o servicio (RF-COM-03). Las retenciones se ven antes de timbrar | Debe | HU-FAC-02 | S3 (cálculo); captura y propuesta, 25 dic |
| RF-FIS-04 | Validar las combinaciones de catálogos que exige el SAT, como el uso de CFDI permitido para el régimen del receptor | Debe | HU-COM-01 | S3 |
| RF-FIS-05 | Avisar antes de timbrar si una partida con IVA de 8 % no cumple lo que revisa el PAC: que la empresa haya indicado que tiene el estímulo fronterizo (norte, sur o ambos), que el código postal de expedición sea de esa región y que la clave de producto o servicio lo admita | Debe | HU-FAC-02 | 25 dic |

### 3.3 Comercial

La cotización es simple a petición del negocio: sin envío por correo, autorizaciones ni seguimiento de estados.

| ID | Requisito | Prioridad | Origen | Sprint |
| --- | --- | --- | --- | --- |
| RF-COM-01 | Registrar clientes con su nombre y, opcionales, correo y teléfono. Sus datos fiscales (RFC, nombre fiscal, régimen fiscal, uso de CFDI por defecto y domicilio fiscal completo: calle, número exterior e interior, colonia, código postal y municipio o alcaldía; el estado sale del código postal) se capturan completos o se dejan para después; del público en general basta el código postal; sin ellos se les puede cotizar, pero no facturar a su nombre. Se validan el formato del RFC y las claves contra los catálogos del SAT | Debe | HU-COM-01 | S2 |
| RF-COM-02 | Impedir dos clientes activos con el mismo RFC en la empresa; puede haber varios sin RFC | Debe | HU-COM-01 | S2 |
| RF-COM-03 | Registrar productos y servicios con descripción, número de identificación opcional, clave SAT de producto o servicio, clave de unidad, precio en pesos antes de IVA (mayor que cero, hasta seis decimales), objeto de impuesto (01 a 04) e IVA por defecto (16 %, 8 %, 0 % o exento). Cambiar el precio tiene su propio permiso, aparte de editar los demás datos, y dar de alta exige los dos. Lleva también su tipo de retención de IVA: ninguna, dos terceras partes (servicio personal, comisión o renta) o 4 % (autotransporte de bienes). Solo se retiene de lo que lleva IVA de 16 % o de 8 % | Debe | HU-COM-02 | S2 |
| RF-COM-04 | Armar una cotización para un cliente con partidas del catálogo (cantidad, precio, impuestos) y totales calculados con el mismo motor que la factura, con descuentos (RF-FAC-12) y, si el cliente tiene datos fiscales, sus retenciones (RF-FIS-03). Tiene vigencia: la empresa define los días, de entrada 15, y se puede cambiar en cada cotización. Cada partida guarda una copia de los datos del producto | Debe | HU-COM-03 | S4 |
| RF-COM-05 | Generar el PDF de la cotización con logotipo y datos de la empresa, sus observaciones y un texto fijo para cotizaciones que la empresa configura y decide si mostrar, listo para descargar | Debe | HU-COM-03 | S4 |
| RF-COM-06 | Convertir una cotización completa en un borrador de factura, que se puede editar, copiando cliente, partidas, descuentos e impuestos; avisar si ya se había facturado y guardar la referencia a la cotización; si al cliente le faltan sus datos fiscales, los pide antes | Debe | HU-FAC-01 | S4 |
| RF-COM-07 | Registrar varias direcciones de entrega o de servicio por cliente, distintas de su domicilio fiscal: nombre para reconocerla, dirección, referencias y, opcionales, quién recibe y su teléfono; para entregas, servicios o ambos. Una es la predeterminada; se dan de baja, nunca se borran, y los documentos que las usen guardan su id y una copia de cómo estaban | Debe | HU-COM-04 | S2 |

### 3.4 Facturación CFDI 4.0

Toda la facturación es en pesos mexicanos. Anticipos, facturas recurrentes y notas de crédito quedan fuera de la V1.

| ID | Requisito | Prioridad | Origen | Sprint |
| --- | --- | --- | --- | --- |
| RF-FAC-01 | Crear CFDI de ingreso de contado (PUE) o a crédito (PPD), desde cero o desde una cotización; la factura guarda el documento del que viene, una copia de los datos fiscales del cliente y, en cada partida, una de los datos del producto. Mientras es borrador no tiene folio, se puede editar o eliminar, y avisa lo que falta para timbrarla | Debe | HU-FAC-02 | S3 |
| RF-FAC-02 | Generar el XML conforme al Anexo 20, validarlo contra el XSD del SAT y sellarlo con el CSD antes de enviarlo al PAC. Al emitirse toma su folio y la hora local del lugar de expedición, y desde ahí no se edita ni se elimina; repetir la misma petición no toma otro folio | Debe | HU-FAC-02 | S3 |
| RF-FAC-03 | Timbrar con el PAC y el ambiente que la empresa tenía configurados al emitir y guardar UUID, sello del SAT, fecha de certificación y XML timbrado, comprobando que sea el mismo CFDI que se mandó | Debe | HU-FAC-02 | S3 |
| RF-FAC-04 | Reintentar el timbrado ante fallas de red sin generar dos CFDI para el mismo documento, durante 72 horas. Después la factura queda vencida, y solo se vuelve a emitir, con fecha nueva y el mismo folio, cuando el PAC confirma que no se había timbrado | Debe | HU-FAC-02 | S3 |
| RF-FAC-05 | Impedir modificar un CFDI timbrado | Debe | HU-FAC-02 | S3 |
| RF-FAC-06 | Generar el PDF del CFDI y permitir descargar XML y PDF | Debe | HU-FAC-02 | S3 |
| RF-FAC-07 | Registrar cobros totales o parciales de facturas PPD, emitir el complemento de pagos 2.0 con parcialidad, saldo anterior y saldo insoluto, y mantener el saldo por cobrar de cada factura. Exige el permiso Registrar cobros, de entrada en Administración y Dirección | Debe | HU-FAC-03 | S4 |
| RF-FAC-08 | Cancelar un CFDI con motivo 01, 02, 03 o 04, exigir el UUID sustituto en el motivo 01 y dar seguimiento al estatus hasta que el SAT lo confirme | Debe | HU-FAC-05 | S5 |
| RF-FAC-09 | Descargar del SAT, con la e.firma y de forma periódica, los CFDI recibidos, sin duplicar UUID, y registrarlos como gastos | Debe | HU-FAC-04 | S5 |
| RF-FAC-10 | Configurar por empresa, en Configuración, el PAC, su ambiente (pruebas o producción, si el servidor la habilita) y sus credenciales, que se guardan cifradas y no se vuelven a mostrar, y probar la conexión sin timbrar. Exige "Configurar PAC". Si la cuenta se queda sin timbres o sus credenciales dejan de servir, el timbrado de la empresa se detiene sin perder facturas y se avisa | Debe | HU-FAC-02 | S3 |
| RF-FAC-11 | Corregir una factura rechazada por el PAC conservando su folio, serie y sucursal, o descartarla con un motivo, también con su folio. Avisar en el menú y en el listado cuántas facturas necesitan atención | Debe | HU-FAC-02 | S3 |
| RF-FAC-12 | Dar descuentos por partida y sobre el total; el del total se reparte entre las partidas, porque el CFDI lo lleva en cada concepto. Los impuestos y las retenciones se calculan sobre el importe ya descontado, y el descuento se ve en el XML y en el PDF. Exige el permiso Dar descuentos, de entrada en las funciones que tienen Cambiar precios | Debe | HU-FAC-06 | 25 dic |
| RF-FAC-13 | Configurar por empresa los textos del PDF: observaciones de cada factura, textos fijos y textos según la forma de cobro (contado o crédito). La empresa decide cuáles se muestran y qué dicen. La factura guarda una copia al emitirse: cambiarlos después no altera las anteriores. De entrada los configuran Dirección y Administración | Debe | HU-FAC-07 | 25 dic |
| RF-FAC-14 | Emitir por sucursal la factura global de las ventas a público en general (`XAXX010101000`) de un periodo, con su periodicidad, mes y año. Cada venta lleva su serie, folio, fecha, importe e impuestos, y está en una sola factura vigente. Un folio puede repetirse con otra serie; la empresa configura si sus folios se reinician nunca, por día, por mes o por año | Debe | HU-FAC-08 | 4–6 ene |
| RF-FAC-15 | Capturar a mano las ventas de la factura global o importarlas de un archivo, que se revisa completo antes de guardar: si hay errores, dice la fila y el motivo y no guarda nada | Debe | HU-FAC-08 | 4–6 ene |

### 3.5 Impuestos (V1)

Los cálculos son estimados informativos para planear el pago; la declaración la sigue presentando quien corresponda.

| ID | Requisito | Prioridad | Origen | Sprint |
| --- | --- | --- | --- | --- |
| RF-IMP-01 | Calcular el estimado mensual de ISR de RESICO persona física sobre los ingresos efectivamente cobrados en el mes (facturas PUE y cobros de PPD), con la tabla de tasas vigente y descontando las retenciones de ISR, si aplican | Debe | HU-IMP-03 | S6 |
| RF-IMP-02 | Calcular el estimado mensual de IVA: IVA efectivamente cobrado menos IVA acreditable de gastos efectivamente pagados, considerando retenciones de IVA, si aplican | Debe | HU-IMP-03 | S6 |
| RF-IMP-03 | Mostrar junto a cada estimado los CFDI y cobros que lo componen, y advertir que es informativo | Debe | HU-IMP-03 | S6 |
| RF-IMP-04 | Mantener un calendario de obligaciones fiscales con fecha límite por periodo, precargado con las que confirme el despacho y editable | Debe | HU-IMP-04 | S6 |
| RF-IMP-05 | Enviar recordatorios un número configurable de días antes de cada fecha límite, dentro de ZURQEN; otros canales (correo, etc.) por definir | Debería | HU-IMP-04 | S6 |
| RF-IMP-06 | Registrar cada pago de impuestos con obligación, periodo, monto, fecha y comprobante en PDF, y marcar la obligación como cumplida | Debe | HU-IMP-01 | S5 |
| RF-IMP-07 | Alertar de facturas PPD sin cobrar después de un plazo configurable y de cobros registrados sin complemento de pago emitido | Debe | HU-IMP-02 | S5 |
| RF-IMP-08 | Alertar de gastos registrados sin XML, si se confirma que se registran gastos sin factura (pregunta abierta del PRD) | Podría | HU-IMP-02 | S5 |

### 3.6 Contabilidad y reportes (V2)

Estos requisitos se detallarán cuando se defina cómo trabajará el despacho externo con ZURQEN.

| ID | Requisito | Prioridad | Origen | Sprint |
| --- | --- | --- | --- | --- |
| RF-CON-01 | Administrar un catálogo de cuentas con código agrupador del SAT | Debe | HU-CON-01 | S7 |
| RF-CON-02 | Registrar pólizas de partida doble y rechazar las que no cuadran | Debe | HU-CON-01 | S7 |
| RF-CON-03 | Generar pólizas automáticas de cada CFDI emitido, cancelado y recibido y de cada cobro, ligadas a su UUID | Debe | HU-CON-01 | S8 |
| RF-CON-04 | Emitir balanza de comprobación, auxiliares y estados financieros, y generar los XML de contabilidad electrónica; cerrar periodos | Debe | HU-CON-01 | S10–S11 |
| RF-REP-01 | Mostrar ingresos contra gastos por mes, con la utilidad | Debe | HU-CON-02 | S9 |
| RF-REP-02 | Mostrar cuentas por cobrar por cliente y cuentas por pagar por proveedor, con antigüedad | Debe | HU-CON-03 | S9 |
| RF-REP-03 | Mostrar el flujo de efectivo del periodo: dinero que entra y sale | Debe | HU-CON-04 | S9 |

## 4. Interfaces externas

Toda integración va detrás de una interfaz propia, para cambiar de proveedor, o pasar del servidor propio a la nube, sin tocar los módulos.

| Sistema | Uso | Interfaz en ZURQEN | Si falla |
| --- | --- | --- | --- |
| PAC: SW Sapien (recibe el XML sellado) o Facturama (recibe los datos y sella), según la empresa | Timbrado, cancelación y consulta de estatus | `IProveedorTimbrado` | El CFDI queda pendiente de timbrar y se reintenta; nunca se duplica |
| SAT: descarga masiva | Obtener CFDI recibidos con la e.firma | `IDescargaMasivaSat` | Se reintenta en la siguiente ejecución y se avisa si falla dos veces seguidas |
| SAT: estatus de CFDI | Confirmar cancelaciones | `IConsultaEstatusSat` | Se muestra el último estatus conocido con su fecha |
| Autenticación | Usuarios, contraseñas y segundo factor | ASP.NET Core Identity con cookie de sesión (decidido en el S1, D3: más simple de operar en servidor propio que un proveedor OIDC aparte) | Sin sesión no hay acceso |
| Archivos | XML, PDF, logotipo, comprobantes de pago | `IAlmacenArchivos`: disco cifrado del servidor en la V1, almacenamiento S3 en la nube después | La operación que no pudo guardar su archivo se revierte |
| Llave maestra | Cifrar CSD y e.firma | `IProveedorLlaves`: llave protegida en el servidor en la V1, gestor de secretos en la nube después | No se puede sellar ni descargar del SAT; alerta inmediata |

## 5. Requisitos no funcionales

Las metas de esta tabla son propuestas técnicas para validar con el negocio; consideran de 1 a 3 usuarios, menos de 20 facturas al mes y acceso desde internet a un servidor propio.

| ID | Requisito | Meta propuesta | Prioridad |
| --- | --- | --- | --- |
| RNF-SEG-01 | Exposición a internet | Solo HTTPS (TLS 1.2 o superior) con certificado válido; únicamente el puerto 443 abierto; base de datos sin acceso desde fuera | Debe |
| RNF-SEG-02 | Aislamiento entre empresas | Toda tabla de negocio con RLS y prueba de aislamiento en CI | Debe |
| RNF-SEG-03 | Resguardo de CSD, e.firma y credenciales del PAC | Cifrados con la llave maestra; nunca se envían al navegador ni aparecen en registros | Debe |
| RNF-SEG-04 | Protección de acceso | Bloqueo temporal tras 5 intentos fallidos (de contraseña o de código del segundo factor); cierre de sesión por inactividad a los 60 minutos | Debe |
| RNF-SEG-05 | Dependencias | Cero vulnerabilidades altas o críticas conocidas al liberar | Debe |
| RNF-SEG-06 | Modo de instalación | Dedicada (un solo dueño y sus empresas) o compartida (SaaS). Lo define solo la configuración del servidor (`Zurqen:Instalacion`), nunca la petición; fuera de desarrollo es obligatorio y la API y el Worker no arrancan sin él. La base guarda el modo con que se instaló y el servidor no arranca si la configuración dice otro; cambiarlo es un comando del Worker, que no pasa a compartida mientras haya personas activas sin correo | Debe |
| RNF-DIS-01 | Respaldos | Copia diaria de base de datos y archivos fuera del servidor, con restauración probada cada mes (responsable: pregunta abierta del PRD) | Debe |
| RNF-CUM-01 | Conservación | XML, PDF y bitácora conservados al menos 5 años, sin poder borrarse desde la aplicación | Debe |
| RNF-EXA-01 | Exactitud de importes | Cero diferencias de centavos entre cotización y factura del mismo documento | Debe |
| RNF-REN-01 | Tiempo de respuesta | Pantallas y guardados en menos de 1 segundo con la carga de la V1, sin contar el tiempo del PAC | Debería |
| RNF-MAN-01 | Preparado para SaaS y nube | Reglas de dependencia entre módulos verificadas en CI; almacenamiento y llaves detrás de interfaces para cambiar de servidor propio a nube | Debe |
| RNF-MAN-02 | Calidad de las pruebas | Backend y frontend con al menos 80 % de cobertura de líneas y de ramas del código escrito a mano, y al menos 80 % de mutantes detectados por las pruebas; CI rechaza el PR que baje de ese mínimo | Debe |
| RNF-MAN-03 | Plataforma modular | Un módulo nuevo se agrega con su propio proyecto, esquema, manifiesto y permisos, sin cambiar el Núcleo ni los demás módulos; una prueba de arquitectura verifica que el Núcleo no conozca ningún módulo y que los nombres de permisos no se repitan | Debe |
