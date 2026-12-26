# S4 · Crédito y cotización — plan de trabajo

> **Propuesta del 25 de diciembre de 2026, sin aprobar; las preguntas para Dirección ya se respondieron.** Del lunes 8 al viernes 19 de febrero de 2027 (10 días hábiles), o antes si
> Dirección decide usar el colchón. Donde falta una respuesta se trabaja con la propuesta de este documento.
> Índice: [docs/](../README.md) · Sprint anterior: [S3](s3-primera-factura.md) ·
> Plan general: [Arquitectura y sprints](../arquitectura-y-sprints.md#calendario).

## Objetivo

Al cerrar el S4, Ventas entrega una cotización en PDF, Administración la convierte en factura sin recapturar, y registra los cobros de
las facturas a crédito con su complemento de pagos timbrado en el ambiente de pruebas.

| Historia | Requisitos | Prioridad |
| --- | --- | --- |
| HU-COM-03 Cotización en PDF | RF-COM-04, RF-COM-05 | Debe |
| HU-FAC-01 Convertir una cotización en factura | RF-COM-06 | Debe |
| HU-FAC-03 Cobros y complemento de pagos | RF-FAC-07 | Debe |

**Fuera del S4:** cancelar un complemento o una factura (S5), enviar por correo, cotizar en otras monedas, factoraje, anticipos y
bancos.

## Decisiones propuestas

| # | Decisión | Propuesta |
| --- | --- | --- |
| D1 | De qué módulo es cada cosa | La cotización es de Comercial; el cobro y su complemento, de Facturación, que ya depende de Comercial |
| D2 | Cómo se convierte una cotización | Facturación la lee por una interfaz de `Zurqen.Comercial.Contratos` y crea el borrador, que guarda de qué cotización viene. Comercial no se entera: si ya se facturó se responde desde Facturación, sin efectos entre módulos y sin adelantar el outbox (S6) |
| D3 | Precios al convertir | Los de la cotización, aunque el catálogo haya cambiado: es lo que se le ofreció al cliente. Quien convierte no necesita «Cambiar precios» mientras no los toque |
| D4 | Estados de la cotización | Borrador, Enviada, Aceptada, Rechazada. «Vencida» no se guarda: sale de su vigencia. Una enviada no se edita; se duplica |
| D5 | Folio de la cotización | Con `IFoliador`, de una serie de cotizaciones de la sucursal, al pasar de borrador a enviada |
| D6 | El complemento de pagos es otro comprobante | Reutiliza la emisión, el timbrado, los reintentos y los archivos de la factura. Primero se separa lo que hoy supone que todo comprobante es una factura |
| D7 | Un cobro, varias facturas | Sí: un depósito puede pagar varias facturas del mismo cliente, cada una con su parcialidad y sus saldos |
| D8 | Saldo por cobrar | Total de la factura timbrada menos sus cobros vigentes. Se bloquea la factura al cobrar: dos cobros a la vez no pueden dejar el saldo en negativo |
| D9 | Un cobro mal capturado | Antes de timbrarse se corrige o se descarta, como una factura. Ya timbrado se cancela, en el S5 |

## Preguntas

Para Dirección, respondidas el 25 de diciembre de 2026:

- [x] ¿La cotización lleva descuentos? Sí, igual que la factura, con el permiso «Dar descuentos».
- [x] ¿Cuántos días vale? Los que defina cada empresa, de entrada 15, y se puede cambiar en cada cotización.
- [x] ¿Qué textos lleva su PDF? Los suyos: observaciones y un texto fijo para cotizaciones, configurables como los de la factura.
- [x] ¿Muestra las retenciones? Sí, si el cliente tiene datos fiscales.
- [x] ¿Quién registra cobros? Un permiso nuevo, «Registrar cobros», de entrada en Administración y Dirección.
- [x] ¿Se factura por partes? No: se convierte completa a un borrador editable, y avisa si ya se había facturado.

Para el despacho:

- [ ] Plazo para emitir el complemento desde que se recibe el pago, para avisar antes de que venza.
- [ ] Un ejemplo numérico de un pago parcial de una factura con retenciones, para probar los impuestos y el redondeo.

## Antes de empezar

Cambios a lo ya construido que salieron de las respuestas del 25 de diciembre, en el colchón:

- [ ] Permiso «Dar descuentos», aparte de «Cambiar precios» (RF-FAC-12).
- [ ] Administración configura de entrada los textos del PDF (RF-FAC-13).
- [ ] Serie y fecha en cada venta de la factura global, a mano y en el archivo, y la regla de reinicio de folios de la empresa (RF-FAC-14
  y 15). La fecha también sirve para revisar que la venta sea del periodo.

## Plan día por día

| Día | Fecha | Trabajo | PR |
| --- | --- | --- | --- |
| 1 | lun 8 feb | Cotización: tablas, reglas y folio | 1 |
| 2 | mar 9 feb | API, listado y pantalla de captura | 1 |
| 3 | mié 10 feb | Pantalla y estados | 1 |
| 4 | jue 11 feb | PDF de la cotización | 2 |
| 5 | vie 12 feb | Convertir en factura | 2 |
| 6 | lun 15 feb | Separar lo común de los comprobantes | 3 |
| 7 | mar 16 feb | Cobros y saldos | 3 |
| 8 | mié 17 feb | XML del complemento, XSD, sello y timbrado | 4 |
| 9 | jue 18 feb | Complemento en Facturama y SW Sapien, y su PDF | 4 |
| 10 | vie 19 feb | Recorrido completo, demo y retrospectiva | — |

Sin colchón adentro. Si algo no cabe, primero sale el PDF propio del complemento (el XML es el documento legal) y después SW Sapien.

## Detalle por PR

### PR 1 · Cotizaciones — RF-COM-04

- Tablas `comercial.cotizaciones` y `comercial.partidas_de_cotizacion`, con RLS, `FORCE`, permisos y prueba de aislamiento.
- Copia del cliente y de cada producto, con sus ids. Se le cotiza también a quien no tiene datos fiscales.
- Totales con `ICalculadoraDeImpuestos`. La partida no supone un solo producto ([reglas](../arquitectura-y-sprints.md#crecimiento-del-catálogo-las-ventas-y-los-almacenes)).

### PR 2 · PDF y conversión — RF-COM-05, RF-COM-06

- PDF con logotipo, vigencia, retenciones y textos propios. Lo que comparte con el de la factura pasa a `Zurqen.Compartido`.
- `IConsultaCotizaciones` en `Zurqen.Comercial.Contratos`. Si al cliente le faltan datos fiscales, se piden antes de convertir.
- La cotización muestra sus facturas, y avisa antes de convertirla otra vez.

### PR 3 · Cobros — RF-FAC-07

- Tablas `facturacion.cobros` y `facturacion.facturas_cobradas`. Solo facturas PPD timbradas y con saldo. Exige «Registrar cobros» e `Idempotency-Key`.
- Fecha, forma de pago y monto; reparto entre las facturas del cliente. El servidor calcula parcialidad y saldos.
- Listado de facturas por cobrar y saldo en cada factura.

### PR 4 · Complemento de pagos 2.0 — RF-FAC-07

- CFDI de tipo P con el XSD y XSLT de pagos, copiados del SAT junto a los demás.
- Impuestos de cada factura en proporción a lo pagado. El último pago lleva lo que falte, para que la suma dé exacto.
- Facturama arma el complemento desde sus propios datos: se busca antes de mandar y se compara lo que regresa, como en la factura.

## Por comprobar

De memoria, sin leer todavía una fuente oficial:

- [ ] Los valores fijos del CFDI de pago: moneda `XXX`, total 0, uso `CP01`, concepto `84111506` con unidad `ACT`.
- [ ] Los límites de redondeo de los impuestos de cada documento pagado y de sus totales.
- [ ] Qué campos del complemento acepta Facturama, con su cuenta de pruebas.

## Riesgos

| Riesgo | Qué se hace |
| --- | --- |
| Generalizar los comprobantes rompe la factura ya probada | Va en su propio PR, sin cambiar comportamiento y con las pruebas actuales intactas |
| Los impuestos del complemento no cuadran con lo que revisa el PAC | Pruebas al azar como en el S3, y timbrar en el sandbox desde el día 8 |
