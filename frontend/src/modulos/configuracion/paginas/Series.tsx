import { useInfiniteQuery, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { mensajeDeError } from '../../../compartido/api/errores.ts'
import Dialogo from '../../../compartido/componentes/Dialogo.tsx'
import Campo from '../../../compartido/formularios/Campo.tsx'
import { mostrarErrores } from '../../../compartido/formularios/errores.ts'
import {
  type DatosDeSerie,
  type Serie,
  type Sucursal,
  type TipoDeDocumento,
  activarSerie,
  cambiarPrefijoDeSerie,
  crearSerie,
  desactivarSerie,
  elegirSeriePredeterminada,
  listarSeries,
  listarTodasLasSucursales,
} from '../api.ts'

const CONSULTA = ['series']

const DOCUMENTOS: Readonly<Record<TipoDeDocumento, { uno: string; varios: string }>> = {
  Cotizacion: { uno: 'Cotización', varios: 'cotizaciones' },
  Factura: { uno: 'Factura', varios: 'facturas' },
  NotaCredito: { uno: 'Nota de crédito', varios: 'notas de crédito' },
  Pago: { uno: 'Pago', varios: 'pagos' },
}

const nombreDe = (s: Serie) => `Serie ${s.prefijo} de ${DOCUMENTOS[s.tipoDocumento].varios}`

/** Alta (sin `serie`) o cambio de prefijo; los errores del servidor van en su campo. */
function FormularioDeSerie(props: {
  serie?: Serie
  sucursales: readonly Sucursal[]
  sucursalId: string
  onGuardada: (guardada: Serie) => void
  onCancelar: () => void
}) {
  const { serie, sucursales, sucursalId, onGuardada, onCancelar } = props
  const titulo = serie ? `Cambiar el prefijo de ${serie.prefijo}` : 'Agregar serie'
  const [error, setError] = useState<string | null>(null)
  const form = useForm<DatosDeSerie>({
    defaultValues: { sucursalId, tipoDocumento: 'Factura', prefijo: serie?.prefijo ?? '' },
  })
  const { errors, isSubmitting } = form.formState

  const guardar = form.handleSubmit(async (datos) => {
    setError(null)
    try {
      onGuardada(await (serie ? cambiarPrefijoDeSerie(serie.id, datos.prefijo) : crearSerie(datos)))
    } catch (e) {
      setError(mostrarErrores(e, serie ? ['prefijo'] : ['sucursalId', 'tipoDocumento', 'prefijo'], form.setError))
    }
  })

  return (
    <Dialogo titulo={titulo} cerrable={!isSubmitting} onCerrar={onCancelar}>
      <form aria-label={titulo} onSubmit={(e) => void guardar(e)}>
        {!serie && (
          <>
            <Campo
              etiqueta="Sucursal"
              error={errors.sucursalId?.message}
              ayuda="No se puede cambiar después: de ella salen el lugar y la hora de expedición."
            >
              {(control) => (
                <select {...control} {...form.register('sucursalId')} required>
                  {sucursales.map((s) => (
                    <option key={s.id} value={s.id}>
                      {s.nombre}
                    </option>
                  ))}
                </select>
              )}
            </Campo>
            <Campo etiqueta="Tipo de documento" error={errors.tipoDocumento?.message}>
              {(control) => (
                <select {...control} {...form.register('tipoDocumento')} required>
                  {Object.entries(DOCUMENTOS).map(([tipo, { uno }]) => (
                    <option key={tipo} value={tipo}>
                      {uno}
                    </option>
                  ))}
                </select>
              )}
            </Campo>
          </>
        )}
        <Campo
          etiqueta="Prefijo"
          error={errors.prefijo?.message}
          ayuda="Va antes del folio, como en A 1. No se repite en la empresa para el mismo tipo de documento."
        >
          {(control) => (
            <input
              {...control}
              {...form.register('prefijo')}
              required
              maxLength={25}
              autoCapitalize="characters"
              spellCheck={false}
              readOnly={isSubmitting}
            />
          )}
        </Campo>
        {error && (
          <p className="error" role="alert">
            {error}
          </p>
        )}
        <div className="acciones">
          <button type="submit" className="boton" disabled={isSubmitting}>
            {isSubmitting ? 'Guardando…' : 'Guardar'}
          </button>
          <button type="button" className="boton-secundario" disabled={isSubmitting} onClick={onCancelar}>
            Cancelar
          </button>
        </div>
      </form>
    </Dialogo>
  )
}

/** Lo que se le puede hacer a una serie sin abrir un formulario, y cómo se avisa. */
const ACCIONES = {
  predeterminada: {
    hacer: elegirSeriePredeterminada,
    aviso: (s: Serie) => `${nombreDe(s)} quedó como predeterminada.`,
  },
  desactivar: {
    hacer: desactivarSerie,
    aviso: (s: Serie) => `${nombreDe(s)} quedó desactivada; sus folios se conservan.`,
  },
  activar: { hacer: activarSerie, aviso: (s: Serie) => `${nombreDe(s)} quedó activa.` },
} as const

/**
 * RF-NUC-09 (S2, PR 6): Configuración › Series. Cada sucursal tiene sus series por tipo de documento y una predeterminada
 * en cada tipo; el prefijo solo cambia antes del primer folio.
 */
export default function Series() {
  const consultas = useQueryClient()
  const [sucursalId, setSucursalId] = useState('')
  const [abierto, setAbierto] = useState<{ serie?: Serie } | null>(null)
  const [confirmando, setConfirmando] = useState<string | null>(null)
  const [aviso, setAviso] = useState<string | null>(null)
  const sucursales = useQuery({
    queryKey: ['sucursales', 'todas'],
    queryFn: ({ signal }) => listarTodasLasSucursales(signal),
  })
  const { data, error, hasNextPage, isFetchingNextPage, fetchNextPage } = useInfiniteQuery({
    queryKey: [...CONSULTA, sucursalId],
    queryFn: ({ pageParam, signal }) => listarSeries(sucursalId || undefined, pageParam, signal),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (pagina) => pagina.siguienteCursor,
    // Al cambiar de sucursal se quedan las anteriores hasta que lleguen las nuevas.
    placeholderData: (previas) => previas,
  })

  const alCambiar = (mensaje: string) => {
    setAviso(mensaje)
    return consultas.invalidateQueries({ queryKey: CONSULTA })
  }

  const accion = useMutation({
    mutationFn: ({ cual, serie }: { cual: keyof typeof ACCIONES; serie: Serie }) => ACCIONES[cual].hacer(serie.id),
    onSuccess: (s, { cual }) => {
      setConfirmando(null)
      return alCambiar(ACCIONES[cual].aviso(s))
    },
  })

  function limpiar() {
    setAviso(null)
    setConfirmando(null)
    accion.reset()
  }

  if (!data || !sucursales.data) {
    const falla = error ?? sucursales.error
    return falla ? (
      <>
        <h1>Series de folios</h1>
        <p className="error" role="alert">
          {mensajeDeError(falla)}
        </p>
      </>
    ) : (
      <p className="cargando" role="status">
        Cargando series…
      </p>
    )
  }

  const series = data.pages.flatMap((p) => p.elementos)
  const activas = sucursales.data.filter((s) => s.activa)
  const varias = sucursales.data.length > 1
  const nombreDeSucursal = (id: string) => sucursales.data.find((s) => s.id === id)?.nombre
  const falla = accion.error ?? error

  return (
    <>
      <h1>Series de folios</h1>
      <p className="subtitle">
        Cada documento toma el siguiente folio de su serie, sin huecos ni repetidos. La predeterminada es la que se propone
        para su tipo de documento en su sucursal. Cada cambio queda en la bitácora.
      </p>
      {falla && (
        <p className="error" role="alert">
          {mensajeDeError(falla)}
        </p>
      )}
      {aviso && (
        <p className="aviso" role="status">
          {aviso}
        </p>
      )}
      {varias && (
        <div className="selector-de-funcion">
          <Campo etiqueta="Ver las de">
            {(control) => (
              <select
                {...control}
                value={sucursalId}
                onChange={(e) => {
                  limpiar()
                  setSucursalId(e.target.value)
                }}
              >
                <option value="">Todas las sucursales</option>
                {sucursales.data.map((s) => (
                  <option key={s.id} value={s.id}>
                    {s.nombre}
                  </option>
                ))}
              </select>
            )}
          </Campo>
        </div>
      )}
      <div className="acciones">
        <button
          type="button"
          className="boton"
          onClick={() => {
            limpiar()
            setAbierto({})
          }}
        >
          Agregar serie
        </button>
      </div>

      {abierto && (
        <FormularioDeSerie
          serie={abierto.serie}
          sucursales={activas}
          sucursalId={(activas.find((s) => s.id === sucursalId) ?? activas[0]).id}
          onCancelar={() => setAbierto(null)}
          onGuardada={(s) => {
            setAbierto(null)
            void alCambiar(abierto.serie ? `El prefijo quedó en ${s.prefijo}.` : `${nombreDe(s)} quedó agregada.`)
          }}
        />
      )}

      {series.length === 0 && <p className="nota">Todavía no hay series: agrega una para cada tipo de documento.</p>}
      <ul className="personas" aria-label="Series de la empresa">
        {series.map((s) => (
          <li key={s.id} className="card persona" aria-label={nombreDe(s)}>
            <div className="persona-datos">
              <strong>
                {s.prefijo} · {DOCUMENTOS[s.tipoDocumento].uno}{' '}
                {s.predeterminada && <span className="marca">Predeterminada</span>}
                {!s.activa && <span className="marca">Desactivada</span>}
              </strong>
              {varias && <span>Sucursal: {nombreDeSucursal(s.sucursalId)}</span>}
              <span>Siguiente folio: {s.siguienteFolio}</span>
            </div>

            {confirmando === s.id ? (
              <div className="persona-edicion" role="group" aria-label={`Confirmar desactivar ${nombreDe(s)}`}>
                <p>
                  Dejará de dar folios. Los que ya dio se conservan y, si vuelves a activarla, sigue en el {s.siguienteFolio}.
                </p>
                <div className="acciones">
                  <button
                    type="button"
                    className="boton peligro"
                    disabled={accion.isPending}
                    onClick={() => accion.mutate({ cual: 'desactivar', serie: s })}
                  >
                    Sí, desactivar
                  </button>
                  <button
                    type="button"
                    className="boton-secundario"
                    disabled={accion.isPending}
                    onClick={() => setConfirmando(null)}
                  >
                    Cancelar
                  </button>
                </div>
              </div>
            ) : (
              <div className="acciones">
                {s.activa && !s.predeterminada && (
                  <button
                    type="button"
                    className="boton-secundario"
                    disabled={accion.isPending}
                    onClick={() => {
                      limpiar()
                      accion.mutate({ cual: 'predeterminada', serie: s })
                    }}
                  >
                    Hacer predeterminada
                  </button>
                )}
                {Number(s.siguienteFolio) === 1 && (
                  <button
                    type="button"
                    className="boton-secundario"
                    disabled={accion.isPending}
                    onClick={() => {
                      limpiar()
                      setAbierto({ serie: s })
                    }}
                  >
                    Cambiar prefijo
                  </button>
                )}
                <button
                  type="button"
                  className="boton-secundario"
                  disabled={accion.isPending}
                  onClick={() => {
                    limpiar()
                    if (s.activa) setConfirmando(s.id)
                    else accion.mutate({ cual: 'activar', serie: s })
                  }}
                >
                  {s.activa ? 'Desactivar' : 'Activar'}
                </button>
              </div>
            )}
          </li>
        ))}
      </ul>
      {hasNextPage && (
        <div className="acciones">
          <button
            type="button"
            className="boton-secundario"
            disabled={isFetchingNextPage}
            onClick={() => void fetchNextPage()}
          >
            Cargar más
          </button>
        </div>
      )}
    </>
  )
}
