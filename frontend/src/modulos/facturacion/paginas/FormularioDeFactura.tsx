import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { Controller, useFieldArray, useForm, useWatch } from 'react-hook-form'
import { ApiError, mensajeDeError } from '../../../compartido/api/errores.ts'
import type { ClaveSat } from '../../../compartido/catalogos/api.ts'
import SelectorDeCatalogo from '../../../compartido/catalogos/SelectorDeCatalogo.tsx'
import { PUBLICO_EN_GENERAL } from '../../../compartido/fiscal/rfc.ts'
import BuscadorConSugerencias from '../../../compartido/formularios/BuscadorConSugerencias.tsx'
import Campo from '../../../compartido/formularios/Campo.tsx'
import { mostrarErrores } from '../../../compartido/formularios/errores.ts'
import SalirSinGuardar from '../../../compartido/formularios/SalirSinGuardar.tsx'
import { useRetrasado } from '../../../compartido/formularios/useRetrasado.ts'
import { conComas, enPesos } from '../../../compartido/montos/monto.ts'
import { useSesion } from '../../../compartido/sesion/contexto.ts'
import { tieneAlguno } from '../../../compartido/sesion/permisos.ts'
import { type Cliente, type Producto, listarClientes, listarProductos } from '../../comercial/api.ts'
import {
  type DatosDeFactura,
  type DatosPorCalcular,
  type Descuento,
  type Factura,
  type SucursalParaFacturar,
  type TipoDeDescuento,
  calcularFactura,
} from '../api.ts'
import { METODOS_DE_PAGO } from '../textos.ts'
import ResumenDeTotales from './ResumenDeTotales.tsx'

/** "Por definir": la única forma de una factura a crédito; la real va en cada cobro. */
const POR_DEFINIR = '99'
const A_CREDITO = 'PPD'
/** Los del complemento de pagos y la nómina: el servidor no los admite en una factura. */
const USOS_QUE_NO_SON_DE_FACTURA = ['CN01', 'CP01']

const CAMPOS = [
  'sucursalId',
  'serieId',
  'clienteId',
  'usoCfdi',
  'metodoPago',
  'formaPago',
  'observaciones',
  'descuento',
] as const
const CAMPOS_DE_PARTIDA = ['productoId', 'cantidad', 'valorUnitario', 'descuento'] as const

/** `producto` es solo para mostrarlo: se manda su id. */
type ValoresDePartida = Record<(typeof CAMPOS_DE_PARTIDA)[number] | 'producto', string> & {
  tipoDeDescuento: TipoDeDescuento
}

type Valores = Record<(typeof CAMPOS)[number], string> & {
  cliente: string
  partidas: ValoresDePartida[]
  tipoDeDescuento: TipoDeDescuento
  quitarRetencionDeIsr: boolean
}

const TIPOS_DE_DESCUENTO: readonly [TipoDeDescuento, string][] = [
  ['Porcentaje', '%'],
  ['Importe', '$'],
]

const SIN_DESCUENTO = { descuento: '', tipoDeDescuento: 'Porcentaje' } as const

const PARTIDA_VACIA: ValoresDePartida = {
  productoId: '',
  producto: '',
  cantidad: '1',
  valorUnitario: '',
  ...SIN_DESCUENTO,
}

const valoresDelDescuento = (d: Descuento | null) =>
  d ? { descuento: conComas(d.valor ?? ''), tipoDeDescuento: d.tipo } : SIN_DESCUENTO

const capturarDescuento = (d: { descuento: string; tipoDeDescuento: TipoDeDescuento }): Descuento | null =>
  d.descuento.trim() === '' ? null : { tipo: d.tipoDeDescuento, valor: d.descuento }

const nombrarProducto = (p: Pick<Producto, 'descripcion' | 'numeroIdentificacion'>) =>
  [p.descripcion, p.numeroIdentificacion].filter(Boolean).join(' · ')

const nombrarCliente = (nombre: string, rfc?: string | null) => `${nombre} · ${rfc ?? 'sin datos fiscales'}`

const seriePropuesta = (sucursal?: SucursalParaFacturar) => sucursal?.series.find((s) => s.predeterminada)?.id ?? ''

function valoresDe(factura: Factura | undefined, opciones: readonly SucursalParaFacturar[]): Valores {
  if (!factura) {
    const [primera] = opciones
    return {
      sucursalId: primera?.id ?? '',
      serieId: seriePropuesta(primera),
      clienteId: '',
      cliente: '',
      usoCfdi: '',
      metodoPago: 'PUE',
      formaPago: '',
      observaciones: '',
      partidas: [PARTIDA_VACIA],
      quitarRetencionDeIsr: false,
      ...SIN_DESCUENTO,
    }
  }
  return {
    sucursalId: factura.sucursal.id,
    serieId: factura.serie.id,
    clienteId: factura.cliente.id,
    cliente: nombrarCliente(factura.cliente.nombre, factura.cliente.rfc),
    usoCfdi: factura.usoCfdi,
    metodoPago: factura.metodoPago,
    formaPago: factura.formaPago,
    observaciones: factura.observaciones ?? '',
    quitarRetencionDeIsr: factura.retencionDeIsrQuitada,
    ...valoresDelDescuento(factura.descuento),
    partidas: factura.partidas.map((p) => ({
      productoId: p.productoId,
      producto: nombrarProducto(p),
      cantidad: p.cantidad,
      valorUnitario: conComas(p.valorUnitario),
      ...valoresDelDescuento(p.descuento),
    })),
  }
}

const capturar = (p: ValoresDePartida) => ({
  productoId: p.productoId,
  cantidad: p.cantidad,
  valorUnitario: p.valorUnitario,
  descuento: capturarDescuento(p),
})

/** Lo que se manda al guardar, para saber si algo cambió. */
const huella = (v: Valores) =>
  JSON.stringify([CAMPOS.map((c) => v[c]), v.partidas.map(capturar), v.quitarRetencionDeIsr, capturarDescuento(v)])

const estaCompleta = (p: ValoresDePartida) => p.productoId !== '' && p.cantidad.trim() !== '' && p.valorUnitario.trim() !== ''

/** Los importes de las partidas completas, que calcula el servidor cuando se deja de escribir. */
function useCalculo(facturaId: string | null, valores: Valores) {
  const { clienteId, partidas, quitarRetencionDeIsr } = valores
  const porCalcular: DatosPorCalcular = {
    clienteId: clienteId || null,
    partidas: partidas.map(capturar),
    quitarRetencionDeIsr,
    descuento: capturarDescuento(valores),
  }
  const actual = JSON.stringify(porCalcular)
  const retrasado = useRetrasado(actual)
  const completas = partidas.length > 0 && partidas.every(estaCompleta)
  const { data, error, isFetching } = useQuery({
    queryKey: ['factura-calculada', facturaId, retrasado],
    queryFn: ({ signal }) => calcularFactura(facturaId, JSON.parse(retrasado), signal),
    enabled: completas && retrasado === actual,
    placeholderData: keepPreviousData,
  })
  const alDia = completas && retrasado === actual && !isFetching
  return { calculada: completas ? data : undefined, error: alDia ? error : null, alDia: alDia && !error }
}

/** Una sucursal o serie que la factura ya tenía y hoy no se puede elegir: se muestra para no cambiarla sin avisar. */
const conLaGuardada = (visibles: readonly { id: string; nombre: string }[], guardada?: { id: string; nombre: string }) =>
  guardada && !visibles.some((o) => o.id === guardada.id)
    ? [...visibles, { id: guardada.id, nombre: `${guardada.nombre} (desactivada)` }]
    : visibles

/**
 * Captura de una factura (RF-FAC-01). Solo se eligen clientes y productos de los catálogos; los importes los calcula el
 * servidor y los errores van en su campo. El precio lo cambia quien tiene CambiarPrecios.
 */
export default function FormularioDeFactura(props: {
  factura?: Factura
  opciones: readonly SucursalParaFacturar[]
  /** Si falla, el error se muestra en el formulario. */
  onGuardar: (datos: DatosDeFactura) => Promise<void>
  /** Avisa cuando hay algo escrito sin guardar: lo que se timbra es lo guardado. */
  onCambio?: (sinGuardar: boolean) => void
}) {
  const { factura, opciones, onGuardar, onCambio } = props
  const { estado } = useSesion()
  const cambiaPrecios = estado.tipo === 'con-sesion' && tieneAlguno(estado.sesion, ['CambiarPrecios'])
  const [error, setError] = useState<string | null>(null)
  const form = useForm<Valores>({ defaultValues: valoresDe(factura, opciones) })
  const { control, register, setValue } = form
  const { errors, isSubmitting } = form.formState
  const { fields, append, remove } = useFieldArray({ control, name: 'partidas' })
  const actuales = useWatch({ control }) as Valores
  const { sucursalId, metodoPago, cliente, partidas, quitarRetencionDeIsr } = actuales
  const [guardados, setGuardados] = useState(() => huella(form.getValues()))
  const sinGuardar = huella(actuales) !== guardados
  useEffect(() => onCambio?.(sinGuardar), [onCambio, sinGuardar])
  // El folio es de su serie: ya emitida, no cambia de sucursal ni de serie (RF-FAC-11).
  const conFolio = Boolean(factura?.emision)
  const calculo = useCalculo(factura?.id ?? null, actuales)
  const erroresDelCalculo = calculo.error instanceof ApiError ? calculo.error.errores : {}
  const hayErroresPorCampo = Object.keys(erroresDelCalculo).some((campo) => campo === 'descuento' || campo.startsWith('partidas.'))

  const sucursal = opciones.find((s) => s.id === sucursalId)
  const series = conLaGuardada(
    (sucursal?.series ?? []).map((s) => ({ id: s.id, nombre: s.prefijo })),
    factura?.sucursal.id === sucursalId ? factura?.serie : undefined,
  )

  const guardar = form.handleSubmit(async (valores) => {
    const { cliente: _, tipoDeDescuento: _tipo, ...datos } = valores
    setError(null)
    try {
      await onGuardar({ ...datos, partidas: valores.partidas.map(capturar), descuento: capturarDescuento(valores) })
      setGuardados(huella(valores))
    } catch (e) {
      const deLasPartidas = valores.partidas.flatMap((_p, i) =>
        CAMPOS_DE_PARTIDA.map((campo) => `partidas.${i}.${campo}` as const),
      )
      setError(mostrarErrores(e, [...CAMPOS, ...deLasPartidas], form.setError))
    }
  })

  /** Lo que dijo el servidor al guardar o, mientras se captura, al calcular. */
  const errorDePartida = (i: number, campo: (typeof CAMPOS_DE_PARTIDA)[number]) =>
    errors.partidas?.[i]?.[campo]?.message ?? erroresDelCalculo[`partidas.${i}.${campo}`]?.join(' ')

  function elegirCliente(elegido: Cliente | null) {
    setValue('clienteId', elegido?.id ?? '')
    setValue('cliente', elegido ? nombrarCliente(elegido.nombre, elegido.datosFiscales?.rfc) : '')
    // Se quita por factura y por cliente: con otro se vuelve a proponer.
    setValue('quitarRetencionDeIsr', false)
    if (elegido?.datosFiscales) setValue('usoCfdi', elegido.datosFiscales.usoCfdi)
  }

  function elegirProducto(i: number, elegido: Producto | null) {
    setValue(`partidas.${i}.productoId`, elegido?.id ?? '')
    setValue(`partidas.${i}.producto`, elegido ? nombrarProducto(elegido) : '')
    setValue(`partidas.${i}.valorUnitario`, elegido ? conComas(elegido.precioUnitario) : '')
    setValue(`partidas.${i}.descuento`, '')
  }

  /** RF-FAC-12: cuánto y en qué. Lo da quien puede cambiar precios; los demás solo ven el que ya tenga. */
  function campoDeDescuento(props: {
    etiqueta: string
    tipo: string
    campos: readonly [
      'descuento' | `partidas.${number}.descuento`,
      'tipoDeDescuento' | `partidas.${number}.tipoDeDescuento`,
    ]
    error?: string
    ayuda?: string
  }) {
    const [valor, tipo] = props.campos
    const elegido = form.getValues(tipo)
    return (
      <Campo etiqueta={props.etiqueta} error={props.error} ayuda={props.ayuda}>
        {(c) => (
          <div className="descuento">
            <input
              {...c}
              {...register(valor)}
              inputMode="decimal"
              maxLength={25}
              autoComplete="off"
              readOnly={isSubmitting || !cambiaPrecios}
            />
            <select aria-label={props.tipo} {...register(tipo)}>
              {TIPOS_DE_DESCUENTO.map(([clave, signo]) => (
                <option key={clave} value={clave} disabled={!cambiaPrecios && clave !== elegido}>
                  {signo}
                </option>
              ))}
            </select>
          </div>
        )}
      </Campo>
    )
  }

  return (
    <form className="factura" aria-label="Factura" onSubmit={(e) => void guardar(e)}>
      <SalirSinGuardar activo={sinGuardar && !isSubmitting} />
      <section className="card">
        <h2>Datos generales</h2>
        <div className="renglon">
          <Controller
            control={control}
            name="clienteId"
            render={({ field }) => (
              <BuscadorConSugerencias
                etiqueta="Cliente"
                elegido={cliente}
                consulta={['clientes-para-facturar']}
                buscar={async (texto, signal) => {
                  const pagina = await listarClientes(texto, undefined, signal)
                  return {
                    // El público en general va en la factura global.
                    opciones: pagina.elementos.filter((c) => c.datosFiscales?.rfc !== PUBLICO_EN_GENERAL),
                    hayMas: pagina.siguienteCursor !== null,
                  }
                }}
                idDe={(c) => c.id}
                nombrar={(c) => nombrarCliente(c.nombre, c.datosFiscales?.rfc)}
                alFallar="No se pudo buscar entre los clientes"
                ayuda="Busca por nombre o RFC."
                error={errors.clienteId?.message}
                deshabilitado={isSubmitting}
                ref={field.ref}
                onElegir={elegirCliente}
              />
            )}
          />
          <Controller
            control={control}
            name="usoCfdi"
            render={({ field }) => (
              <SelectorDeCatalogo
                catalogo="UsoCfdi"
                etiqueta="Uso de CFDI"
                valor={field.value}
                aplica={(c: ClaveSat) => !USOS_QUE_NO_SON_DE_FACTURA.includes(c.clave)}
                error={errors.usoCfdi?.message}
                ref={field.ref}
                onCambio={field.onChange}
              />
            )}
          />
        </div>
        <div className="renglon">
          <Campo
            etiqueta="Sucursal"
            error={errors.sucursalId?.message}
            ayuda={conFolio && 'Ya tiene folio: conserva su sucursal y su serie.'}
          >
            {(c) => (
              <select
                {...c}
                {...register('sucursalId', {
                  onChange: (e) => setValue('serieId', seriePropuesta(opciones.find((s) => s.id === e.target.value))),
                })}
                required
              >
                {conLaGuardada(opciones, factura?.sucursal).map((s) => (
                  // Un select deshabilitado no se envía: se deja solo la opción que ya tiene.
                  <option key={s.id} value={s.id} disabled={conFolio && s.id !== factura?.sucursal.id}>
                    {s.nombre}
                  </option>
                ))}
              </select>
            )}
          </Campo>
          <Campo
            etiqueta="Serie"
            error={errors.serieId?.message}
            ayuda={
              series.length === 0
                ? 'Esta sucursal no tiene series de facturas. Agrégalas en Configuración › Series de folios.'
                : factura?.emision
                  ? `Conserva su folio: ${factura.emision.folio}.`
                  : 'El folio se toma al timbrar.'
            }
          >
            {(c) => (
              <Controller
                control={control}
                name="serieId"
                render={({ field }) => (
                  <select {...c} {...field} required>
                    <option value="" disabled={conFolio}>
                      Elige una serie
                    </option>
                    {series.map((s) => (
                      <option key={s.id} value={s.id} disabled={conFolio && s.id !== factura?.serie.id}>
                        {s.nombre}
                      </option>
                    ))}
                  </select>
                )}
              />
            )}
          </Campo>
          <Campo etiqueta="Pago" error={errors.metodoPago?.message}>
            {(c) => (
              <select
                {...c}
                {...register('metodoPago', {
                  onChange: (e) => setValue('formaPago', e.target.value === A_CREDITO ? POR_DEFINIR : ''),
                })}
              >
                {Object.entries(METODOS_DE_PAGO).map(([clave, nombre]) => (
                  <option key={clave} value={clave}>
                    {nombre}
                  </option>
                ))}
              </select>
            )}
          </Campo>
          <Controller
            control={control}
            name="formaPago"
            render={({ field }) => (
              <SelectorDeCatalogo
                catalogo="FormaPago"
                etiqueta="Forma de pago"
                valor={field.value}
                aplica={(c: ClaveSat) => (c.clave === POR_DEFINIR) === (metodoPago === A_CREDITO)}
                error={errors.formaPago?.message}
                ref={field.ref}
                onCambio={field.onChange}
              />
            )}
          />
        </div>
      </section>

      <section className="card">
        <h2>Partidas</h2>
        <ol className="partidas">
          {fields.map((partida, i) => (
            <li key={partida.id} aria-label={`Partida ${i + 1}`}>
              <Controller
                control={control}
                name={`partidas.${i}.productoId`}
                render={({ field }) => (
                  <BuscadorConSugerencias
                    etiqueta="Producto o servicio"
                    elegido={partidas[i]?.producto ?? ''}
                    consulta={['productos-para-facturar']}
                    buscar={async (texto, signal) => {
                      const pagina = await listarProductos(texto, undefined, signal)
                      return { opciones: pagina.elementos, hayMas: pagina.siguienteCursor !== null }
                    }}
                    idDe={(p) => p.id}
                    nombrar={(p) => `${nombrarProducto(p)} · ${enPesos(p.precioUnitario)}`}
                    alFallar="No se pudo buscar en el catálogo"
                    error={errorDePartida(i, 'productoId')}
                    deshabilitado={isSubmitting}
                    ref={field.ref}
                    onElegir={(p) => elegirProducto(i, p)}
                  />
                )}
              />
              <Campo etiqueta="Cantidad" error={errorDePartida(i, 'cantidad')}>
                {(c) => (
                  <input
                    {...c}
                    {...register(`partidas.${i}.cantidad`)}
                    required
                    inputMode="decimal"
                    maxLength={25}
                    autoComplete="off"
                    readOnly={isSubmitting}
                  />
                )}
              </Campo>
              <Campo etiqueta="Precio sin IVA" error={errorDePartida(i, 'valorUnitario')}>
                {(c) => (
                  <input
                    {...c}
                    {...register(`partidas.${i}.valorUnitario`)}
                    required
                    inputMode="decimal"
                    maxLength={25}
                    autoComplete="off"
                    readOnly={isSubmitting || !cambiaPrecios}
                  />
                )}
              </Campo>
              {campoDeDescuento({
                etiqueta: 'Descuento',
                tipo: `Tipo de descuento de la partida ${i + 1}`,
                campos: [`partidas.${i}.descuento`, `partidas.${i}.tipoDeDescuento`],
                error: errorDePartida(i, 'descuento'),
              })}
              <p className="importe" aria-busy={!calculo.alDia}>
                <span className="ayuda">Importe</span>
                {calculo.calculada?.importes[i] ? enPesos(calculo.calculada.importes[i]) : '—'}
              </p>
              <button
                type="button"
                className="boton-secundario"
                aria-label={`Quitar la partida ${i + 1}`}
                disabled={isSubmitting || fields.length === 1}
                onClick={() => remove(i)}
              >
                Quitar
              </button>
            </li>
          ))}
        </ol>
        {!cambiaPrecios && (
          <p className="nota">Se usan los precios del catálogo. Para cambiarlos o dar descuentos necesitas el permiso Cambiar precios.</p>
        )}
        <button
          type="button"
          className="boton-secundario"
          disabled={isSubmitting}
          // El foco pasa al producto de la partida nueva.
          onClick={() => append(PARTIDA_VACIA, { focusName: `partidas.${fields.length}.productoId` })}
        >
          Agregar partida
        </button>
        <div className="descuento-del-total">
          {campoDeDescuento({
            etiqueta: 'Descuento sobre el total (opcional)',
            tipo: 'Tipo de descuento sobre el total',
            campos: ['descuento', 'tipoDeDescuento'],
            error: errors.descuento?.message ?? erroresDelCalculo.descuento?.join(' '),
            ayuda: 'Se reparte entre las partidas, después del descuento de cada una.',
          })}
        </div>
        {calculo.error && !hayErroresPorCampo && (
          <p className="error" role="alert">
            {mensajeDeError(calculo.error)}
          </p>
        )}
        {calculo.calculada && !calculo.error && (
          <ResumenDeTotales totales={calculo.calculada.totales} actualizando={!calculo.alDia} />
        )}
        {calculo.calculada?.tocaRetencionDeIsr && (
          <div>
            <label className="permiso">
              <input type="checkbox" {...register('quitarRetencionDeIsr')} disabled={isSubmitting} />
              <span>Quitar la retención de ISR</span>
            </label>
            {quitarRetencionDeIsr && (
              <p className="nota" role="status">
                A esta factura le toca retención de ISR de 1.25 % y se timbrará sin ella. Quítala solo si lo confirmaste con tu
                contador. Queda en la bitácora.
              </p>
            )}
          </div>
        )}
      </section>

      <Campo
        etiqueta="Observaciones (opcional)"
        error={errors.observaciones?.message}
        ayuda="Irán en el PDF; el SAT no las recibe."
      >
        {(c) => <textarea {...c} {...register('observaciones')} rows={3} maxLength={1000} readOnly={isSubmitting} />}
      </Campo>

      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      <div className="acciones">
        <button type="submit" className="boton" disabled={isSubmitting}>
          {isSubmitting ? 'Guardando…' : conFolio ? 'Guardar correcciones' : 'Guardar borrador'}
        </button>
      </div>
    </form>
  )
}
