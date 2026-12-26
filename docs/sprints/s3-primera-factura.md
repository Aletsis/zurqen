# S3 · Primera factura timbrada — plan de trabajo

> **Aprobado el 22 de diciembre de 2026.** Del martes 22 de diciembre de 2026 al viernes 8 de enero de 2027 (12 días hábiles; el
> 25 de diciembre y el 1 de enero son feriados). El calendario general lo tenía del 25 de enero al 5 de febrero. Donde falta
> una respuesta de Dirección o del despacho se trabaja con la propuesta de este documento.
> Índice: [docs/](../README.md) · Sprint anterior: [S2](s2-datos-para-facturar.md) ·
> Plan general: [Arquitectura y sprints](../arquitectura-y-sprints.md#calendario).

## Objetivo

Al cerrar el S3, Administración emite desde el navegador una factura de contado o a crédito, la timbra en el ambiente de pruebas
del PAC y descarga su XML y su PDF. Nada tiene validez fiscal todavía: pasar a producción es parte de la salida (S6).

| Historia | Requisitos | Prioridad |
| --- | --- | --- |
| HU-FAC-02 Facturas PUE y PPD | RF-FAC-01 a RF-FAC-06, RF-FIS-02, RF-FIS-03 | Debe |
| HU-COM-01 Datos fiscales sin errores | RF-FIS-04 | Debe |

No funcionales: RNF-SEG-02 (aislamiento), RNF-SEG-03 (la llave del CSD no sale del Núcleo), RNF-CUM-01 (XML y PDF no se borran),
RNF-EXA-01 (un solo motor de cálculo) y RNF-MAN-03 (Facturación nace activable).

**Fuera del S3:** cobros y complemento de pagos, y convertir una cotización (S4); cancelación (S5); factura global, notas de
crédito, descuentos, anticipos, otras monedas y envío por correo.

## Qué se necesita de fuera

Los PRs 1 a 3 no dependen de nadie más. Lo demás tiene fecha límite:

| Qué | Quién | Antes de | Si no llega |
| --- | --- | --- | --- |
| Cuentas de pruebas de SW Sapien y de Facturama (D1) | Dirección | lun 4 ene | El PR 4a se prueba con un PAC simulado, y el sprint no cierra hasta timbrar en uno real |
| Reglas de retención, con un ejemplo numérico (D7) | Despacho | lun 4 ene | Se construye el motor sin activar ninguna regla. No se factura de verdad a personas morales hasta confirmarla |
| Público en general (D8) | Despacho | mié 30 dic | Se rechaza con un mensaje claro |
| Guía de llenado del SAT, de su sitio | Desarrollo | mié 30 dic | Se trabaja con la matriz de validaciones que publican terceros (ver [Por comprobar](#por-comprobar)) |

Del S2: fusionar los PRs 38 y 39, y subir en pantalla un CSD de prueba (pasos 4 y 5 de su demo, sin confirmar todavía).

## Decisiones

| # | Decisión | Con qué se trabaja |
| --- | --- | --- |
| D1 | Qué PAC | **Dos: SW Sapien y Facturama**; cada empresa elige con cuál timbra (decidido el 23 de diciembre). SW recibe el XML ya sellado, así que el CSD nunca sale de ZURQEN, y documenta qué responde a un XML repetido. Facturama recibe los datos en JSON y sella él: la persona sube su CSD en el portal de Facturama y ZURQEN solo guarda el usuario y la contraseña de esa cuenta. Finkok pide al menos 500 facturas al mes en su plan por consumo |
| D2 | Cómo no timbrar dos veces | El XML sellado se guarda **antes** de llamar al PAC, y cada reintento manda exactamente los mismos bytes. El PAC reconoce el sello repetido y regresa el timbre original. Mientras no se sepa si timbró, la factura no se puede editar |
| D3 | Quién llama al PAC | Solo el **Worker**. La API valida, toma el folio, sella, guarda y responde; la pantalla muestra «Timbrando…» y consulta el estado. Un solo camino para el primer intento y los reintentos. A cambio, el Worker debe estar siempre corriendo. Única excepción: «Probar conexión», que la hace la API y no timbra nada |
| D4 | Cómo recorre el Worker las empresas, si RLS no le deja ver ninguna sin empresa activa | Función `SECURITY DEFINER` que solo regresa los ids de las empresas con un módulo activo. Con cada id fija la empresa y trabaja bajo RLS, como la API. Se documenta como excepción en `CLAUDE.md` |
| D5 | Quién sella | El Núcleo, con `ISelladorConCsd` en sus Contratos: recibe la cadena original y regresa sello, certificado y su número. Revisa vigencia y RFC. La llave privada no sale del módulo |
| D6 | Redondeo | Importes e impuestos de cada partida a 2 decimales, y los totales como suma de lo ya redondeado: lo que se imprime siempre suma. Cumple los límites de la matriz del SAT con cualquier cantidad y precio |
| D7 | Retenciones | El motor las calcula desde el inicio. Propuesta para confirmar con el despacho: ISR de 1.25 % cuando emite una persona física en RESICO (626) y recibe una persona moral; IVA solo en los productos que lo indiquen. Quien factura las ve antes de timbrar. **Investigada el 25 de diciembre**: la ley confirma el 1.25 %, también en productos; se propone sola y se puede quitar ([reglas](../diseno.md#retenciones-al-facturar)). Se construye después del S3 y falta que el despacho la valide |
| D8 | Facturas a público en general (`XAXX010101000`) | No en el S3: van en la factura global, que entró a la V1 el 25 de diciembre (RF-FAC-14 y 15) y se construyó ese mismo día, después del S3 |
| D9 | Outbox de eventos | **No se construye en el S3.** Todavía no existe, y el primer consumidor de `CfdiTimbrado` es Impuestos, en el S6. Se construye con él, y lo ya timbrado se le entrega por consulta al activarse |
| D10 | Credenciales del PAC | **De cada empresa**, capturadas en pantalla por quien tiene «Configurar PAC» (de entrada, solo Dirección) y cifradas con la llave maestra, como el CSD. La empresa elige el ambiente; Producción solo se ofrece si el servidor la habilita (`Zurqen:Pac:Produccion`), que queda apagada hasta el S6 |
| D11 | PDF | **QuestPDF**: se escribe en C#, sin navegador en el servidor. Es gratis con ingresos anuales menores a 1 millón de dólares; arriba de eso, desde 999 dólares. El logotipo y los datos salen de una copia guardada al emitir |
| D12 | Archivos del SAT para sellar y validar | Copia fija en el repositorio (XSD y XSLT), sin leerlos del SAT al facturar. En noviembre uno dejó de estar disponible y rompió el sellado de quienes lo leían en línea |

## Preguntas para Dirección

Respondidas; las cuatro últimas, el 25 de diciembre.

- [x] ¿Se adelanta el sprint? Sí, empieza el 22 de diciembre.
- [x] ¿Quién cambia el precio de una partida al facturar? El del catálogo se propone, y cambiarlo exige «Cambiar precios».
- [x] ¿Se dan descuentos? Sí, por partida y sobre el total (RF-FAC-12), en porcentaje o en pesos. Se agregaron después del S3, con el permiso Cambiar precios; falta darles el suyo, «Dar descuentos».
- [x] ¿Se factura algo que no esté en el catálogo? No; primero se da de alta.
- [x] ¿Qué textos propios debe llevar el PDF (datos bancarios, condiciones de pago)? Observaciones, textos fijos y textos según la forma de
  cobro, configurables por empresa (RF-FAC-13). Se agregaron después del S3, en Configuración › Textos del PDF.

## Estados de la factura

```mermaid
stateDiagram-v2
    [*] --> Borrador
    Borrador --> PorTimbrar: Timbrar (toma folio, sella y guarda el XML)
    PorTimbrar --> PorTimbrar: falla de red (mismo XML)
    PorTimbrar --> Timbrada: el PAC regresa el UUID
    PorTimbrar --> Rechazada: el PAC dice qué está mal
    PorTimbrar --> Vencida: 72 horas sin respuesta
    Rechazada --> PorTimbrar: se corrige y se vuelve a sellar, con el mismo folio
    Vencida --> Timbrada: el PAC dice que sí la había timbrado
    Vencida --> PorTimbrar: confirmado que no se timbró, se emite con fecha nueva y el mismo folio
    Rechazada --> Descartada: con su motivo; conserva su folio
    Vencida --> Descartada: solo si se confirmó que no se timbró
    Timbrada --> [*]
    Descartada --> [*]
```

*Solo un rechazo explícito del PAC permite corregir. Una falla de red nunca: el CFDI podría existir ya.*

- Un borrador no tiene folio y se puede eliminar.
- **Más de 72 horas sin timbrar:** el SAT ya no acepta esa fecha. La factura pasa a «Vencida» y el Worker le pregunta al PAC, cada hora
  hasta que responda, si aquel XML se timbró. Solo si confirma que no, alguien con «Timbrar» puede emitirla otra vez.

## Plan día por día

| Día | Fecha | Trabajo | PR |
| --- | --- | --- | --- |
| 1 | mar 22 dic | Plan aprobado. Matriz de validaciones. Motor de impuestos: partida, resumen por tasa, totales, redondeo | 1 |
| 2 | mié 23 dic | Combinaciones de catálogos. Prueba corta: sellar un XML con un CSD de prueba | 1 |
| 3 | jue 24 dic | Módulo Facturación, permisos y tablas | 2 |
| 4 | lun 28 dic | Borradores | 2 |
| 5 | mar 29 dic | API de facturas y listado | 2 |
| 6 | mié 30 dic | Pantalla para capturar la factura | 2 |
| 7 | jue 31 dic | XML 4.0 y validación con el XSD | 3 |
| 8 | lun 4 ene | Cadena original, sello y emisión con folio | 3 |
| 9 | mar 5 ene | Tareas del Worker, `IProveedorTimbrado`, configuración del PAC y PAC simulado (se adelantó al 23 de diciembre) | 4a |
| 10 | mié 6 ene | Facturama (se adelantó al 23 de diciembre) y SW Sapien, con sus cuentas de pruebas | 4c y 4b |
| 11 | jue 7 ene | PDF y descargas | 5 |
| 12 | vie 8 ene | Recorrido completo, demo y retrospectiva | — |

No hay colchón dentro del sprint, pero quedan libres del 11 de enero al 5 de febrero antes del S4.

## Detalle por PR

### PR 1 · `feat/fiscal-motor-de-impuestos` — RF-FIS-02, RF-FIS-03, RF-FIS-04, RNF-EXA-01

- **`ICalculadoraDeImpuestos`** en `Zurqen.Fiscal.Contratos`: recibe partidas y regresa importes, impuestos por partida, resumen por
  impuesto, factor y tasa, y totales. Dominio puro, con `decimal`. La usarán igual las cotizaciones del S4.
- **Traslados** de IVA a 16 %, 8 %, 0 % y exento. **Retenciones** de ISR e IVA: el motor aplica las que se le piden, y nada las propone
  todavía (D7).
- **Una partida de menos de un centavo** se rechaza, porque el SAT exige una base mayor que cero.
- **`IReglasDelCfdi`**: claves vigentes en la fecha del CFDI; régimen y uso compatibles; PPD lleva la forma de pago 99 y PUE no; tasa
  del traslado en `c_TasaOCuota` y la de la retención dentro de su rango. Regresa todos los errores a la vez, cada uno en su campo.
- **Alta y edición de clientes**: el uso de CFDI que no se admite con el régimen se rechaza desde ahí. Un cliente que ya lo tenía
  mal no cambia; se pide corregirlo al editarlo o al facturarle.
- **Pruebas**: 3,000 documentos al azar dentro de los límites de redondeo del SAT. Falta el ejemplo numérico del despacho.
- **IVA de 8 %** (RF-FIS-05): se agregó después del S3. Exige el estímulo fronterizo de la empresa, una sucursal de esa frontera y una
  clave de producto que lo admita. Las tres se avisan antes de timbrar.

### PR 2 · `feat/facturacion-borradores` — RF-FAC-01

- Módulo Facturación (`Zurqen.Facturacion`), activable, que depende de Comercial. Esquema `facturacion`; alta en los dos hosts y en `migraciones.sh`.
- `VerFacturas`, `Timbrar` y `Cancelar` pasan del Núcleo a `PermisoDeFacturacion` con el mismo nombre, sin migrar datos.
  `Timbrar` incluye crear, editar y eliminar borradores. Una empresa sin Facturación activa deja de ver esos tres permisos en sus
  funciones; los ajustes que tenía se conservan y vuelven al activarla.
- Tablas `facturas`, `partidas_de_factura` e `impuestos_de_partida`, con RLS, `FORCE`, permisos y prueba de aislamiento.
- Copia al guardar: datos fiscales del cliente y de cada producto, con sus ids. Origen: módulo y documento, o desde cero.
- Con las propuestas de este plan mientras Dirección responde: solo productos del catálogo, sin descuentos, otro precio exige
  `CambiarPrecios` y un campo de observaciones (hasta 1,000 caracteres). Hasta 500 partidas, siempre en pesos.
- Sin retenciones: ninguna se propone hasta que las confirme el despacho (D7). El público en general se rechaza (D8).
- Avisos antes de timbrar: cliente sin datos fiscales o dado de baja, producto dado de baja, sucursal desactivada, sin CSD vigente.
  El domicilio completo no se exige, porque el CFDI solo lleva el código postal.
- Pantalla: Facturación › Facturas, con búsqueda y estado; captura de cliente, sucursal, serie, método y forma de pago, uso y
  partidas. Los totales los calcula el servidor al capturar. Quien solo tiene `VerFacturas` la consulta sin poder cambiarla.

### PR 3 · `feat/facturacion-xml-sellado` — RF-FAC-02

- Generador del XML 4.0 desde la copia guardada, no desde los catálogos vivos. `TasaOCuota` siempre con 6 decimales.
- Validación contra el XSD ya con el sello, que el XSD exige, y antes de guardar. Un error aquí es una falla nuestra: se registra,
  la factura sigue en borrador y su folio no se consume.
- Cadena original con el XSLT local (D12) y sello SHA-256 con `ISelladorConCsd` (D5).
- `Fecha` en la hora local del código postal de expedición, con el huso horario de `c_CodigoPostal`.
- `POST /facturas/{id}/timbrar`, con `Idempotency-Key`: valida todo, toma el folio al final, sella y guarda en una transacción.
  Con la misma clave regresa la factura ya emitida; con otra, 409. Si algo impide timbrarla, 422 con todos los motivos.
- Estado «Por timbrar», con folio: ya no se edita ni se elimina, y se busca por su folio. El XML sellado queda en
  `facturacion.comprobantes`, que la aplicación solo puede insertar y leer.
- El nombre fiscal de la empresa y el de los clientes ya no admiten `|` ni caracteres de control, igual que los productos.
- El botón «Timbrar» llega con el PR 4a: sin el Worker, la factura se quedaría «Por timbrar» para siempre.
- Pruebas: el sello se verifica con la llave pública del certificado; facturas en Tijuana y Cancún para la hora local; dos
  peticiones a la vez producen un solo folio.

### PR 4a · `feat/facturacion-timbrado` — RF-FAC-03, RF-FAC-04, RF-FAC-05, RF-FAC-10, RF-FAC-11

Todo el timbrado menos los PAC reales, con decisiones del 23 de diciembre.

- **Configurar el PAC** (Configuración › PAC): proveedor, ambiente y acceso, por empresa (D10). La contraseña o el token no se vuelven a
  mostrar. «Probar conexión» no timbra nada, y se puede guardar sin probar.
- **Cambiar de PAC o de ambiente**: un borrador usa el que esté configurado al oprimir «Timbrar»; lo que ya estaba por timbrar termina
  con el anterior, cuyas credenciales se conservan solo mientras haga falta.
- **Tarea del Worker**: recorre las empresas con Facturación activa (D4) y timbra lo pendiente. Dos Workers a la vez no mandan la misma
  factura. Sin respuesta, reintenta a los 30 segundos, 2, 10 y 30 minutos, y después cada hora hasta las 72 horas.
- **`IProveedorTimbrado`** distingue: timbrado (también si ya lo estaba), rechazado con su motivo, sin respuesta y problema con la cuenta
  (sin timbres o credenciales incorrectas). Lo último pausa el timbrado de esa cuenta, sin perder facturas, hasta que se guarden
  credenciales nuevas o alguien elija «Reintentar ahora».
- Al timbrar guarda UUID, sello y certificado del SAT, fecha y XML timbrado en `facturacion.timbres`, en la misma transacción que el
  cambio de estado, después de comprobar que el XML que regresa sea el que se mandó.
- Una factura timbrada no se modifica ni se borra: lo impiden el dominio y un trigger de la base. Las columnas de cancelación
  del S5 irán aparte.
- **Corregir un rechazo**: se cambia todo menos la serie y la sucursal, y conserva su folio. **Descartar** exige un motivo; la factura
  queda visible con su folio y ya no se timbra.
- **Pantalla**: «Timbrar» confirma cliente, RFC, total, forma de cobro y ambiente. El menú cuenta las facturas que necesitan atención
  (rechazadas, vencidas o detenidas por la cuenta del PAC) y el listado las filtra.
- **Desactivar Facturación** se niega mientras haya facturas por timbrar. El Núcleo le pregunta a cada módulo con
  `IRevisionAlDesactivar`, sin conocerlos.
- **PAC simulado**: solo existe en desarrollo y en las pruebas.
- Pruebas: se corta la conexión después de que el PAC timbró y queda un solo UUID; dos Workers a la vez; más de 72 horas.

### PR 4c · `feat/facturacion-facturama`

Se adelantó al 4b: la cuenta de Facturama llegó primero.

- Manda los datos en JSON; el sello lo pone Facturama con el CSD que la persona subió en su portal, así que con este PAC no hace falta
  el CSD en ZURQEN. Antes de cada intento revisa que la cuenta sea del RFC y del régimen de la empresa.
- Guarda el JSON exacto que mandó, junto al CFDI sin sello, y compara el XML que regresa con la factura: folio, fecha, lugar de
  expedición, RFC, partidas, impuestos y total. Si algo no coincide, no guarda el timbre y dice en qué.
- **Siempre** busca la factura (serie, folio, RFC y total) antes de mandarla, no solo si se perdió la respuesta: lo que
  contesta a una repetida no está en su documentación. Si no lo puede confirmar, no la manda. Tampoco da por rechazada una sin buscarla otra vez.
- Si el folio ya lo tiene otra factura en esa cuenta, se rechaza: conviene usar ahí series que no se usen para nada más.
- Facturama solo acepta series dadas de alta en una sucursal suya, que reconoce por su código postal. ZURQEN agrega la serie que falte
  (decidido el 23 de diciembre); el lugar de expedición lo agrega la persona en el portal, y si falta, la factura se rechaza y lo dice.
- Confirmado el 23 de diciembre en su ambiente de pruebas, timbrando desde ZURQEN:
  - a una repetida (mismo folio y fecha) contesta 208 con la factura y el UUID que ya tenía;
  - lo recién timbrado aparece de inmediato en el listado, y los intentos rechazados quedan como `invalid`, sin UUID;
  - respeta la fecha, y los importes con más de dos decimales cuadran con los nuestros;
  - el exento, la tasa cero, el objeto 01, «ISR» e «IVA RET» salen como se esperaba.
- Falta confirmar qué contesta a una cuenta sin folios. Las pruebas de CI usan un servidor simulado que contesta como el real.

### PR 4b · `feat/facturacion-sw-sapien`

Hecho el 25 de diciembre **sin cuenta**, con la documentación de SW, su colección de Postman y su SDK. Solo ofrece el ambiente de
pruebas hasta compararlo con el servicio real.

- Acceso con token sin vencimiento o con usuario y contraseña; con contraseña se pide un token en cada envío. «Probar conexión»
  consulta el saldo y no timbra.
- Repetir el mismo XML regresa el timbre original: SW contesta 307 con el CFDI ya timbrado.
- Solo es rechazo un código conocido que hable del comprobante. Sin timbres o con credenciales malas se detiene la cuenta; todo lo
  demás deja la factura en duda y se reintenta.
- **Vencidas:** SW solo busca por UUID, que no se conoce si se perdió la respuesta. ZURQEN le manda otra vez el mismo XML; si no
  regresa el timbre, la factura sigue vencida y no se puede emitir otra vez, porque no se sabe si la había timbrado.
- No se usa el SDK de SW: convierte una falla de red en un error más, y aquí hay que distinguirla de un rechazo.
- Los rechazos se muestran en español con su código y, si se conoce, el dato por corregir.
- Las pruebas de CI usan un servidor simulado (`SwDeMentira`). Lo que falta ver con la cuenta está en [Por comprobar](#por-comprobar).

### PR 5 · `feat/facturacion-pdf` — RF-FAC-06

- PDF desde el XML timbrado, con logotipo, partidas, impuestos, total con letra, sellos, cadena del timbre y código QR.
- En el ambiente de pruebas, la leyenda «SIN VALIDEZ FISCAL» cruza cada página y la pantalla también lo avisa.
- XML y PDF por `IAlmacenArchivos`; se descargan con `VerFacturas`. El XML también se guarda en la base, para que perder un
  archivo no sea perder el documento legal.
- Pruebas: el QR se lee y lleva los datos de la factura; una con muchas partidas ocupa varias páginas.
- Al emitir se guarda una copia del logotipo, con su huella como nombre: cambiarlo después no altera las facturas anteriores, y
  las que comparten logotipo comparten el archivo. Un logotipo dañado se omite, porque la factura vale igual sin él.
- El Worker guarda los dos archivos después de confirmar el timbre. Si falla, solo lo registra: la factura sigue timbrada. Al
  descargar, el XML sale siempre de la base y el PDF que falte se genera otra vez.
- El total del QR va como viene en el XML.

## Por comprobar

El sitio del SAT no respondió el 22 de diciembre. Con la matriz de validaciones que publican terceros
([CONTPAQi](https://conocimiento.blob.core.windows.net/conocimiento/2022/Comerciales/FacturaElectronica/CartasTecnicas/CT_FacturaElectronica_930/validaciones_para_el_cfdi_version_4_0_print.html),
[Gasmanager](https://www.gasmanager.com/docs/cfdi_4_0/matriz-de-errores-cfdi-4_0.html)) quedó resuelto, a falta de verlo en el sandbox:

- [x] Redondeo (D6): cada resumen por impuesto y tasa es el redondeo de la suma de las partidas, y cada importe debe caer entre un
  límite inferior y uno superior. La matriz no trae la fórmula de los límites: la que usan las pruebas es la conocida de la guía
  de llenado, y falta verla en la guía misma.
- [x] PPD exige la forma de pago 99. La matriz no prohíbe 99 con PUE; ZURQEN sí, porque de contado ya se sabe cómo se paga.
- [x] `XAXX010101000` lleva el régimen 616 y el código postal de expedición. `InformacionGlobal` va cuando el nombre es
  `PUBLICO EN GENERAL` (D8).

Sigue **sin confirmar en una fuente oficial**:

- [ ] Contenido obligatorio de la representación impresa y parámetros del QR. La dirección y el orden de los parámetros salen de
  [un tercero](https://cryptosys.net/firmasat/qrcode-for-cfdi.html), que se contradice en el formato del total. Faltan también el
  tamaño mínimo del QR y el orden de la cadena original del timbre. Se comprueba al leer el QR de una factura real en el S6.
- [ ] De la factura global (RF-FAC-14), con la guía de llenado del SAT, que no respondió el 25 de diciembre, o con el despacho:
  - la clave `01010101`, la unidad `ACT`, la descripción "Venta" y que el año pueda ser el anterior. Lo demás (`S01`, 616,
    `PUBLICO EN GENERAL`, periodicidades 01 a 04) sale de la [documentación de Facturama](https://facturama.mx/docs/en/cfdi40/global-invoice.md);
  - la forma de pago: la de la venta de mayor importe, según fuentes de terceros que no coinciden entre sí;
  - el plazo para emitirla: ZURQEN no lo exige;
  - el IVA de 8 %: el catálogo dice que `01010101` no admite el estímulo fronterizo, así que ZURQEN no deja timbrarla;
  - cómo la recibe Facturama: `GlobalInformation` solo se probó con el servidor simulado.
- [ ] Qué licencia de QuestPDF toca en una instalación dedicada: sus
  [términos](https://questpdf.com/license/) cuentan los ingresos de quien recibe el beneficio principal, que puede ser el cliente.
- [x] Que .NET ejecute el XSLT del SAT sin cambios: sí. El sitio del SAT respondió el 23 de diciembre y la copia quedó en el repositorio.
- [ ] El huso de la frontera de Chihuahua. `c_CodigoPostal` trae -7 en verano y -6 en invierno, al revés de la hora de Ciudad Juárez;
  ZURQEN los intercambia. Falta ver en el sandbox si el PAC valida con el dato del catálogo, y qué pasa con Ojinaga, que usa la
  hora del centro. Hasta marzo la hora de ZURQEN sería anterior a la del catálogo, nunca futura.
- [ ] La unidad `Dx` del catálogo en Excel es `DX` en el XSD: una partida con ella no se podría timbrar.
- [ ] Objetos de impuesto que admite el catálogo; hoy ZURQEN acepta 01 a 04.
- [ ] De SW, con su cuenta de pruebas y antes de ofrecer producción:
  - que el CFDI regrese sin más cambio que el timbre, y que a uno repetido conteste 307 con su XML;
  - si revisa el timbre repetido **antes** que lo demás. Si no, un CSD revocado o un cambio en las listas del SAT entre dos intentos
    haría pasar por rechazada una factura ya timbrada;
  - qué contesta a una repetida después de 72 horas. Si es el timbre original, las vencidas se pueden confirmar;
  - los códigos HTTP y los mensajes de una cuenta sin timbres, un token revocado y un código postal equivocado. Visto el 25 de
    diciembre con credenciales inventadas: un token malo es 401 con `AU4000`, y una contraseña mala, 400 con `AU2000`;
  - el precio por timbre, la duración del ambiente de pruebas y si hay que firmar un manifiesto.

Confirmado en fuentes de terceros: no se anunció otra versión del CFDI para 2027 y las tasas de IVA e ISR no cambian
([SW, 18 de noviembre](https://developers.sw.com.mx/knowledge-base/18-noviembre-2026-puntos-importantes-para-cfdi-del-paquete-fiscal-2027/));
`TasaOCuota` lleva 6 decimales en las retenciones, salvo una excepción para RESICO
([SW, 19 de noviembre](https://developers.sw.com.mx/knowledge-base/19-noviembre-2026-precision-en-la-validacion-del-atributo-tasaocuota/));
el plazo es de 72 horas ([códigos de error](https://developers.sw.com.mx/knowledge-base/listado-de-codigos-de-errores/));
qué pasa al repetir un XML ([SW](https://developers.sw.com.mx/knowledge-base/stamp-v4-customid/));
la falla del archivo del SAT ([SW, 25 de noviembre](https://developers.sw.com.mx/knowledge-base/25-noviembre-2026-importante-error-en-xslt-de-la-cadena-original-servicio-sat/));
cómo trabajan [Facturama](https://facturama.mx/docs/es/guias/primera-factura) y [Finkok](https://www.finkok.com/ondemand.html);
qué contesta SW ([códigos](https://developers.sw.com.mx/knowledge-base/listado-de-codigos-de-errores/),
[repetidos](https://developers.sw.com.mx/knowledge-base/timbradov4-customid/),
[Postman](https://documenter.getpostman.com/view/23720084/2sBXcDF1XQ), [SDK](https://github.com/swsapiendev/SW-sdk-NetStandard)),
que calcula las 72 horas con el huso del lugar de expedición;
y la [licencia de QuestPDF](https://questpdf.com/pricing.html). La retención de 1.25 % viene de
[blogs contables](https://siemprealdia.co/mexico/fiscal/retencion-del-isr-en-el-resico/) y el 25 de diciembre se confirmó en el artículo 113-J
de la Ley del ISR ([reglas](../diseno.md#retenciones-al-facturar)); falta que el despacho la valide.

## Lista de verificación de cada PR

La misma del [S2](s2-datos-para-facturar.md#lista-de-verificación-de-cada-pr), y además:

- [ ] Ningún CSD, contraseña ni credencial del PAC en el repositorio, en registros o en la bitácora.
- [ ] Los totales coinciden entre la pantalla, el XML y el PDF.

## Demo del viernes 8 de enero

Antes de empezar, en la computadora de la demo:

- La llave maestra (`Zurqen:LlaveMaestra:Valor` en user-secrets), los catálogos del SAT importados, y la API y el **Worker** corriendo:
  sin él, la factura se queda «Por timbrar».
- Una empresa con sus datos fiscales, y una persona de Dirección, una de Administración y una de Ventas. Dirección, con su segundo
  factor a la mano.
- Dos clientes con datos fiscales (persona física y persona moral), uno sin ellos y un producto con IVA.

1. Dirección activa Facturación. Una persona de Ventas no la ve en el menú. En Configuración › Facturación, Dirección sube el CSD,
   crea una serie de facturas y elige el PAC.
2. Administración factura de contado a una persona física y la timbra; aparece el UUID.
3. Factura a crédito a una persona moral. Si la empresa es persona física en RESICO, se propone la retención de ISR de 1.25 % y se
   puede quitar (RF-FIS-03).
4. Intenta facturar a un cliente sin datos fiscales y con un uso que su régimen no admite; se le explica qué corregir.
5. Con un código postal equivocado, el PAC rechaza; se corrige y se timbra con el mismo folio.
6. Se corta la red al timbrar; al volver, la factura tiene un solo UUID.
7. Descarga el XML y el PDF y lee el QR con el teléfono.
8. Cambia el precio del producto y la factura no cambia.

## Riesgos y qué se recorta

| Riesgo | Mitigación |
| --- | --- |
| La cuenta de pruebas del PAC no llega a tiempo | PRs 1 a 3 primero; PAC simulado con todas sus respuestas; el sprint no se da por cerrado sin timbrar en el real |
| Retenciones sin confirmar | El motor las admite apagadas; sin regla confirmada no se pasa a producción |
| El XSLT del SAT no corre en .NET | Se prueba el día 1. Si falla, se escribe la cadena en C# y se compara con ejemplos oficiales |
| El PAC timbra, pero la respuesta se pierde | D2: mismo XML, mismo timbre. Es la prueba más importante del sprint |
| Doce días sin holgura | Se recorta en el orden de abajo |

Si falta tiempo se recorta, en este orden: (1) diseño del PDF: queda sencillo, con lo obligatorio; (2) búsqueda en el listado de
facturas; (3) traducir los rechazos poco comunes del PAC: se muestra su texto original. No se recortan el timbrado sin
duplicados, la inmutabilidad ni las pruebas de cálculo.

## Lo que el S3 deja listo

- S4: el motor de cálculo para cotizaciones, el saldo inicial de cada factura PPD, y el sellado y timbrado para el complemento
  de pagos.
- S5: el PAC detrás de una interfaz, a la que se agrega la cancelación, y tareas del Worker por empresa.
- S6: las facturas timbradas, que Impuestos lee para el estimado.
