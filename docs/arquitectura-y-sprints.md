# Arquitectura y plan de sprints

> Parte del documento de diseño del 15 de diciembre de 2026 y se actualiza con cada PR que cambia un requisito o una
> decisión. Índice: [docs/](README.md).

15 de diciembre de 2026 · Alexis Barron Luna

## Arquitectura

ZURQEN es un monolito modular: un solo despliegue con módulos que no comparten tablas ni código interno y que cada
empresa activa según su negocio (ver [Módulos activables](#módulos-activables)). Hoy se planean seis; punto de venta,
pedidos, almacenes y RRHH llegarán después de la V2 con la misma forma. Si un módulo necesita escalar aparte, se separa
como servicio sin reescribir a los demás.

```mermaid
flowchart TB
    subgraph hosts [Hosts: solo componen módulos]
        api["Zurqen.Api"]
        worker["Zurqen.Worker"]
    end
    subgraph negocio [Módulos de negocio]
        comercial["Comercial"]
        facturacion["Facturación"]
        impuestos["Impuestos"]
        contabilidad["Contabilidad (V2)"]
        futuros["Futuros: punto de venta,<br/>pedidos, almacenes, RRHH"]
    end
    subgraph base [Base compartida]
        nucleo["Núcleo"]
        fiscal["Fiscal"]
    end
    hosts -->|componen| negocio
    facturacion -->|"lee por Contratos"| comercial
    facturacion -.->|"eventos (outbox)"| impuestos
    facturacion -.->|"eventos (outbox)"| contabilidad
    nucleo -.->|ModuloActivado| impuestos
    negocio --> base
```

*Los módulos solo se hablan por contratos y eventos. Líneas continuas: dependencias y consultas síncronas; punteadas: eventos de integración.*

Facturación lee clientes, productos y cotizaciones por contrato, y avisa con eventos a Impuestos y, en la V2, a Contabilidad. Si un consumidor falla, la factura ya timbrada no se pierde y el evento se reintenta. Impuestos es un módulo propio porque sus reglas (RESICO, IVA, calendario de obligaciones) cambian con la ley y no con la forma de facturar.

**Reglas de dependencia** (se verifican con pruebas de arquitectura en CI)

1. Un módulo solo puede referenciar el proyecto `Contratos` de otro módulo, nunca su implementación ni sus tablas.
2. Consultas entre módulos: síncronas, por interfaces publicadas en `Contratos`.
3. Efectos en otro módulo: eventos de integración guardados en una tabla outbox en la misma transacción del cambio; el Worker los entrega con reintentos y cada consumidor es idempotente.
4. Fiscal y Núcleo forman la base compartida: cualquier módulo los usa y ellos no dependen de ninguno.
5. Los hosts (Api y Worker) solo componen módulos; no tienen lógica de negocio.

**Eventos de integración**

| Evento | Publica | Consume | Efecto |
| --- | --- | --- | --- |
| `CfdiTimbrado` | Facturación | Impuestos; Contabilidad (V2) | Un PUE suma al ingreso cobrado del mes; en la V2, póliza de venta |
| `CfdiCancelado` | Facturación | Impuestos; Contabilidad (V2) | Se recalcula el estimado del mes; en la V2, póliza de reversa |
| `PagoRegistrado` | Facturación | Impuestos; Contabilidad (V2) | El cobro de un PPD suma al ingreso e IVA cobrados; en la V2, póliza de cobro |
| `CfdiRecibidoDescargado` | Facturación | Impuestos; Contabilidad (V2) | El IVA del gasto se considera acreditable al pagarse; en la V2, póliza de gasto |
| `ModuloActivado` | Núcleo | El módulo activado | Prepara los datos iniciales de la empresa: Impuestos carga el calendario de obligaciones; en la V2, Contabilidad el catálogo de cuentas base. Reemplaza a `EmpresaCreada`, porque una empresa nueva nace sin esos módulos |

Todo consumidor ignora los eventos de una empresa que no tiene activo su módulo; si lo activa después, `ModuloActivado`
le da la oportunidad de ponerse al día.

## Módulos activables

Decisión del 17 de diciembre de 2026 (RF-NUC-13, RNF-MAN-03). Activar un módulo es un dato de la empresa, no un cambio
de esquema: todos los módulos se compilan con la plataforma y sus migraciones se aplican siempre, así que el esquema es
el mismo para todas las empresas y `migraciones.sh` no depende de qué activó cada una.

- **Manifiesto.** `IModulo` agrega la clave del módulo (la de su ruta), nombre y descripción para la pantalla, las
  claves de los módulos de los que depende, sus permisos y lo que aporta a las plantillas de funciones. Núcleo y
  Fiscal se marcan como base (siempre activos). Una prueba de arquitectura verifica que las dependencias del manifiesto
  coincidan con las referencias a `Contratos`.
- **Activación.** `nucleo.modulos_de_empresa` (`empresa_id`, clave, activo, fechas), con RLS como toda tabla de
  negocio. Los casos de uso de activar y desactivar validan dependencias, registran en la bitácora y publican
  `ModuloActivado`. Exigen el permiso `AdministrarModulos`, candado de Dirección.
- **API.** Cada grupo de rutas `/api/v1/<modulo>` exige la política `ModuloActivo:<clave>`, que se evalúa en cada
  petición como los permisos; sin el módulo activo responde 403 con ProblemDetails ("El módulo Facturación no está
  activo en esta empresa"). Los módulos base no la llevan.
- **Permisos por módulo.** Cada módulo declara sus permisos en su proyecto `Contratos` y el Núcleo arma el catálogo y
  las plantillas con lo que publican los manifiestos, sin conocer a ningún módulo. Los nombres de permiso son únicos en
  toda la plataforma (lo verifica una prueba) y en la base siguen guardándose por nombre, así que mover un permiso de
  módulo no migra datos. Los permisos de módulos inactivos no aparecen en Funciones ni se conceden.
- **Worker.** Las tareas por empresa (timbrado, descarga del SAT, recordatorios) recorren solo las empresas con su
  módulo activo; los consumidores de eventos hacen la misma revisión.
- **Frontend.** Cada `frontend/src/modulos/<modulo>/` exporta un manifiesto con su clave, rutas y entradas de menú.
  `GET /api/v1/nucleo/sesion` regresa los módulos activos de la empresa y la app solo monta esos; Configuración ›
  Módulos los activa y desactiva.
- **Módulos contratados.** En el SaaS se cobra por paquetes de módulos más módulos adicionales (RF-NUC-16). Activar
  pregunta a `IModulosContratados` si la empresa puede usar ese módulo; en una instalación dedicada la implementación
  responde que todos, y la de la compartida (con paquetes, adicionales y cobro) se construye al vender como SaaS. Si un
  cliente deja de pagar un módulo, se desactiva sin borrar datos, como cualquier desactivación.
- **Fuera de alcance por ahora:** módulos de terceros, carga de código en tiempo de ejecución y la administración de
  paquetes y cobros.

**Sucursales** (RF-NUC-14). Viven en el Núcleo (`nucleo.sucursales`, con RLS por empresa). La empresa sigue siendo el
único límite de RLS: la sucursal es una columna operativa (`sucursal_id`) en lo que pertenece a una sucursal, como las
series y, después, almacenes y cajas. `IConsultaSucursales` en `Zurqen.Nucleo.Contratos` da a los demás módulos el
código postal de expedición. Limitar personas a sucursales (RF-NUC-15) se construye con el primer módulo que opere por
sucursal: la membresía guarda sus sucursales y el modo. En "solo operar", los casos de uso que crean o cambian algo de
una sucursal revisan que esté entre las de la persona; en "tampoco ver", además, las consultas de los módulos filtran por
esas sucursales. Sigue sin ser RLS, porque la empresa es el único límite de aislamiento.

## Crecimiento del catálogo, las ventas y los almacenes

Decisión del 22 de diciembre de 2026. Nada de esto se construye en la V1: son las reglas que deben respetar el S3 y el S4
para que las variantes, el punto de venta y los almacenes lleguen sin rehacer lo anterior. Los nombres de tablas y eventos
son tentativos.

**Regla general.** `comercial.productos` solo lleva lo necesario para vender y facturar. Cada módulo guarda lo suyo en sus
tablas, por id y sin llave foránea.

**Lo que se respeta desde ahora**

- **Copia en el documento (S3 y S4).** Cada partida guarda el id del producto y una copia de descripción, claves, unidad,
  precio, objeto de impuesto e impuestos. Cambiar o dar de baja el producto no altera lo ya emitido.
- **Origen de la factura (S3).** La factura guarda de qué módulo y documento viene, o que se creó desde cero.
- **Partida y producto no son lo mismo (S4).** Ningún contrato supone que una partida equivale siempre a un solo producto.

**Variantes** (talla, color…)

- Cada variante es un producto completo, con su id; un **modelo** («Playera polo») las agrupa. Un producto sin variantes no
  tiene modelo.
- La **partida** es lo que ve el cliente y va al CFDI: 30 playeras polo a $150. Su **desglose** dice qué variantes la forman
  (10 CH azul, 12 M azul, 8 G negra) y es lo que sale del almacén. Sin variantes no hay desglose.
- El desglose se captura en una cuadrícula. Se puede cotizar el modelo con las variantes por definir, pero antes de entregar
  el desglose debe estar completo y sumar la cantidad de la partida.
- Una partida solo agrupa variantes con el mismo precio, claves, unidad e impuestos. Si la XXL cuesta más, va en otra.
- La factura hereda las partidas de la cotización, sin reagruparlas, para que el redondeo no cambie los totales. El desglose
  va en la descripción del concepto.

**Facturación de las ventas de otros módulos**

- Solo Facturación crea CFDI, individuales o globales. Punto de venta cobra y genera tickets.
- Al cobrar, el módulo que vende escribe en el outbox un evento definido en `Zurqen.Facturacion.Contratos`
  (`VentaPorFacturar`) y Facturación agrega la venta a **Ventas por facturar**. El evento es de Facturación, no de quien
  vende, para que un módulo nuevo (Pedidos, por ejemplo) no la obligue a cambiar ni a referenciarlo.
- La factura individual se pide desde el ticket o desde Facturación, con el mismo caso de uso. Lo que nadie pidió facturar
  entra en la factura global del periodo, por sucursal.
- Una venta está en una sola factura vigente. El módulo que vendió se entera por `CfdiTimbrado` y `CfdiCancelado`.
- Punto de venta depende de Comercial y de Facturación.

**Almacenes y suministros**

- Un suministro es lo que la empresa compra para usar y no para vender: empaques, papelería, materia prima. No va en
  `comercial.productos`, que exige precio de venta e impuestos.
- Almacenes tiene sus propios **artículos**: todo lo que se guarda y se cuenta. Si también se vende, el artículo se liga a su
  producto; con variantes, uno por variante.
- Existencias, series, lotes, costos y equivalencias (caja y pieza) son del artículo, no del producto. El costo sale de los
  movimientos; no es un campo fijo.
- **Entradas** por Compras, ligadas al CFDI del proveedor descargado del SAT (RF-FAC-09). **Salidas** por venta, consumo interno
  (con su área o sucursal), merma o receta: vender un café descuenta grano, vaso y tapa.
- Lo que no se controla en existencias queda solo como gasto.

**Por resolver al diseñar cada módulo**

- Con el despacho, sobre la factura global (ya construida, con ventas capturadas o importadas): plazos y periodicidad, y qué hacer cuando un cliente pide factura de un ticket
  que ya está en una global.
- Cómo descuenta Almacenes lo vendido si está activo, sin que Punto de venta lo exija: hoy todas las dependencias del
  manifiesto son obligatorias.
- Con existencias, qué impide cambiar la unidad de un producto o darlo de baja.

## Estructura de la solución

Cada módulo es un solo proyecto .NET con carpetas por capa, más un proyecto `Contratos` pequeño que es lo único que otros módulos pueden referenciar. Para un equipo chico, cuatro proyectos por módulo serían burocracia; las capas se hacen cumplir con pruebas de arquitectura.

```
backend/
  src/
    Zurqen.Api/                  Host HTTP: composición, autenticación, middleware
    Zurqen.Worker/               Host de tareas: outbox, timbrado, descarga SAT, recordatorios
    Compartido/Zurqen.Compartido/  Clases base (Entidad, Resultado, IManejador, Pagina, RLS, transacción); no es módulo
    Modulos/
      Nucleo/                    Empresas, sucursales, módulos activos, usuarios, funciones, series, CSD, e.firma, bitácora
        Zurqen.Nucleo/
        Zurqen.Nucleo.Contratos/
      Fiscal/Zurqen.Fiscal/      Catálogos SAT y motor de cálculo de impuestos
      Comercial/                 Clientes, productos, cotizaciones
        Zurqen.Comercial/
        Zurqen.Comercial.Contratos/
      Facturacion/               CFDI 4.0, timbrado, cancelación, pagos, CFDI recibidos
        Zurqen.Facturacion/
        Zurqen.Facturacion.Contratos/
      Impuestos/                 Estimados ISR/IVA, obligaciones, recordatorios, pagos, alertas
        Zurqen.Impuestos/
        Zurqen.Impuestos.Contratos/
      Contabilidad/              (V2) Cuentas, pólizas, reportes, XML SAT
        Zurqen.Contabilidad/
        Zurqen.Contabilidad.Contratos/
      <Futuro>/                  Punto de venta, pedidos, almacenes, RRHH: misma forma
        Zurqen.<Futuro>/
        Zurqen.<Futuro>.Contratos/
  tests/
    Zurqen.<Modulo>.Tests/       Unitarias de dominio + integración con PostgreSQL real
    Zurqen.Arquitectura.Tests/   Reglas de dependencia entre módulos y capas

Dentro de cada módulo:
  Dominio/          Entidades, reglas e invariantes. Sin EF Core ni ASP.NET.
  Aplicacion/       Casos de uso (comandos y consultas), validación, eventos que publica
  Infraestructura/  DbContext del módulo, configuración EF, migraciones, clientes externos
  Endpoints/        Rutas Minimal API del módulo (/api/v1/<modulo>/...)
```

```
frontend/src/
  compartido/       Componentes UI, cliente API generado desde OpenAPI, autenticación, formato es-MX
  modulos/
    comercial/      paginas/, componentes/, api/ (consultas de TanStack Query)
    facturacion/
    impuestos/
    contabilidad/   (V2)
    configuracion/  Empresa, sucursales, módulos, usuarios, funciones y permisos, bitácora, series, CSD, e.firma
    inicio/         Pantalla de inicio
  pruebas/          Ayudas de Vitest compartidas
  App.tsx           Rutas y layout
```

Desde el Sprint 1 el Núcleo vive en `Modulos/Nucleo`, con sus tablas en el esquema `nucleo` y su historial de migraciones en `nucleo.__ef_migraciones`; cada módulo nuevo tendrá su propio esquema e historial, y se migra con `backend/herramientas/migraciones.sh`. `Zurqen.Compartido` lleva las clases base que usan todos los módulos; las pruebas de arquitectura lo permiten a todos y le prohíben referenciar módulos.

**Pendiente:** la tabla outbox y su entrega en el Worker se construyen con el primer evento que tenga consumidor (`ModuloActivado` o `CfdiTimbrado` hacia Impuestos). La activación de módulos del S2 no espera al outbox: los módulos que se activan en la V1 antes del S6 (Comercial, Facturación) no preparan datos iniciales, así que `ModuloActivado` se publica desde que Impuestos lo consume. Hasta entonces, el Worker solo compone módulos y ejecuta comandos de consola.

**Bitácora (S1, PR 5; todo movimiento desde el PR 8):** cada caso de uso que cambia datos registra el movimiento con `IBitacora.Registrar` de `Zurqen.Nucleo.Contratos`, antes de guardar el cambio; quién, desde qué IP y cuándo salen del contexto de la petición. El registro se agrega al `NucleoDbContext`, así que se guarda en la misma transacción que el cambio, también cuando este es de otro módulo (ver Transacción compartida). Los datos de `antes` y `despues` que lleven secretos se pasan como tipos con nombre y esas propiedades se marcan con `[Secreto]`.

**Transacción compartida (S2, PR 6; D4):** los DbContexts de una petición usan la misma conexión y la misma transacción, aunque sean de módulos distintos. Cada módulo registra el suyo con `AgregarContexto` y lo hereda de `ContextoDeModulo`; `IUnidadDeTrabajo` guarda todos y confirma una sola vez. Así, el folio y el registro de la bitácora (Núcleo) se confirman o se revierten junto con el documento del módulo que los pidió. No cambia las reglas de dependencia: un módulo sigue sin ver las tablas de otro, y los efectos en otro módulo siguen yendo por eventos.

**Folios (S2, PR 6; RF-NUC-09):** quien emite un documento llama `IFoliador.TomarSiguienteAsync` (`Zurqen.Nucleo.Contratos`) ya con el documento validado y después guarda. El folio avanza con un `UPDATE … RETURNING`, que bloquea la serie hasta confirmar: dos documentos nunca reciben el mismo folio, y uno que no se guarda no deja hueco.

**Secretos en la base (S2, PR 5; RNF-SEG-03):** el CSD, la e.firma y sus contraseñas se guardan con `ICifradorDeSecretos` (`Zurqen.Compartido`): cada secreto se cifra con AES-256-GCM y su propia llave de datos, y esta se cifra con la llave maestra de `IProveedorLlaves`. La fila guarda la versión de la llave maestra. La llave maestra vive en archivos del servidor, fuera de la base y de sus respaldos: quien obtenga un respaldo de la base no puede abrir los certificados, y quien pierda la llave tiene que volver a subirlos.

## Convenciones técnicas

Estas reglas aplican a todo módulo desde el Sprint 1; una regla que se rompe se discute en la retro, no se ignora en silencio.

| Tema | Regla |
| --- | --- |
| Dinero | `decimal` en C#; `numeric(18,6)` para precios unitarios y `numeric(18,2)` para importes. En JSON los montos viajan como texto (`"1234.50"`) para que JavaScript no los redondee. Solo el servidor calcula totales; la interfaz muestra una vista previa. |
| Impuestos | Un solo motor de cálculo en `Zurqen.Fiscal`, usado por cotización y por CFDI, con las reglas de redondeo del Anexo 20. Cada regla tiene pruebas con casos reales. |
| Fechas | `timestamptz` en UTC para auditoría. La fecha del CFDI es la hora local del lugar de expedición, calculada desde el código postal de expedición de la sucursal (RF-NUC-14). |
| Identificadores | UUID v7 en todas las tablas. Los folios se toman de la serie con bloqueo de fila (`IFoliador`), sin huecos ni duplicados. |
| Datos | Una base, un esquema por módulo (`nucleo`, `fiscal`, `comercial`, `facturacion`, `impuestos`, `contabilidad`), un DbContext y sus propias migraciones por módulo. Toda tabla de negocio con `empresa_id` y RLS. Un módulo nunca consulta tablas de otro. Excepción (S2, D3): los catálogos del SAT en `fiscal` son globales, sin `empresa_id` ni RLS; `zurqen_app` solo los lee y los escribe el comando `importar-catalogos` con el rol `zurqen_catalogos`. Los demás módulos los consultan por `ICatalogosSat` (`Zurqen.Compartido`). |
| API | REST en `/api/v1/<modulo>/<recurso>`, errores con ProblemDetails (RFC 9457), paginación por cursor, enums como texto. Las operaciones que no deben repetirse (timbrar, registrar pago) exigen el encabezado `Idempotency-Key`. |
| Contrato frontend | El cliente TypeScript se genera desde `/openapi/v1.json` en cada build; nadie escribe tipos de la API a mano. |
| Validación | Errores de entrada y de reglas de negocio regresan como resultado (400/409/422), no como excepción. Las excepciones son para fallas inesperadas. |
| Pruebas | Dominio: unitarias. Persistencia y RLS: integración con PostgreSQL real. Arquitectura: NetArchTest. CFDI: validación contra XSD del SAT y sandbox del PAC. Flujos críticos de punta a punta: Playwright (todavía sin configurar). Mínimo en CI (RNF-MAN-02): 80 % de cobertura de líneas y ramas, y 80 % de mutantes detectados (Stryker.NET y StrykerJS). En cada PR solo se muta lo que cambió respecto de su base; cada semana se muta todo el código. |
| Git | Trunk-based: ramas cortas `feat/<modulo>-<tema>` o `fix/...`, PR con autorrevisión y CI en verde para entrar a `main`. Mensajes de commit en español, en imperativo. |
| CI | Por PR: build, pruebas, lint y migraciones contra una base vacía. En `main`: despliegue al servidor propio tras aprobar el sprint. |
| Secretos | Nunca en el repositorio. Local: `dotnet user-secrets`. Servidor propio: variables de entorno del servicio, legibles solo por su usuario. Nube: gestor de secretos. |

## Proceso de trabajo

Un desarrollador de tiempo completo trabaja en sprints de 2 semanas; cada sprint termina con algo que la empresa puede usar en el navegador.

**Ceremonias**

- Planeación: lunes de inicio, 45 minutos con Dirección, para elegir del backlog lo que cumple la Definition of Ready.
- Revisión con demo: viernes de cierre, con Dirección. En los sprints de facturación e impuestos se consulta al despacho sobre las reglas fiscales.
- Retrospectiva: 15 minutos después de la revisión.

**Roles**

- Dirección (Product Owner): prioriza el backlog y acepta o rechaza lo entregado.
- Desarrollador: entrega cada historia de la base de datos a la pantalla.
- Despacho externo: consulta para reglas fiscales (retenciones, obligaciones y estimados); su papel dentro de ZURQEN está por definir.

**Definition of Ready**

- Historia con criterio de aceptación verificable.
- Reglas fiscales confirmadas por el despacho cuando aplica, con un ejemplo numérico.
- Preguntas abiertas que la bloquean, resueltas.

**Definition of Done**

- PR con CI en verde y autorrevisión con lista de verificación (no hay segundo desarrollador que revise).
- Pruebas de dominio e integración para la regla nueva; RLS y prueba de aislamiento en cada tabla nueva.
- Cobertura y puntaje de mutación de al menos 80 % (RNF-MAN-02).
- Probado en el navegador; endpoints documentados en OpenAPI.
- Demostrado en la revisión y aceptado por Dirección.

## Calendario

Un solo desarrollador avanza un módulo a la vez, en el orden que pidió el negocio: primero facturar e impuestos, después contabilidad.

```mermaid
gantt
    title Calendario de sprints 2026–2027
    dateFormat YYYY-MM-DD
    axisFormat %d %b
    section V1 · Facturar e impuestos
    S1 Acceso seguro              :2026-12-15, 2026-12-17
    S2 Datos para facturar        :2026-12-18, 2026-12-22
    S3 Primera factura timbrada   :2026-12-22, 2027-01-08
    Colchón antes del S4          :crit, 2027-01-11, 2027-02-05
    S4 Crédito y cotización       :2027-02-08, 2027-02-19
    S5 Cancelación, gastos, pagos :2027-02-22, 2027-03-05
    Colchón antes del S6          :crit, 2027-03-08, 2027-03-12
    S6 Estimados y salida         :2027-03-15, 2027-03-26
    Salida de la V1               :milestone, 2027-03-26, 0d
    section V2 · Contabilidad y reportes
    S7 Base contable              :2027-03-29, 2027-04-09
    S8 Contabilidad automática    :2027-04-12, 2027-04-23
    S9 Cómo va el negocio         :2027-04-26, 2027-05-07
    S10 Reportes contables        :2027-05-10, 2027-05-21
    S11 SAT y cierres             :2027-05-24, 2027-06-04
    S12 Estabilización            :2027-06-07, 2027-06-18
    Salida de la V2               :milestone, 2027-06-18, 0d
```

*Facturar en marzo de 2027; contabilidad en junio.*

La V1 sale el 26 de marzo de 2027, dentro de la meta de facturar en 1 a 3 meses; la V2 sale el 18 de junio. Anticipos, facturas recurrentes, apps de escritorio y móviles, nube y SaaS se planean después de la V2.

**Ajuste del 16 de diciembre de 2026.** El S1 empezó el 15 de diciembre, apenas cerrado el diseño, y cierra el 23, unas tres
semanas antes del calendario original. La fecha de la V1 no cambia: el S2 empieza al terminar el S1, y el tiempo ganado
queda como dos colchones antes de los sprints de más riesgo: del 12 al 22 de enero antes del S3 (PAC y timbrado) y del
8 al 12 de marzo antes del S6 (reglas fiscales y salida). El S3 se adelanta una semana, así que el PAC se elige y su
sandbox se contrata antes del 25 de enero. Las fechas suponen trabajar del 28 al 31 de diciembre; si hay vacaciones, el
S2 se recorre y lo absorbe el primer colchón. Los feriados del 1 de febrero y el 15 de marzo salen de los colchones.
**Ajuste del 17 de diciembre de 2026.** ZURQEN pasa a ser una plataforma de módulos activables con sucursales
(RF-NUC-13, RF-NUC-14). Eso entra al S2, antes de crear Fiscal y Comercial, para que esos módulos nazcan activables y
las series nazcan por sucursal; corregirlos después costaría más. El S2 crece unos 7 días hábiles y termina el 20 de
enero; el colchón antes del S3 queda en el 21 y 22 de enero. El nombre de usuario para instalaciones dedicadas
(RF-NUC-12, S1 · PR 12), que estaba en ese colchón, pasa al colchón antes del S6: solo hace falta al instalar el
servidor. La fecha de la V1 no cambia, pero ya no queda holgura antes del S3: elegir el PAC y probar su sandbox se hace
en paralelo durante el S2.

**Ajuste del 22 de diciembre de 2026.** El S2 terminó de escribirse el 22 de diciembre y el S3 empieza ese día: va hasta el 8 de
enero ([plan del S3](sprints/s3-primera-factura.md)). El tiempo ganado queda como un solo colchón, del 11 de enero al 5 de
febrero, antes del S4: absorbe lo que el S3 espera de fuera (la cuenta de pruebas del PAC y las reglas del despacho). El S4 en
adelante y la fecha de la V1 no cambian. El outbox de eventos se construye en el S6, con su primer consumidor.

**Ajuste del 25 de diciembre de 2026.** Dirección agregó a la V1 descuentos, textos configurables en el PDF, retenciones propuestas,
validación del IVA de 8 % y factura global (RF-FIS-03 y 05, RF-FAC-12 a 15). El código del S3
terminó ese mismo día, dos semanas antes de lo planeado, así que se construye desde ya y ningún sprint se mueve:

| Hasta | Trabajo | Qué necesita |
| --- | --- | --- |
| 28 dic | Retenciones (RF-FIS-03): construidas el 25 de diciembre | El despacho las valida antes de facturar de verdad a personas morales |
| 29 dic | IVA de 8 % (RF-FIS-05): construido el 25 de diciembre | Nada |
| 30 dic | Descuentos (RF-FAC-12), antes del S4, porque cambian el motor que usará la cotización: construido el 25 de diciembre | Nada |
| 31 dic | Textos del PDF (RF-FAC-13): construido el 25 de diciembre | Los textos de la empresa, para probar |
| 5 ene | Factura global con captura manual (RF-FAC-14 y 15): construida el 25 de diciembre | Periodicidad y plazo, del despacho, a más tardar el 4 de enero |
| 6 ene | Factura global importada de un archivo (RF-FAC-15): construida el 25 de diciembre, con un formato propuesto | Un archivo de ejemplo, a más tardar el 5 de enero |
| 7 ene | Pruebas con el PAC y ensayo de la demo del S3, el 8 de enero | La cuenta de pruebas de Facturama |

Si algo no cabe, pasa al colchón antes del S4, en este orden: la importación del archivo y los textos del PDF. Las retenciones y los
descuentos no se mueven.

### Producción en cuanto esté lista

Decisión del 25 de diciembre de 2026: la facturación con validez fiscal no espera al S6. Se habilita cuando se cumpla todo esto:

- [ ] El despacho validó las retenciones y la factura global.
- [ ] Las facturas se timbraron sin errores en el ambiente de pruebas del PAC elegido.
- [ ] El servidor propio está publicado con HTTPS, sin acceso externo a la base, con la llave maestra protegida y con respaldos que ya se
  probaron restaurando. Esto se adelanta del S6.
- [ ] Hay cómo cancelar: desde ZURQEN (S5) o, mientras tanto, en el portal del SAT o del PAC.
- [ ] Antes de facturar de verdad a crédito, funcionan los cobros y su complemento de pagos (S4).

La fecha depende de cuándo respondan el despacho y los PAC y de cuándo exista el servidor. La V1 sigue terminando con el S6.

## Sprints

Cada sprint cita las historias (HU) y los requisitos (RF) que entrega. El S0 (base técnica, RLS multiempresa, API e interfaz) se terminó en diciembre de 2026.

### V1 · Facturar y controlar impuestos

| Sprint | Fechas | Objetivo | Entrega |
| --- | --- | --- | --- |
| S1 | 15–17 dic | Acceso seguro | Reestructura a módulos, usuarios con varias funciones, segundo factor, bitácora, secretos fuera del repositorio, CI (RF-NUC-01 a 05) |
| S2 | 18–22 dic | Datos para facturar | Módulos activables, sucursales, empresa con CSD y e.firma cifrados, logotipo, series por sucursal, catálogos del SAT, clientes y productos (RF-NUC-06 a 10, RF-NUC-13 y 14, RF-FIS-01, RF-COM-01 a 03) |
| S3 | 22 dic–8 ene | Primera factura timbrada | Motor de impuestos, CFDI de ingreso PUE y PPD, sellado, timbrado en el sandbox del PAC, PDF (RF-FIS-02 a 04, RF-FAC-01 a 06), con [origen y copia de cada partida](#crecimiento-del-catálogo-las-ventas-y-los-almacenes) |
| — | 11 ene–5 feb | Colchón | Atrasos del S1 al S3: timbrar en el ambiente de pruebas de los PAC, si sus cuentas llegaron tarde, y comparar SW Sapien con el servicio real. Motor de notificaciones para todos los módulos (RF-NUC-17). Lo que no haya cabido del [alcance del 25 de diciembre](#calendario) |
| S4 | 8–19 feb | Crédito y cotización | Cobros con complemento de pagos, cotización en PDF que se convierte en factura (RF-FAC-07, RF-COM-04 a 06), con las [reglas de las partidas](#crecimiento-del-catálogo-las-ventas-y-los-almacenes) |
| S5 | 22 feb–5 mar | Cancelación, gastos y pagos | Cancelación con motivo, descarga del SAT de facturas de proveedores, registro de impuestos pagados, alertas (RF-FAC-08 y 09, RF-IMP-06 a 08) |
| — | 8–12 mar | Colchón | Nombre de usuario en instalaciones dedicadas (RF-NUC-12); atrasos del S3 al S5; confirmar con el despacho los ejemplos de ISR RESICO e IVA y preparar el servidor propio |
| S6 | 15–26 mar | Estimados y salida | Estimado de ISR RESICO e IVA, calendario de obligaciones y recordatorios, publicación en el servidor propio con HTTPS y respaldos (RF-IMP-01 a 05) |

### V2 · Contabilidad y reportes

Se detalla cuando se defina el papel del despacho externo (antes de S7).

| Sprint | Fechas | Objetivo | Entrega |
| --- | --- | --- | --- |
| S7 | 29 mar–9 abr | Base contable | Catálogo de cuentas y pólizas manuales (RF-CON-01 y 02) |
| S8 | 12–23 abr | Contabilidad automática | Pólizas de cada CFDI y cobro (RF-CON-03) |
| S9 | 26 abr–7 may | Cómo va el negocio | Ingresos contra gastos, cuentas por cobrar y por pagar, flujo de efectivo (RF-REP-01 a 03) |
| S10 | 10–21 may | Reportes contables | Balanza, auxiliares y estados financieros (RF-CON-04) |
| S11 | 24 may–4 jun | SAT y cierres | XML de contabilidad electrónica y cierre de periodos (RF-CON-04) |
| S12 | 7–18 jun | Estabilización | Conciliación con el despacho y correcciones |

## Riesgos y supuestos

El calendario supone un desarrollador de tiempo completo sin otras tareas; cualquier ausencia recorre las fechas.

| Riesgo | Efecto | Mitigación |
| --- | --- | --- |
| Una sola persona desarrolla | Sin respaldo ante ausencias; nadie revisa el código | Pruebas automatizadas, CI obligatorio, documentación en el repositorio, autorrevisión con lista |
| Reglas fiscales mal interpretadas (retenciones, RESICO) | Facturas o estimados incorrectos | Reglas de retención tomadas de los textos oficiales; que el despacho las valide antes de facturar de verdad y antes del S6; ejemplos numéricos como pruebas |
| Las cuentas de pruebas de los PAC llegan tarde | Se atrasa S3 | SW Sapien y Facturama ya elegidos; cuentas antes del 4 de enero y, mientras, un PAC simulado. El colchón antes del S4 absorbe el atraso |
| Más alcance en la V1 por la plataforma modular | Sin holgura antes del S3 | Solo la base (activación, permisos por módulo, sucursales); módulos de terceros, planes por módulo y límites por sucursal quedan fuera de la V1 |
| Más alcance en la V1 desde el 25 de diciembre (factura global, descuentos, textos del PDF) | Se ocupa el colchón antes del S4 | Se construye del 25 de diciembre al 6 de enero, retenciones primero; ya está decidido qué se recorta |
| Servidor propio expuesto a internet | Robo de CSD, e.firma o datos | Solo HTTPS, base sin acceso externo, segundo factor, llaves cifradas, respaldos fuera del servidor |
| Cambios del SAT (Anexo 20, descarga masiva) | Rechazos de timbrado o descarga | Integraciones detrás de interfaces; revisar avisos del SAT cada mes |
| Papel del despacho sin definir | La V2 se diseña sin su forma de trabajo | Definirlo antes de S7 |
