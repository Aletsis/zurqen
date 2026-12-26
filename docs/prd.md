# PRD · Documento de requisitos de producto

> Parte del documento de diseño del 15 de diciembre de 2026 y se actualiza con cada PR que cambia un requisito o una
> decisión. Índice: [docs/](README.md).

15 de diciembre de 2026 · Alexis Barron Luna

Este PRD resume el levantamiento de requerimientos del 15 de diciembre de 2026. Lo que no se respondió aparece como pregunta abierta al final, no como supuesto.

## Contexto y problema

ZURQEN se construye primero para uso propio y después se ofrecerá a otras empresas como SaaS. La primera empresa es una persona física en RESICO que vende productos y servicios.

**Visión de plataforma** (decisión del 17 de diciembre de 2026): ZURQEN será una plataforma de gestión para pequeñas y
medianas empresas de distintos ramos, al estilo de Odoo. Cada empresa activa los módulos que necesita y puede operar
con varias sucursales. La V1 y la V2 siguen resolviendo los problemas de la primera empresa, pero desde la V1 los
módulos se activan por empresa y existen las sucursales, para que los módulos futuros (punto de venta, pedidos,
almacenes, recursos humanos) se agreguen sin rehacer lo construido.

**Situación actual**

- Cotizan en Excel o Word.
- Facturan en el portal del SAT.
- No llevan una contabilidad controlada; la contabilidad la lleva un despacho externo.

**Problemas a resolver**

1. Facturar ellos mismos, con su propio sistema.
2. Controlar los impuestos por pagar, con recordatorios.
3. Saber cómo va el negocio.

Para las cotizaciones basta algo simple: un PDF con logo que se pueda convertir en factura.

## Usuarios

Al inicio usarán ZURQEN de 1 a 3 personas, con tres funciones; una misma persona puede tener varias. Lo usarán desde la oficina y también desde fuera, por internet. El despacho contable externo todavía no tiene un papel definido dentro del sistema.

| Función | Qué hace en ZURQEN |
| --- | --- |
| Ventas | Registra clientes y arma cotizaciones con productos y servicios del catálogo |
| Administración | Factura, registra cobros y revisa los gastos descargados del SAT y los impuestos |
| Dirección / dueño | Consulta el estimado de impuestos, recibe recordatorios y ve cómo va el negocio |
| Despacho contable externo | Por definir: puede trabajar dentro de ZURQEN o recibir información exportada |

## Objetivos

Cada objetivo sale de los problemas que señaló el levantamiento. Las metas numéricas (por ejemplo, tiempos o porcentajes) siguen pendientes de definir.

| Objetivo | Se cumple cuando | Versión |
| --- | --- | --- |
| Facturar con sistema propio | Las facturas de contado y a crédito del mes se emiten en ZURQEN y ya no en el portal del SAT | V1 |
| Controlar los impuestos por pagar | Antes de cada fecha límite hay un estimado de ISR e IVA y un recordatorio, y cada pago queda registrado | V1 |
| Tener los gastos sin capturarlos | Las facturas de proveedores del mes se descargan solas del SAT | V1 |
| Saber cómo va el negocio | Se consultan ingresos contra gastos, cuentas por cobrar y por pagar, y flujo de efectivo | V2 |
| Contabilidad propia | ZURQEN lleva la contabilidad formal completa de la empresa | V2 |

## Alcance por versión

Con un desarrollador de tiempo completo y la meta de facturar en 1 a 3 meses, el producto se entrega en dos versiones. La V1 funciona solo en navegador web y se instala en un servidor propio.

| Versión | Incluye |
| --- | --- |
| V1 (meta: 1 a 3 meses) | Acceso por usuario y función; módulos que cada empresa activa; sucursales con su código postal de expedición y sus series; empresa con CSD y e.firma guardados cifrados; clientes y catálogo de productos y servicios; cotización en PDF con logo y conversión a factura; CFDI de ingreso de contado (PUE) y a crédito (PPD) con complemento de pago, todo en pesos mexicanos; factura global de las ventas a público en general, capturadas a mano o importadas; descuentos y retenciones; cancelación con el motivo del SAT; descarga automática del SAT de facturas de proveedores; control de impuestos (estimado de ISR e IVA, recordatorios, registro de pagos y alertas de faltantes) |
| V2 | Contabilidad formal completa (catálogo de cuentas, pólizas, balanza, XML del SAT); reportes de ingresos contra gastos, cuentas por cobrar y por pagar, y flujo de efectivo |
| Posterior | Anticipos, facturas recurrentes, apps de escritorio y móviles, migración a la nube, venta como SaaS; limitar personas a ciertas sucursales |
| Módulos futuros (sin orden decidido) | Punto de venta, pedidos, almacenes e inventarios, compras, recursos humanos y nómina, Carta Porte, CRM de oportunidades |
| No requerido | Envío de cotizaciones por correo, autorización de cotizaciones, seguimiento de estados de cotización, oportunidades de venta |

Las notas de crédito no tienen versión asignada: casi no se hacen correcciones después de facturar.

## Historias de usuario

Cada historia tiene un ID que el SRS usa para rastrear sus requisitos. El sprint corresponde al plan de [Arquitectura y sprints](arquitectura-y-sprints.md).

| ID | Historia | Versión | Sprint |
| --- | --- | --- | --- |
| HU-NUC-01 | Como usuario quiero iniciar sesión de forma segura para proteger la información de la empresa | V1 | S1 |
| HU-NUC-02 | Como dirección quiero dar acceso a cada persona según sus funciones (ventas, administración, dirección y las que agregue mi empresa), sabiendo que una persona puede tener varias | V1 | S1 |
| HU-NUC-03 | Como administración quiero registrar la empresa con su CSD y su e.firma para facturar y descargar del SAT | V1 | S2 |
| HU-NUC-04 | Como dirección quiero registrar el nombre completo y el número de empleado de cada persona para identificarla sin confusiones | V1 | S1 |
| HU-NUC-05 | Como persona sin correo de la empresa quiero entrar con mi nombre de usuario cuando ZURQEN está instalado en un servidor de la empresa | V1 | Colchón antes del S6 |
| HU-NUC-06 | Como dirección quiero activar solo los módulos que usa mi negocio para que el menú y los permisos muestren solo lo que aplica | V1 | S2 |
| HU-NUC-07 | Como dirección quiero registrar las sucursales de la empresa, cada una con su código postal de expedición y sus series de folios, para facturar desde cada una | V1 | S2 |
| HU-NUC-08 | Como dirección quiero limitar a una persona a ciertas sucursales, eligiendo si solo no puede operar en las demás o si tampoco las ve, para que trabaje solo en las que le corresponden | Posterior | Con el primer módulo que opere por sucursal |
| HU-NUC-09 | Como cliente del SaaS quiero contratar un paquete de módulos y agregar módulos sueltos con su costo para pagar solo lo que uso | Posterior | Al vender como SaaS |
| HU-NUC-10 | Como dirección quiero elegir qué avisos recibe cada persona y por dónde (en la plataforma, por correo o por WhatsApp) para enterarnos a tiempo sin revisar cada pantalla | V1 | Colchón antes del S4 |
| HU-COM-01 | Como ventas quiero registrar clientes y prospectos, con sus datos fiscales cuando los tenga, para cotizarles desde el primer contacto y facturarles sin errores | V1 | S2 |
| HU-COM-02 | Como ventas quiero un catálogo de productos y servicios con claves SAT para no recapturarlos al cotizar y facturar | V1 | S2 |
| HU-COM-03 | Como ventas quiero generar una cotización en PDF con el logo de la empresa para entregarla al cliente | V1 | S4 |
| HU-COM-04 | Como ventas quiero guardar las direcciones donde se le entrega o se le da servicio a cada cliente, aparte de su domicilio fiscal, para no recapturarlas al cotizar y, después, al levantar pedidos | V1 | S2 |
| HU-FAC-01 | Como administración quiero convertir una cotización en factura para no recapturar | V1 | S4 |
| HU-FAC-02 | Como administración quiero emitir facturas de contado (PUE) y a crédito (PPD) para dejar de usar el portal del SAT | V1 | S3 |
| HU-FAC-03 | Como administración quiero registrar los cobros de facturas a crédito y emitir su complemento de pago | V1 | S4 |
| HU-FAC-04 | Como administración quiero que ZURQEN descargue del SAT las facturas de mis proveedores para tener mis gastos sin capturarlos | V1 | S5 |
| HU-FAC-05 | Como administración quiero cancelar una factura con el motivo del SAT, y sustituirla cuando aplique, para corregir errores sin ir al portal | V1 | S5 |
| HU-FAC-06 | Como administración quiero dar descuentos por partida o sobre el total para que el cliente vea la rebaja en su factura | V1 | 25–31 dic |
| HU-FAC-07 | Como dirección quiero decidir qué textos propios lleva el PDF (datos bancarios, condiciones de pago) y en qué facturas salen para no escribirlos cada vez | V1 | 25–31 dic |
| HU-FAC-08 | Como administración quiero emitir la factura global de lo que vendí a quien no pidió factura para dejar de hacerla en el portal del SAT | V1 | 4–6 ene |
| HU-IMP-01 | Como administración quiero registrar los impuestos pagados con su comprobante para saber qué se pagó y cuándo | V1 | S5 |
| HU-IMP-02 | Como administración quiero alertas de facturas sin cobrar, pagos sin complemento y gastos sin XML para no dejar huecos | V1 | S5 |
| HU-IMP-03 | Como dirección quiero ver el estimado de ISR e IVA del mes para saber cuánto voy a pagar | V1 | S6 |
| HU-IMP-04 | Como dirección quiero recordatorios antes de cada fecha límite de pago o declaración para no pagar tarde | V1 | S6 |
| HU-CON-01 | Como dirección quiero llevar la contabilidad formal dentro de ZURQEN (catálogo, pólizas, balanza, XML del SAT) para tener control propio | V2 | S7–S11 |
| HU-CON-02 | Como dirección quiero ver ingresos contra gastos por mes, con la utilidad | V2 | S9 |
| HU-CON-03 | Como dirección quiero ver cuentas por cobrar y por pagar | V2 | S9 |
| HU-CON-04 | Como dirección quiero ver el flujo de efectivo del periodo | V2 | S9 |

## Criterios de lanzamiento y preguntas abiertas

La V1 se considera lista cuando la empresa deja de usar el portal del SAT para facturar. La facturación con validez fiscal se habilita en
cuanto esté lista, sin esperar al S6, para tener un mes completo (ver
[qué hace falta](arquitectura-y-sprints.md#producción-en-cuanto-esté-lista)).

**La V1 está lista cuando**

- [ ] Las facturas de contado y a crédito de un mes completo se emitieron en ZURQEN.
- [ ] La factura global de cada periodo de ese mes se emitió en ZURQEN.
- [ ] Cada cobro de una factura a crédito tiene su complemento de pago.
- [ ] Las facturas de proveedores del mes se descargaron del SAT sin intervención.
- [ ] El estimado de ISR e IVA del mes coincide con el cálculo del despacho.
- [ ] Llegó un recordatorio antes de la fecha límite de pago.

**Decisiones tomadas en el levantamiento complementario**: la cancelación entra en la V1; se factura solo en pesos mexicanos; una persona puede tener varias funciones; ZURQEN se usará también desde fuera de la oficina, por internet.

**Decisiones del 17 de diciembre de 2026**: ZURQEN será una plataforma de módulos activables por empresa, con soporte
multisucursal; la activación y las sucursales entran en la V1 sin mover su fecha; los módulos futuros llegan después de
la V2. Al limitar a una persona a ciertas sucursales se elige si solo no opera en las demás o tampoco las ve. El SaaS se
cobrará por paquetes con cierta cantidad de módulos, más módulos adicionales con costo por módulo.

**Decisiones del 25 de diciembre de 2026** (facturación)

- El precio de una partida se propone desde el catálogo y cambiarlo exige «Cambiar precios». Solo se factura lo que está en el
  catálogo.
- Hay descuentos por partida y sobre el total.
- El PDF lleva observaciones, textos fijos de la empresa y textos según la forma de cobro. Cada empresa decide cuáles muestra y
  qué dicen.
- La retención de ISR se propone sola y quien factura puede quitarla. La de IVA se indica en cada producto o servicio, para que
  sirva a cualquier ramo. Las reglas y su fundamento están en [Diseño](diseno.md#retenciones-al-facturar).
- El IVA de 8 % se valida antes de timbrar.
- La factura global entra en la V1. Sus ventas se capturan a mano o se importan de un archivo.
- Dar descuentos tiene su propio permiso, «Dar descuentos», de entrada en las mismas funciones que «Cambiar precios».
- Los textos fijos del PDF los cambian Dirección y Administración.
- Cada venta de la factura global lleva serie, folio y fecha. Un folio puede repetirse con otra serie, y cada empresa configura si sus
  folios se reinician: nunca, por día, por mes o por año.
- La cotización lleva descuentos, muestra las retenciones si el cliente tiene datos fiscales, y tiene sus propios textos configurables. Su
  vigencia la define cada empresa (de entrada, 15 días) y se puede cambiar en cada una. Se convierte completa a un borrador editable.
- Registrar cobros tiene su propio permiso, de entrada en Administración y Dirección.
- La facturación real se habilita en cuanto esté lista, no hasta el S6.

**Preguntas abiertas** (se resuelven antes del sprint indicado)

- [ ] Retenciones: el despacho debe validar las [reglas ya investigadas](diseno.md#retenciones-al-facturar), decir cuáles servicios de la
  empresa son comerciales y cuáles profesionales, y si el SAT la tiene marcada como no obligada a que le retengan ISR. Antes de facturar de
  verdad a personas morales.
- [ ] Factura global: con el despacho, periodicidad, plazo y qué hacer cuando alguien pide factura de una venta que ya está en una
  global; también la forma de pago cuando hubo varias y si puede llevar IVA de 8 %. Con Dirección, si el archivo de ventas que ya usan sirve con
  las columnas Serie, Folio, Fecha, Total e IVA. A más tardar el 4 de enero.
- [ ] Retenciones cuando factura alguien de otro régimen: investigar antes de vender como SaaS.
- [ ] Gastos sin factura: ¿se registran gastos que no tienen XML? Define la alerta de gastos sin XML. Antes de S5.
- [ ] Servidor propio: ¿quién se encarga de los respaldos y qué equipo se usará? Antes de S6.
- [ ] Despacho externo: ¿trabajará dentro de ZURQEN o recibirá información exportada? Define el alcance de la V2. Antes de S7.
- [ ] Metas numéricas de éxito (tiempos, porcentajes): por definir.
- [ ] Módulos futuros: ¿qué ramos se atienden primero y en qué orden llegan punto de venta, pedidos, almacenes y RRHH? Antes de planear lo que sigue a la V2.
- [ ] Paquetes del SaaS (HU-NUC-09): qué módulos incluye cada uno, sus precios y el de cada módulo adicional, si también limitan usuarios o timbres, y si cubren a una empresa o a todas las del mismo cliente. Antes de vender como SaaS.
