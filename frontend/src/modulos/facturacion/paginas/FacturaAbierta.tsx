import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Link, useLocation, useNavigate, useParams } from 'react-router-dom'
import { mensajeDeError } from '../../../compartido/api/errores.ts'
import { type Factura, crearFactura, editarFactura, obtenerFactura, obtenerOpciones } from '../api.ts'
import { RUTA_FACTURAS } from '../textos.ts'
import DetalleDeFactura from './DetalleDeFactura.tsx'
import FormularioDeFactura from './FormularioDeFactura.tsx'

const GUARDADO = 'Borrador guardado.'

const Volver = () => (
  <p>
    <Link to={RUTA_FACTURAS}>‹ Facturas</Link>
  </p>
)

const Falla = ({ error }: { error: unknown }) => (
  <p className="error" role="alert">
    {mensajeDeError(error)}
  </p>
)

const Cargando = () => (
  <p className="cargando" role="status">
    Cargando la factura…
  </p>
)

/** Las sucursales y series para elegir; se leen cada vez, porque pudieron cambiar en Configuración. */
const useOpciones = (captura: boolean) =>
  useQuery({
    queryKey: ['opciones-de-factura'],
    queryFn: ({ signal }) => obtenerOpciones(signal),
    enabled: captura,
  })

export function FacturaNueva() {
  const navegar = useNavigate()
  const { data: opciones, error } = useOpciones(true)
  return (
    <>
      <Volver />
      <h1>Nueva factura</h1>
      <p className="subtitle">Se guarda como borrador: no toma folio y la puedes cambiar o eliminar.</p>
      {error && <Falla error={error} />}
      {opciones ? (
        <FormularioDeFactura
          opciones={opciones}
          onGuardar={async (datos) => {
            const { id } = await crearFactura(datos)
            await navegar(`${RUTA_FACTURAS}/${id}`, { replace: true, state: { aviso: GUARDADO } })
          }}
        />
      ) : (
        !error && <Cargando />
      )}
    </>
  )
}

/** Lo que falta para poder timbrarla; no impide guardarla. */
function Avisos({ factura }: { factura: Factura }) {
  if (factura.avisos.length === 0) return null
  return (
    <section className="aviso" aria-label="Antes de timbrar">
      <p>Antes de timbrarla hay que corregir:</p>
      <ul>
        {factura.avisos.map((a) => (
          <li key={a}>{a}</li>
        ))}
      </ul>
    </section>
  )
}

function Abierta({ id, captura }: { id: string; captura: boolean }) {
  const consultas = useQueryClient()
  const { state } = useLocation()
  const [aviso, setAviso] = useState<string | null>((state as { aviso?: string } | null)?.aviso ?? null)
  // Siempre la de ahora: el formulario toma sus valores al montarse y no debe partir de una copia vieja.
  const { data, error, isFetchedAfterMount } = useQuery({
    queryKey: ['factura', id],
    queryFn: ({ signal }) => obtenerFactura(id, signal),
    refetchOnMount: 'always',
  })
  const { data: opciones, error: sinOpciones } = useOpciones(captura)
  const falla = error ?? sinOpciones
  const lista = isFetchedAfterMount && data && (!captura || opciones)

  return (
    <>
      <Volver />
      <h1>{data ? `Factura de ${data.cliente.nombre}` : 'Factura'}</h1>
      <p className="subtitle">Borrador: sin folio ni validez fiscal.</p>
      {aviso && (
        <p className="aviso" role="status">
          {aviso}
        </p>
      )}
      {falla && <Falla error={falla} />}
      {lista && !falla ? (
        <>
          <Avisos factura={data} />
          {opciones ? (
            <FormularioDeFactura
              factura={data}
              opciones={opciones}
              onGuardar={async (datos) => {
                setAviso(null)
                consultas.setQueryData(['factura', id], await editarFactura(id, datos))
                setAviso(GUARDADO)
              }}
            />
          ) : (
            <DetalleDeFactura factura={data} />
          )}
        </>
      ) : (
        !falla && <Cargando />
      )}
    </>
  )
}

/** Una factura guardada: quien la captura la edita; quien solo ve facturas la consulta. */
export default function FacturaAbierta({ captura }: { captura: boolean }) {
  const { id = '' } = useParams()
  return <Abierta key={id} id={id} captura={captura} />
}
