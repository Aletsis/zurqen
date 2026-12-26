import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { Link, useLocation, useNavigate, useParams } from 'react-router-dom'
import { mensajeDeError } from '../../../compartido/api/errores.ts'
import {
  type Factura,
  crearFactura,
  crearFacturaGlobal,
  editarFactura,
  editarFacturaGlobal,
  obtenerFactura,
  obtenerOpciones,
} from '../api.ts'
import { FACTURAS } from '../consultas.ts'
import { RUTA_FACTURAS } from '../textos.ts'
import Descargas from './Descargas.tsx'
import DetalleDeFactura from './DetalleDeFactura.tsx'
import FormularioDeFactura from './FormularioDeFactura.tsx'
import FormularioDeFacturaGlobal from './FormularioDeFacturaGlobal.tsx'
import { ConfirmarDescarte, ConfirmarTimbrado, SeguimientoDelTimbrado } from './Timbrado.tsx'

const GUARDADO = 'Borrador guardado.'

const Volver = () => (
  <p className="volver">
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

/** RF-FAC-14: las ventas de un periodo a quien no pidió factura. */
export function FacturaGlobalNueva() {
  const navegar = useNavigate()
  const { data: opciones, error } = useOpciones(true)
  return (
    <>
      <Volver />
      <h1>Nueva factura global</h1>
      <p className="subtitle">
        Una sola factura al público en general por las ventas que nadie pidió facturar. Se guarda como borrador.
      </p>
      {error && <Falla error={error} />}
      {opciones ? (
        <FormularioDeFacturaGlobal
          opciones={opciones}
          onGuardar={async (datos) => {
            const { id } = await crearFacturaGlobal(datos)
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
    <section className="aviso atencion" aria-label="Antes de timbrar">
      <p>Antes de timbrarla hay que corregir:</p>
      <ul>
        {factura.avisos.map((a) => (
          <li key={a}>{a}</li>
        ))}
      </ul>
    </section>
  )
}

/** Cada cuánto se ve si el PAC ya contestó, y cuántas veces: 5 minutos, para no mantener abierta la sesión (RNF-SEG-04). */
const CADA = 3000
const VECES = 100

/** También cuentan las fallidas: si no, con el servidor contestando errores se preguntaría sin fin. */
const lecturas = (consulta: { dataUpdateCount: number; errorUpdateCount: number } | undefined) =>
  consulta ? consulta.dataUpdateCount + consulta.errorUpdateCount : 0

const queEs = ({ estado, pac }: Factura): string => {
  switch (estado) {
    case 'Borrador':
      return 'Borrador: sin folio ni validez fiscal.'
    case 'PorTimbrar':
      return 'Por timbrar: ya tiene folio, así que no se edita ni se elimina. Todavía no tiene validez fiscal.'
    case 'Timbrada':
      return pac?.ambiente === 'Produccion'
        ? 'Timbrada: es un comprobante fiscal y ya no cambia.'
        : 'Timbrada en el ambiente de pruebas: no tiene validez fiscal.'
    case 'Rechazada':
      return 'Rechazada: sin validez fiscal. Corrígela y tímbrala otra vez con su mismo folio, o descártala.'
    case 'Vencida':
      return 'Vencida: sin validez fiscal.'
    case 'Descartada':
      return 'Descartada: sin validez fiscal. Conserva su folio y ya no se timbra.'
  }
}

type DialogoAbierto = 'timbrar' | 'descartar' | null

function Abierta({ id, captura }: { id: string; captura: boolean }) {
  const consultas = useQueryClient()
  const { state } = useLocation()
  const llave = ['factura', id]
  const [aviso, setAviso] = useState<string | null>((state as { aviso?: string } | null)?.aviso ?? null)
  const [corrigiendo, setCorrigiendo] = useState(false)
  const [corregida, setCorregida] = useState(false)
  const [sinGuardar, setSinGuardar] = useState(false)
  const [dialogo, setDialogo] = useState<DialogoAbierto>(null)
  const hastaAhora = () => lecturas(consultas.getQueryState(llave))
  const [desde, setDesde] = useState(hastaAhora)
  // Siempre la de ahora: el formulario toma sus valores al montarse y no debe partir de una copia vieja.
  const { data, error, isFetchedAfterMount } = useQuery({
    queryKey: llave,
    queryFn: ({ signal }) => obtenerFactura(id, signal),
    refetchOnMount: 'always',
    refetchInterval: ({ state: consulta }) => {
      const seguimiento = consulta.data?.seguimiento
      return seguimiento?.proximoIntentoEn && !seguimiento.pausa && lecturas(consulta) - desde < VECES ? CADA : false
    },
  })
  const { data: opciones, error: sinOpciones } = useOpciones(captura)
  const estado = data?.estado
  const pausa = data?.seguimiento?.pausa
  // Lo que se corrige es una factura con folio que se sabe que no está timbrada (RF-FAC-11).
  const corregible = captura && data?.puedeCorregirse === true
  const editable = (captura && estado === 'Borrador') || (corregible && corrigiendo)
  // Mandarla igual volvería a rechazarse: lo primero es corregirla.
  const faltaCorregir = estado === 'Rechazada' && !corregida
  const falla = error ?? (editable ? sinOpciones : null)
  const lista = isFetchedAfterMount && data && (!editable || opciones)

  // El PAC contestó o se detuvo la cuenta: también cambian el listado y el contador del menú.
  useEffect(() => {
    void consultas.invalidateQueries({ queryKey: FACTURAS })
  }, [consultas, estado, pausa])

  function mostrar(factura: Factura, texto: string | null, seCorrigio = false) {
    consultas.setQueryData(llave, factura)
    void consultas.invalidateQueries({ queryKey: FACTURAS })
    setDesde(hastaAhora())
    setAviso(texto)
    setCorrigiendo(false)
    setCorregida(seCorrigio)
    setDialogo(null)
  }

  function trasGuardar(guardada: Factura) {
    // Con folio, lo dice el seguimiento.
    mostrar(guardada, corregible ? null : GUARDADO, corregible)
  }

  const abrir = (cual: DialogoAbierto) => {
    setAviso(null)
    setDialogo(cual)
  }

  return (
    <>
      <Volver />
      <h1>{[data?.global ? 'Factura global' : 'Factura', data?.emision?.folio, data && !data.global && `de ${data.cliente.nombre}`].filter(Boolean).join(' ')}</h1>
      {data && <p className="subtitle">{queEs(data)}</p>}
      {aviso && (
        <p className="aviso" role="status">
          {aviso}
        </p>
      )}
      {falla && <Falla error={falla} />}
      {lista && !falla ? (
        <>
          <SeguimientoDelTimbrado
            factura={data}
            captura={captura}
            corregida={corregible && corregida}
            onCambio={(f) => mostrar(f, null)}
          />
          {data.motivoDeDescarte && <p>Motivo: {data.motivoDeDescarte}</p>}
          <Avisos factura={data} />
          {estado === 'Timbrada' && <Descargas factura={data} />}
          {captura && (estado === 'Borrador' || corregible) && (
            <div className="acciones">
              {corregible && !corrigiendo && (
                <button
                  type="button"
                  className={faltaCorregir ? 'boton' : 'boton-secundario'}
                  onClick={() => {
                    setAviso(null)
                    setCorrigiendo(true)
                  }}
                >
                  Corregir
                </button>
              )}
              <button
                type="button"
                className={faltaCorregir ? 'boton-secundario' : 'boton'}
                disabled={data.avisos.length > 0 || (editable && sinGuardar)}
                onClick={() => abrir('timbrar')}
              >
                {corregible ? 'Timbrar otra vez' : 'Timbrar'}
              </button>
              {corregible && (
                <button type="button" className="boton-secundario" onClick={() => abrir('descartar')}>
                  Descartar
                </button>
              )}
              {editable && sinGuardar && <span className="ayuda">Guarda los cambios para poder timbrarla.</span>}
            </div>
          )}
          {editable && opciones && data.global ? (
            <FormularioDeFacturaGlobal
              factura={data}
              opciones={opciones}
              onCambio={setSinGuardar}
              onGuardar={async (datos) => {
                setAviso(null)
                trasGuardar(await editarFacturaGlobal(id, datos))
              }}
            />
          ) : editable && opciones ? (
            <FormularioDeFactura
              factura={data}
              opciones={opciones}
              onCambio={setSinGuardar}
              onGuardar={async (datos) => {
                setAviso(null)
                trasGuardar(await editarFactura(id, datos))
              }}
            />
          ) : (
            <DetalleDeFactura factura={data} />
          )}
          {dialogo === 'timbrar' && (
            <ConfirmarTimbrado factura={data} onHecho={(f) => mostrar(f, null)} onCancelar={() => setDialogo(null)} />
          )}
          {dialogo === 'descartar' && (
            <ConfirmarDescarte
              factura={data}
              onHecho={(f) => mostrar(f, 'Factura descartada.')}
              onCancelar={() => setDialogo(null)}
            />
          )}
        </>
      ) : (
        !falla && <Cargando />
      )}
    </>
  )
}

/** Una factura guardada: quien captura edita el borrador, lo timbra y corrige lo que el PAC no timbró; lo demás se consulta. */
export default function FacturaAbierta({ captura }: { captura: boolean }) {
  const { id = '' } = useParams()
  return <Abierta key={id} id={id} captura={captura} />
}
