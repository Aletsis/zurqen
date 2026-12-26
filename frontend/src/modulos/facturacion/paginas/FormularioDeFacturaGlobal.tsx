import { keepPreviousData, useMutation, useQuery } from '@tanstack/react-query'
import { useEffect, useRef, useState } from 'react'
import { Controller, FormProvider, useForm, useWatch } from 'react-hook-form'
import { ApiError, mensajeDeError } from '../../../compartido/api/errores.ts'
import type { ClaveSat } from '../../../compartido/catalogos/api.ts'
import SelectorDeCatalogo from '../../../compartido/catalogos/SelectorDeCatalogo.tsx'
import TablaConCursor, { type Columna } from '../../../compartido/componentes/TablaConCursor.tsx'
import Campo from '../../../compartido/formularios/Campo.tsx'
import { mostrarErrores } from '../../../compartido/formularios/errores.ts'
import SalirSinGuardar from '../../../compartido/formularios/SalirSinGuardar.tsx'
import { useRetrasado } from '../../../compartido/formularios/useRetrasado.ts'
import { enPesos } from '../../../compartido/montos/monto.ts'
import {
  type DatosDeFacturaGlobal,
  type Factura,
  type SucursalParaFacturar,
  type Venta,
  calcularFacturaGlobal,
  leerVentasDeArchivo,
} from '../api.ts'
import { seriePropuesta } from '../series.ts'
import { IVAS_DE_VENTA, MESES, PERIODICIDADES, type Periodicidad } from '../textos.ts'
import ResumenDeTotales from './ResumenDeTotales.tsx'
import SucursalYSerie from './SucursalYSerie.tsx'

/** "Por definir": una factura global siempre es de contado. */
const POR_DEFINIR = '99'
const POR_PAGINA = 50
const PLANTILLA = `data:text/csv;charset=utf-8,${encodeURIComponent('\uFEFFFolio,Total,IVA\r\nT-1001,116.00,16\r\nT-1002,50.00,0\r\nT-1003,80.00,Exento\r\n')}`

const CAMPOS = ['sucursalId', 'serieId', 'periodicidad', 'mes', 'anio', 'formaPago', 'observaciones'] as const

type Valores = Record<Exclude<(typeof CAMPOS)[number], 'periodicidad'>, string> & { periodicidad: Periodicidad }

type VentaPorMostrar = Venta & { id: string; error: string }

const VENTA_VACIA = { folio: '', total: '' }

/** La de un mes que acaba de cerrar es de ese mes, no del que empieza. */
function mesPorFacturar() {
  const dia = new Date()
  dia.setDate(dia.getDate() - 3)
  return { mes: String(dia.getMonth() + 1), anio: String(dia.getFullYear()) }
}

function valoresDe(factura: Factura | undefined, opciones: readonly SucursalParaFacturar[]): Valores {
  const [primera] = opciones
  return {
    sucursalId: factura?.sucursal.id ?? primera?.id ?? '',
    serieId: factura?.serie.id ?? seriePropuesta(primera),
    periodicidad: factura?.global?.periodicidad ?? 'Mensual',
    ...(factura?.global ? { mes: String(factura.global.mes), anio: String(factura.global.anio) } : mesPorFacturar()),
    formaPago: factura?.formaPago ?? '',
    observaciones: factura?.observaciones ?? '',
  }
}

const huella = (valores: Valores, ventas: readonly Venta[]) => JSON.stringify([CAMPOS.map((c) => valores[c]), ventas])

type Errores = ApiError['errores']

const erroresDe = (error: unknown): Errores => (error instanceof ApiError ? error.errores : {})

const esDeUnaVenta = (campo: string) => campo.startsWith('ventas.')

/** Los de cada venta, juntos: "ventas.3.folio" y "ventas.3.total" son de la cuarta. */
const errorDeVenta = (errores: Errores, i: number) =>
  ['folio', 'total', 'iva'].flatMap((campo) => errores[`ventas.${i}.${campo}`] ?? []).join(' ')

/** Los totales de las ventas, que calcula el servidor cuando se deja de capturar. */
function useCalculo(ventas: Venta[]) {
  const actual = JSON.stringify(ventas)
  const retrasado = useRetrasado(actual)
  const { data, error, isFetching } = useQuery({
    queryKey: ['factura-global-calculada', retrasado],
    queryFn: ({ signal }) => calcularFacturaGlobal(JSON.parse(retrasado), signal),
    enabled: ventas.length > 0 && retrasado === actual,
    placeholderData: keepPreviousData,
  })
  const alDia = retrasado === actual && !isFetching
  return { totales: ventas.length > 0 ? data : undefined, error: alDia ? error : null, alDia }
}

/** Agregar una venta a mano: Enter la agrega y deja listo el siguiente folio. */
function CapturaDeVenta(props: {
  venta: typeof VENTA_VACIA
  deshabilitada: boolean
  onCambio: (venta: typeof VENTA_VACIA) => void
  onAgregar: (venta: Venta) => void
}) {
  const { venta, deshabilitada, onCambio, onAgregar } = props
  const [iva, setIva] = useState<Venta['iva']>('Tasa16')
  const folio = useRef<HTMLInputElement>(null)
  const completa = venta.folio.trim() !== '' && venta.total.trim() !== ''

  function agregar() {
    if (!completa || deshabilitada) return
    onAgregar({ ...venta, iva })
    onCambio(VENTA_VACIA)
    folio.current?.focus()
  }

  const alOprimir = (e: React.KeyboardEvent) => {
    if (e.key !== 'Enter') return
    // Si no, guardaría la factura.
    e.preventDefault()
    agregar()
  }

  return (
    <div className="captura-de-venta" role="group" aria-label="Agregar una venta">
      <Campo etiqueta="Folio del ticket o nota">
        {(c) => (
          <input
            {...c}
            ref={folio}
            value={venta.folio}
            maxLength={100}
            autoComplete="off"
            onChange={(e) => onCambio({ ...venta, folio: e.target.value })}
            onKeyDown={alOprimir}
          />
        )}
      </Campo>
      <Campo etiqueta="Total con IVA">
        {(c) => (
          <input
            {...c}
            value={venta.total}
            inputMode="decimal"
            maxLength={25}
            autoComplete="off"
            onChange={(e) => onCambio({ ...venta, total: e.target.value })}
            onKeyDown={alOprimir}
          />
        )}
      </Campo>
      <Campo etiqueta="IVA incluido">
        {(c) => (
          <select {...c} value={iva} onChange={(e) => setIva(e.target.value as Venta['iva'])}>
            {Object.entries(IVAS_DE_VENTA).map(([clave, nombre]) => (
              <option key={clave} value={clave}>
                {nombre}
              </option>
            ))}
          </select>
        )}
      </Campo>
      <button type="button" className="boton-secundario" disabled={!completa || deshabilitada} onClick={agregar}>
        Agregar venta
      </button>
    </div>
  )
}

/**
 * Captura de una factura global (RF-FAC-14 y 15): el periodo y sus ventas, a mano o de un archivo. Los totales los calcula el
 * servidor, que también dice qué venta está mal o ya está en otra.
 */
export default function FormularioDeFacturaGlobal(props: {
  factura?: Factura
  opciones: readonly SucursalParaFacturar[]
  /** Si falla, el error se muestra en el formulario. */
  onGuardar: (datos: DatosDeFacturaGlobal) => Promise<void>
  onCambio?: (sinGuardar: boolean) => void
}) {
  const { factura, opciones, onGuardar, onCambio } = props
  const form = useForm<Valores>({ defaultValues: valoresDe(factura, opciones) })
  const { control, register } = form
  const { errors, isSubmitting } = form.formState
  const actuales = useWatch({ control }) as Valores
  const [ventas, setVentas] = useState<Venta[]>(factura?.global?.ventas ?? [])
  const [porAgregar, setPorAgregar] = useState(VENTA_VACIA)
  const [visibles, setVisibles] = useState(POR_PAGINA)
  const [error, setError] = useState<string | null>(null)
  const [alGuardar, setAlGuardar] = useState<Errores>({})
  const [guardados, setGuardados] = useState(() => huella(form.getValues(), ventas))
  const sinGuardar = huella(actuales, ventas) !== guardados || porAgregar !== VENTA_VACIA
  useEffect(() => onCambio?.(sinGuardar), [onCambio, sinGuardar])
  const calculo = useCalculo(ventas)

  function cambiarVentas(nuevas: Venta[]) {
    setVentas(nuevas)
    // Los índices de esos errores ya no son los mismos.
    setAlGuardar({})
    setError(null)
  }

  const lectura = useMutation({
    mutationFn: (archivo: File) => leerVentasDeArchivo(archivo, actuales.sucursalId || null, factura?.id ?? null),
    onSuccess: (leidas) => cambiarVentas([...ventas, ...leidas.ventas]),
  })
  const erroresDelArchivo = lectura.error && (erroresDe(lectura.error).archivo ?? [mensajeDeError(lectura.error)])
  const ocupado = isSubmitting || lectura.isPending

  const erroresDeVentas = { ...erroresDe(calculo.error), ...alGuardar }
  // La última primero, para ver lo que se acaba de agregar; antes, las que hay que corregir.
  const filas: VentaPorMostrar[] = ventas
    .map((v, i) => ({ ...v, id: String(i), error: errorDeVenta(erroresDeVentas, i) }))
    .reverse()
    .sort((a, b) => Number(b.error !== '') - Number(a.error !== ''))
  const conError = filas.filter((f) => f.error !== '').length

  const columnas: readonly Columna<VentaPorMostrar>[] = [
    {
      titulo: 'Folio',
      celda: (v) => (
        <>
          {v.folio}
          {v.error && <small className="error">{v.error}</small>}
        </>
      ),
    },
    { titulo: 'IVA', celda: (v) => IVAS_DE_VENTA[v.iva] },
    { titulo: 'Total', numerica: true, celda: (v) => <span className="monto">{/^[\d.]+$/.test(v.total) ? enPesos(v.total) : v.total}</span> },
    {
      titulo: 'Acciones',
      tituloOculto: true,
      celda: (v) => (
        <button
          type="button"
          className="boton-secundario"
          aria-label={`Quitar la venta ${v.folio}`}
          disabled={ocupado}
          onClick={() => cambiarVentas(ventas.filter((_, i) => String(i) !== v.id))}
        >
          Quitar
        </button>
      ),
    },
  ]

  const guardar = form.handleSubmit(async ({ mes, anio, ...valores }) => {
    if (porAgregar !== VENTA_VACIA) {
      setError('Agrega la venta que estás escribiendo, o borra su folio y su total, antes de guardar.')
      return
    }

    setError(null)
    setAlGuardar({})
    try {
      await onGuardar({ ...valores, mes: Number(mes), anio: Number(anio) || null, ventas })
      setGuardados(huella(form.getValues(), ventas))
      // Lo que decía del archivo ya no es cierto: sus ventas se guardaron.
      lectura.reset()
    } catch (e) {
      const errores = Object.entries(erroresDe(e))
      const deVentas = errores.filter(([campo]) => esDeUnaVenta(campo))
      const demas = errores.filter(([campo]) => !esDeUnaVenta(campo))
      setAlGuardar(Object.fromEntries(deVentas))
      if (deVentas.length === 0) setError(mostrarErrores(e, CAMPOS, form.setError))
      else if (demas.length > 0) {
        setError(mostrarErrores(new ApiError(400, '', { errors: Object.fromEntries(demas) }), CAMPOS, form.setError))
      }
    }
  })

  return (
    <FormProvider {...form}>
      <form className="factura" aria-label="Factura global" onSubmit={(e) => void guardar(e)}>
        <SalirSinGuardar activo={sinGuardar && !isSubmitting} />
        <section className="card">
          <h2>Periodo</h2>
          <div className="renglon">
            <Campo etiqueta="Periodicidad" error={errors.periodicidad?.message}>
              {(c) => (
                <select {...c} {...register('periodicidad')}>
                  {Object.entries(PERIODICIDADES).map(([clave, nombre]) => (
                    <option key={clave} value={clave}>
                      {nombre}
                    </option>
                  ))}
                </select>
              )}
            </Campo>
            <Campo etiqueta="Mes" error={errors.mes?.message}>
              {(c) => (
                <select {...c} {...register('mes')}>
                  {MESES.map((nombre, i) => (
                    <option key={nombre} value={i + 1}>
                      {nombre}
                    </option>
                  ))}
                </select>
              )}
            </Campo>
            <Campo etiqueta="Año" error={errors.anio?.message}>
              {(c) => <input {...c} {...register('anio')} inputMode="numeric" maxLength={4} required readOnly={isSubmitting} />}
            </Campo>
          </div>
          <div className="renglon">
            <SucursalYSerie factura={factura} opciones={opciones} />
            <Controller
              control={control}
              name="formaPago"
              render={({ field }) => (
                <SelectorDeCatalogo
                  catalogo="FormaPago"
                  etiqueta="Forma de pago"
                  valor={field.value}
                  aplica={(c: ClaveSat) => c.clave !== POR_DEFINIR}
                  ayuda="La de la venta de mayor importe."
                  error={errors.formaPago?.message}
                  ref={field.ref}
                  onCambio={field.onChange}
                />
              )}
            />
          </div>
        </section>

        <section className="card">
          <h2>Ventas</h2>
          <p className="nota">
            Solo las que nadie pidió facturar. Si un ticket tiene productos con distinto IVA, agrégalo una vez por cada IVA con el mismo
            folio.
          </p>
          <CapturaDeVenta
            venta={porAgregar}
            deshabilitada={ocupado}
            onCambio={(v) => setPorAgregar(v.folio === '' && v.total === '' ? VENTA_VACIA : v)}
            onAgregar={(v) => cambiarVentas([...ventas, v])}
          />
          <Campo
            etiqueta="O agrégalas de un archivo"
            ayuda={
              <>
                Excel o CSV de hasta 2 MB, con las columnas Folio, Total (con IVA) e IVA.{' '}
                <a href={PLANTILLA} download="ventas-factura-global.csv">
                  Descargar un ejemplo
                </a>
              </>
            }
          >
            {(c) => (
              <input
                {...c}
                type="file"
                accept=".xlsx,.xls,.csv"
                disabled={ocupado}
                onChange={(e) => {
                  const archivo = e.target.files?.[0]
                  if (archivo) lectura.mutate(archivo)
                  // Para poder subir otra vez el mismo, ya corregido.
                  e.target.value = ''
                }}
              />
            )}
          </Campo>
          {lectura.isPending && (
            <p className="cargando" role="status">
              Leyendo el archivo…
            </p>
          )}
          {lectura.isSuccess && (
            <p className="aviso" role="status">
              {lectura.data.ventas.length === 1 ? 'Se agregó 1 venta' : `Se agregaron ${lectura.data.ventas.length} ventas`} del
              archivo por {enPesos(lectura.data.totales.total)}. Todavía no se guardan.
            </p>
          )}
          {erroresDelArchivo && (
            <div className="error" role="alert">
              <p>No se agregó ninguna venta del archivo. Corrígelo y súbelo otra vez:</p>
              <ul>
                {erroresDelArchivo.map((mensaje) => (
                  <li key={mensaje}>{mensaje}</li>
                ))}
              </ul>
            </div>
          )}
          {conError > 0 && (
            <p className="error" role="alert">
              {conError === 1 ? 'Hay 1 venta por corregir.' : `Hay ${conError} ventas por corregir.`} Quítala y agrégala bien.
            </p>
          )}
          <TablaConCursor
            etiqueta="Ventas de la factura"
            columnas={columnas}
            filas={filas.slice(0, visibles)}
            vacia="Todavía no hay ventas."
            hayMas={filas.length > visibles}
            cargandoMas={false}
            onCargarMas={() => setVisibles((n) => n + POR_PAGINA)}
          />
          {ventas.length > 0 && <p className="nota">{ventas.length === 1 ? '1 venta' : `${ventas.length} ventas`} en total.</p>}
          {calculo.error && conError === 0 && (
            <p className="error" role="alert">
              {Object.values(erroresDe(calculo.error)).flat().join(' ') || mensajeDeError(calculo.error)}
            </p>
          )}
          {calculo.totales && !calculo.error && <ResumenDeTotales totales={calculo.totales} actualizando={!calculo.alDia} />}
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
          <button type="submit" className="boton" disabled={ocupado}>
            {isSubmitting ? 'Guardando…' : factura?.emision ? 'Guardar correcciones' : 'Guardar borrador'}
          </button>
        </div>
      </form>
    </FormProvider>
  )
}
