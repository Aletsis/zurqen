import { keepPreviousData, useInfiniteQuery, useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Link } from 'react-router-dom'
import { mensajeDeError } from '../../../compartido/api/errores.ts'
import Dialogo from '../../../compartido/componentes/Dialogo.tsx'
import TablaConCursor, { type Columna } from '../../../compartido/componentes/TablaConCursor.tsx'
import Campo from '../../../compartido/formularios/Campo.tsx'
import { useRetrasado } from '../../../compartido/formularios/useRetrasado.ts'
import { enPesos } from '../../../compartido/montos/monto.ts'
import { type FacturaDeLista, eliminarFactura, listarFacturas } from '../api.ts'
import { FACTURAS, useAvisosDeTimbrado } from '../consultas.ts'
import { ESTADOS, METODOS_DE_PAGO, RUTA_FACTURAS, enDia } from '../textos.ts'

/** RF-FAC-11: arriba del listado, qué hay que atender y el filtro para verlo. */
function PorAtender({ solo, onCambio }: { solo: boolean; onCambio: (solo: boolean) => void }) {
  const avisos = useAvisosDeTimbrado()
  if (!avisos || (avisos.porAtender === 0 && !solo)) return null
  return (
    <section className="aviso atencion" aria-label="Por atender">
      {avisos.pausas.map((p) => (
        <p key={p}>El timbrado está detenido: {p}</p>
      ))}
      <p>
        {avisos.porAtender === 1 ? '1 factura necesita' : `${avisos.porAtender} facturas necesitan`} atención: rechazadas,
        vencidas o detenidas por la cuenta del PAC.
      </p>
      <button type="button" className="boton-secundario" onClick={() => onCambio(!solo)}>
        {solo ? 'Ver todas' : 'Ver solo esas'}
      </button>
    </section>
  )
}

/** Pide confirmación: un borrador eliminado no se recupera. */
function ConfirmarEliminacion(props: { factura: FacturaDeLista; onEliminada: () => void; onCancelar: () => void }) {
  const { factura, onEliminada, onCancelar } = props
  const eliminacion = useMutation({ mutationFn: () => eliminarFactura(factura.id), onSuccess: onEliminada })
  return (
    <Dialogo titulo={`Eliminar el borrador de ${factura.cliente}`} cerrable={!eliminacion.isPending} onCerrar={onCancelar}>
      <p>
        Es por {enPesos(factura.total)}. No tiene folio ni validez fiscal, así que no hay que cancelarlo ante el SAT. No se
        puede recuperar.
      </p>
      {eliminacion.error && (
        <p className="error" role="alert">
          {mensajeDeError(eliminacion.error)}
        </p>
      )}
      <div className="acciones">
        <button
          type="button"
          className="boton peligro"
          disabled={eliminacion.isPending}
          onClick={() => eliminacion.mutate()}
        >
          Sí, eliminar
        </button>
        <button type="button" className="boton-secundario" disabled={eliminacion.isPending} onClick={onCancelar}>
          Cancelar
        </button>
      </div>
    </Dialogo>
  )
}

const COLUMNAS: readonly Columna<FacturaDeLista>[] = [
  {
    titulo: 'Cliente',
    celda: (f) => (
      <>
        <Link to={`${RUTA_FACTURAS}/${f.id}`}>{f.cliente}</Link>
        <small className="ayuda">{f.rfc ?? 'Sin datos fiscales'}</small>
      </>
    ),
  },
  // Junto al cliente, para que en el teléfono se vea sin desplazar la tabla.
  { titulo: 'Estado', celda: (f) => ESTADOS[f.estado] },
  { titulo: 'Folio', celda: (f) => f.folio ?? 'Sin folio' },
  { titulo: 'Total', numerica: true, celda: (f) => <span className="monto">{enPesos(f.total)}</span> },
  { titulo: 'Creada', celda: (f) => enDia(f.creadaEn) },
  { titulo: 'Pago', celda: (f) => METODOS_DE_PAGO[f.metodoPago] },
]

export default function ListaDeFacturas({ captura }: { captura: boolean }) {
  const consultas = useQueryClient()
  const [texto, setTexto] = useState('')
  const buscar = useRetrasado(texto.trim())
  const [soloPorAtender, setSoloPorAtender] = useState(false)
  const [porEliminar, setPorEliminar] = useState<FacturaDeLista | null>(null)
  const [aviso, setAviso] = useState<string | null>(null)
  const { data, error, hasNextPage, isFetchingNextPage, isPlaceholderData, fetchNextPage } = useInfiniteQuery({
    queryKey: [...FACTURAS, 'lista', buscar, soloPorAtender],
    queryFn: ({ pageParam, signal }) => listarFacturas(buscar, soloPorAtender, pageParam, signal),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (pagina) => pagina.siguienteCursor,
    // Mientras llega la búsqueda nueva se sigue viendo la anterior.
    placeholderData: keepPreviousData,
  })

  const acciones: Columna<FacturaDeLista> = {
    titulo: 'Acciones',
    tituloOculto: true,
    celda: (factura) =>
      factura.estado === 'Borrador' && (
        <div className="acciones">
          <button
            type="button"
            className="boton-secundario"
            aria-label={`Eliminar el borrador de ${factura.cliente}`}
            onClick={() => {
              setAviso(null)
              setPorEliminar(factura)
            }}
          >
            Eliminar
          </button>
        </div>
      ),
  }

  return (
    <>
      <h1>Facturas</h1>
      <p className="subtitle">
        Se guardan como borrador y toman su folio al timbrarlas. Cada cambio queda en la bitácora.
      </p>
      {aviso && (
        <p className="aviso" role="status">
          {aviso}
        </p>
      )}
      <PorAtender solo={soloPorAtender} onCambio={setSoloPorAtender} />
      <div className="barra-de-listado">
        <Campo etiqueta="Buscar por folio, cliente o RFC">
          {(control) => (
            <input
              {...control}
              type="search"
              value={texto}
              maxLength={100}
              onChange={(e) => setTexto(e.target.value)}
            />
          )}
        </Campo>
        {captura && (
          <>
            <Link className="boton" to={`${RUTA_FACTURAS}/nueva`}>
              Nueva factura
            </Link>
            <Link className="boton-secundario" to={`${RUTA_FACTURAS}/nueva-global`}>
              Factura global
            </Link>
          </>
        )}
      </div>

      {porEliminar && (
        <ConfirmarEliminacion
          factura={porEliminar}
          onCancelar={() => setPorEliminar(null)}
          onEliminada={() => {
            setPorEliminar(null)
            setAviso(`Se eliminó el borrador de ${porEliminar.cliente}.`)
            void consultas.invalidateQueries({ queryKey: FACTURAS })
          }}
        />
      )}

      {error && (
        <p className="error" role="alert">
          {mensajeDeError(error)}
        </p>
      )}
      {data ? (
        <TablaConCursor
          etiqueta="Facturas de la empresa"
          columnas={captura ? [...COLUMNAS, acciones] : COLUMNAS}
          filas={data.pages.flatMap((p) => p.elementos)}
          vacia={
            buscar !== ''
              ? `Nada coincide con «${buscar}».`
              : soloPorAtender
                ? 'Ninguna factura necesita atención.'
                : 'Todavía no hay facturas.'
          }
          actualizando={isPlaceholderData}
          hayMas={hasNextPage}
          cargandoMas={isFetchingNextPage}
          onCargarMas={() => void fetchNextPage()}
        />
      ) : (
        !error && (
          <p className="cargando" role="status">
            Cargando facturas…
          </p>
        )
      )}
    </>
  )
}
