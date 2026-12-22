import { useInfiniteQuery, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { mensajeDeError } from '../../../compartido/api/errores.ts'
import Dialogo from '../../../compartido/componentes/Dialogo.tsx'
import CamposDeDireccion from '../../../compartido/direcciones/CamposDeDireccion.tsx'
import {
  CAMPOS_DE_DIRECCION,
  type ValoresDeDireccion,
  lineaDeDireccion,
  valoresDeDireccion,
} from '../../../compartido/direcciones/direccion.ts'
import Campo from '../../../compartido/formularios/Campo.tsx'
import { mostrarErrores } from '../../../compartido/formularios/errores.ts'
import {
  type Sucursal,
  activarSucursal,
  crearSucursal,
  desactivarSucursal,
  editarSucursal,
  listarSucursales,
  obtenerEmpresa,
} from '../api.ts'

const CONSULTA = ['sucursales']

const CAMPOS = ['clave', 'nombre', ...CAMPOS_DE_DIRECCION.map((c) => `direccion.${c}` as const)] as const

type Valores = { clave: string; nombre: string; direccion: ValoresDeDireccion }

/** Alta (sin `sucursal`) o edición de una sucursal; los errores del servidor van en su campo. */
function FormularioDeSucursal(props: {
  sucursal?: Sucursal
  onGuardada: (guardada: Sucursal) => void
  onCancelar: () => void
}) {
  const { sucursal, onGuardada, onCancelar } = props
  const titulo = sucursal ? `Editar ${sucursal.nombre}` : 'Agregar sucursal'
  const [error, setError] = useState<string | null>(null)
  // Solo para ofrecer copiar su domicilio: si no se puede leer, la dirección se captura a mano.
  const { data: empresa } = useQuery({ queryKey: ['empresa'], queryFn: ({ signal }) => obtenerEmpresa(signal) })
  const domicilioFiscal = empresa?.domicilio
  const form = useForm<Valores>({
    defaultValues: {
      clave: sucursal?.clave ?? '',
      nombre: sucursal?.nombre ?? '',
      // Sin la dirección completa, la sucursal solo tiene su código postal.
      direccion: { ...valoresDeDireccion(sucursal?.direccion), codigoPostal: sucursal?.codigoPostal ?? '' },
    },
  })
  const { errors, isSubmitting } = form.formState

  const guardar = form.handleSubmit(async (datos) => {
    setError(null)
    try {
      onGuardada(await (sucursal ? editarSucursal(sucursal.id, datos) : crearSucursal(datos)))
    } catch (e) {
      setError(mostrarErrores(e, CAMPOS, form.setError))
    }
  })

  return (
    <Dialogo titulo={titulo} cerrable={!isSubmitting} onCerrar={onCancelar}>
      <form aria-label={titulo} onSubmit={(e) => void guardar(e)}>
        <Campo
          etiqueta="Clave"
          error={errors.clave?.message}
          ayuda="Hasta 10 letras, números o guiones; no se repite en la empresa."
        >
          {(control) => (
            <input
              {...control}
              {...form.register('clave')}
              required
              maxLength={10}
              autoCapitalize="characters"
              spellCheck={false}
              readOnly={isSubmitting}
            />
          )}
        </Campo>
        <Campo etiqueta="Nombre" error={errors.nombre?.message}>
          {(control) => (
            <input {...control} {...form.register('nombre')} required maxLength={100} readOnly={isSubmitting} />
          )}
        </Campo>
        {domicilioFiscal && (
          <button
            type="button"
            className="boton-secundario"
            disabled={isSubmitting}
            onClick={() => form.setValue('direccion', valoresDeDireccion(domicilioFiscal))}
          >
            Usar el domicilio fiscal
          </button>
        )}
        <CamposDeDireccion
          form={form}
          prefijo="direccion"
          titulo="Dirección"
          deshabilitado={isSubmitting}
          ayuda="Su código postal es el lugar de expedición de las facturas de esta sucursal."
        />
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

/**
 * RF-NUC-14 (S2, PR 4): Configuración › Sucursales. La empresa nace con "Matriz" y siempre conserva una activa;
 * desactivar pide confirmación y no borra datos.
 */
export default function Sucursales() {
  const consultas = useQueryClient()
  const [abierto, setAbierto] = useState<{ sucursal?: Sucursal } | null>(null)
  const [confirmando, setConfirmando] = useState<string | null>(null)
  const [aviso, setAviso] = useState<string | null>(null)
  const { data, error, hasNextPage, isFetchingNextPage, fetchNextPage } = useInfiniteQuery({
    queryKey: CONSULTA,
    queryFn: ({ pageParam, signal }) => listarSucursales(pageParam, signal),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (pagina) => pagina.siguienteCursor,
  })

  const alCambiar = (mensaje: string) => {
    setAviso(mensaje)
    return consultas.invalidateQueries({ queryKey: CONSULTA })
  }

  const estado = useMutation({
    mutationFn: (s: Sucursal) => (s.activa ? desactivarSucursal(s.id) : activarSucursal(s.id)),
    onSuccess: (s) => {
      setConfirmando(null)
      return alCambiar(s.activa ? `${s.nombre} quedó activa.` : `${s.nombre} quedó desactivada; sus datos se conservan.`)
    },
  })

  function limpiar() {
    setAviso(null)
    estado.reset()
  }

  if (!data) {
    return error ? (
      <>
        <h1>Sucursales</h1>
        <p className="error" role="alert">
          {mensajeDeError(error)}
        </p>
      </>
    ) : (
      <p className="cargando" role="status">
        Cargando sucursales…
      </p>
    )
  }

  const sucursales = data.pages.flatMap((p) => p.elementos)
  // Con más páginas por leer puede haber otra activa que aún no se ve; el servidor decide.
  const unaSolaActiva = !hasNextPage && sucursales.filter((s) => s.activa).length === 1
  const falla = estado.error ?? error

  return (
    <>
      <h1>Sucursales</h1>
      <p className="subtitle">
        Desde dónde opera la empresa. El lugar y la hora de expedición de cada factura salen del código postal de su
        sucursal, no del domicilio fiscal. Cada cambio queda en la bitácora.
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
      <div className="acciones">
        <button
          type="button"
          className="boton"
          onClick={() => {
            limpiar()
            setAbierto({})
          }}
        >
          Agregar sucursal
        </button>
      </div>

      {abierto && (
        <FormularioDeSucursal
          sucursal={abierto.sucursal}
          onCancelar={() => setAbierto(null)}
          onGuardada={(s) => {
            setAbierto(null)
            void alCambiar(abierto.sucursal ? `Datos de ${s.nombre} guardados.` : `${s.nombre} quedó agregada.`)
          }}
        />
      )}

      <ul className="personas" aria-label="Sucursales de la empresa">
        {sucursales.map((s) => {
          const esLaUnica = s.activa && unaSolaActiva
          return (
            <li key={s.id} className="card persona" aria-label={s.nombre}>
              <div className="persona-datos">
                <strong>{s.nombre}</strong>
                <span>Clave: {s.clave}</span>
                <span>Código postal de expedición: {s.codigoPostal}</span>
                {s.direccion ? (
                  <span>{lineaDeDireccion(s.direccion)}</span>
                ) : (
                  <span>
                    <span className="etiqueta suelta">Falta la dirección completa</span>
                  </span>
                )}
                {!s.activa && (
                  <span>
                    <span className="marca">Desactivada</span>
                  </span>
                )}
                {esLaUnica && <span>Es la única activa; para desactivarla, primero activa o agrega otra.</span>}
              </div>

              {confirmando === s.id ? (
                <div className="persona-edicion" role="group" aria-label={`Confirmar desactivar ${s.nombre}`}>
                  <p>
                    {s.nombre} dejará de usarse en documentos nuevos. Sus datos se conservan y puedes volver a activarla.
                  </p>
                  <div className="acciones">
                    <button
                      type="button"
                      className="boton peligro"
                      disabled={estado.isPending}
                      onClick={() => estado.mutate(s)}
                    >
                      Sí, desactivar
                    </button>
                    <button
                      type="button"
                      className="boton-secundario"
                      disabled={estado.isPending}
                      onClick={() => setConfirmando(null)}
                    >
                      Cancelar
                    </button>
                  </div>
                </div>
              ) : (
                <div className="acciones">
                  <button
                    type="button"
                    className="boton-secundario"
                    disabled={estado.isPending}
                    onClick={() => {
                      limpiar()
                      setAbierto({ sucursal: s })
                    }}
                  >
                    Editar
                  </button>
                  <button
                    type="button"
                    className="boton-secundario"
                    disabled={estado.isPending || esLaUnica}
                    onClick={() => {
                      limpiar()
                      if (s.activa) setConfirmando(s.id)
                      else estado.mutate(s)
                    }}
                  >
                    {s.activa ? 'Desactivar' : 'Activar'}
                  </button>
                </div>
              )}
            </li>
          )
        })}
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
