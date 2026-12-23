import { useEffect, useMemo, useState } from 'react'
import { useSesion } from '../../../compartido/sesion/contexto.ts'
import type { Permiso } from '../../../compartido/sesion/permisos.ts'
import { type MatrizDePermisos, cambiarPermisos, obtenerPermisos } from '../api.ts'
import { CANDADO } from '../textos.ts'
import { ConfirmarEliminacion, FormularioDeFuncion } from './DialogosDeFuncion.tsx'

type Carga =
  | { tipo: 'cargando' }
  | { tipo: 'error'; mensaje: string }
  | { tipo: 'lista'; matriz: MatrizDePermisos }

type Funcion = MatrizDePermisos['funciones'][number]
type Descripcion = MatrizDePermisos['catalogo'][number]
type Eleccion = { funcionId: string; permisos: Permiso[]; segundoFactorObligatorio: boolean }

const NOMBRES_DE_PLANTILLAS = { Ventas: 'Ventas', Administracion: 'Administración', Direccion: 'Dirección' } as const

/** Lo que Dirección eligió para cada función, en el mismo orden que la matriz. */
const borradorDe = (matriz: MatrizDePermisos): Eleccion[] =>
  matriz.funciones.map((f) => ({
    funcionId: f.id,
    permisos: f.permisos.filter((p) => p.concedido).map((p) => p.permiso),
    segundoFactorObligatorio: f.segundoFactor.obligatorio,
  }))

const mismo = (a: Eleccion, b: Eleccion) =>
  a.segundoFactorObligatorio === b.segundoFactorObligatorio &&
  a.permisos.length === b.permisos.length &&
  a.permisos.every((p) => b.permisos.includes(p))

/** Los permisos del catálogo agrupados, en el orden en que llegan. */
function porGrupo(catalogo: readonly Descripcion[]): [string, Descripcion[]][] {
  const grupos = new Map<string, Descripcion[]>()
  for (const descripcion of catalogo) {
    grupos.set(descripcion.grupo, [...(grupos.get(descripcion.grupo) ?? []), descripcion])
  }
  return [...grupos]
}

const origenDe = (funcion: Funcion) =>
  funcion.plantilla
    ? `Basada en la plantilla ${NOMBRES_DE_PLANTILLAS[funcion.plantilla]}.`
    : 'Sin plantilla: empezó sin permisos.'

const SIN_DATOS = { conCandado: false, predeterminado: false }

const mensajeDe = (e: unknown) => (e instanceof Error ? e.message : 'No se pudo completar la operación.')

/**
 * RF-NUC-03 (S1, D5 y D6): Dirección elige qué puede hacer cada función de su empresa y a cuáles exige segundo
 * factor. Se edita una función a la vez, con sus permisos agrupados como los describe el catálogo del servidor, así que
 * la pantalla crece sin cambios cuando hay más funciones o más permisos. Los candados se muestran deshabilitados.
 * También agrega, renombra y elimina funciones propias; lo que no se ha guardado en otras se conserva.
 */
export default function FuncionesYPermisos() {
  const { recargar } = useSesion()
  const [carga, setCarga] = useState<Carga>({ tipo: 'cargando' })
  const [borrador, setBorrador] = useState<Eleccion[]>([])
  const [seleccionada, setSeleccionada] = useState(0)
  const [abierto, setAbierto] = useState<'agregar' | 'renombrar' | 'eliminar' | null>(null)
  const [guardando, setGuardando] = useState(false)
  const [aviso, setAviso] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    const ctrl = new AbortController()
    obtenerPermisos(ctrl.signal).then(
      (matriz) => {
        setCarga({ tipo: 'lista', matriz })
        setBorrador(borradorDe(matriz))
      },
      (e: unknown) => {
        if (!ctrl.signal.aborted) setCarga({ tipo: 'error', mensaje: mensajeDe(e) })
      },
    )
    return () => ctrl.abort()
  }, [])

  const guardado = useMemo(() => (carga.tipo === 'lista' ? borradorDe(carga.matriz) : []), [carga])
  const cambiadas = borrador.filter((f, i) => !mismo(f, guardado[i]))

  if (carga.tipo === 'cargando') {
    return (
      <p className="cargando" role="status">
        Cargando permisos…
      </p>
    )
  }

  if (carga.tipo === 'error') {
    return (
      <>
        <h1>Funciones y permisos</h1>
        <p className="error" role="alert">
          {carga.mensaje}
        </p>
      </>
    )
  }

  const { matriz } = carga
  const sinCambios = cambiadas.length === 0 || guardando
  const funcion = matriz.funciones[seleccionada]
  const elegida = borrador[seleccionada]

  function cambiar(cambio: (f: Eleccion) => Eleccion) {
    setAviso(null)
    setError(null)
    setBorrador((actual) => actual.map((f, i) => (i === seleccionada ? cambio(f) : f)))
  }

  const abrir = (dialogo: 'agregar' | 'renombrar' | 'eliminar') => {
    setAviso(null)
    setError(null)
    setAbierto(dialogo)
  }

  /** Muestra la matriz que quedó y elige esa función; sin ella (se eliminó), la primera. */
  function mostrar(nueva: MatrizDePermisos, funcionId: string | undefined, mensaje: string) {
    const sinGuardar = new Map(cambiadas.map((f) => [f.funcionId, f]))
    setCarga({ tipo: 'lista', matriz: nueva })
    setBorrador(borradorDe(nueva).map((f) => sinGuardar.get(f.funcionId) ?? f))
    setSeleccionada(Math.max(0, nueva.funciones.findIndex((f) => f.id === funcionId)))
    setAbierto(null)
    setAviso(mensaje)
  }

  function agregada(nueva: MatrizDePermisos) {
    const anteriores = matriz.funciones.map((f) => f.id)
    const agregada = nueva.funciones.find((f) => !anteriores.includes(f.id))
    mostrar(nueva, agregada?.id, `Función ${agregada?.nombre} agregada. Revisa sus permisos y asígnala en Usuarios.`)
  }

  const alternarPermiso = (permiso: Permiso) =>
    cambiar((f) => ({
      ...f,
      permisos: f.permisos.includes(permiso) ? f.permisos.filter((p) => p !== permiso) : [...f.permisos, permiso],
    }))

  const alternarSegundoFactor = () => cambiar((f) => ({ ...f, segundoFactorObligatorio: !f.segundoFactorObligatorio }))

  async function guardar() {
    // Para llegar aquí hubo un cambio, y cada cambio ya borró el aviso y el error anteriores.
    setGuardando(true)
    try {
      const nueva = await cambiarPermisos(cambiadas)
      setCarga({ tipo: 'lista', matriz: nueva })
      setBorrador(borradorDe(nueva))
      setAviso('Cambios guardados. Aplican en el siguiente clic de cada persona.')
      await recargar()
    } catch (e) {
      setError(mensajeDe(e))
    }
    setGuardando(false)
  }

  // Tras guardar no hay cambios que descartar, así que solo puede quedar un error.
  function descartar() {
    setError(null)
    setBorrador(guardado)
  }

  return (
    <>
      <h1>Funciones y permisos</h1>
      <p className="subtitle">
        Elige qué puede hacer cada función en tu empresa. Una persona con varias funciones suma sus permisos.
      </p>
      <div className="campo selector-de-funcion">
        <label htmlFor="funcion">Función</label>
        <select
          id="funcion"
          value={seleccionada}
          aria-describedby="origen-de-funcion"
          onChange={(e) => setSeleccionada(Number(e.target.value))}
        >
          {matriz.funciones.map((f, i) => (
            <option key={f.id} value={i}>
              {mismo(borrador[i], guardado[i]) ? f.nombre : `${f.nombre} (sin guardar)`}
            </option>
          ))}
        </select>
        <small id="origen-de-funcion">{origenDe(funcion)}</small>
      </div>
      <div className="acciones acciones-de-funcion">
        <button type="button" className="boton-secundario" disabled={guardando} onClick={() => abrir('agregar')}>
          Agregar función
        </button>
        {funcion.plantilla !== 'Direccion' && (
          <>
            <button type="button" className="boton-secundario" disabled={guardando} onClick={() => abrir('renombrar')}>
              Renombrar
            </button>
            <button type="button" className="boton-secundario" disabled={guardando} onClick={() => abrir('eliminar')}>
              Eliminar
            </button>
          </>
        )}
      </div>
      {abierto === 'agregar' && <FormularioDeFuncion onCancelar={() => setAbierto(null)} onGuardada={agregada} />}
      {abierto === 'renombrar' && (
        <FormularioDeFuncion
          funcion={funcion}
          onCancelar={() => setAbierto(null)}
          onGuardada={(m) => mostrar(m, funcion.id, 'Nombre de la función guardado.')}
        />
      )}
      {abierto === 'eliminar' && (
        <ConfirmarEliminacion
          funcion={funcion}
          onCancelar={() => setAbierto(null)}
          onEliminada={(m) => mostrar(m, undefined, `Función ${funcion.nombre} eliminada.`)}
        />
      )}
      <div className="card">
        {porGrupo(matriz.catalogo).map(([grupo, descripciones]) => (
          <fieldset key={grupo} className="grupo-de-permisos">
            <legend>{grupo}</legend>
            {descripciones.map((d) => {
              // El servidor manda todos los permisos del catálogo para cada función.
              const actual = funcion.permisos.find((p) => p.permiso === d.permiso) ?? SIN_DATOS
              const marcado = elegida.permisos.includes(d.permiso)
              return (
                <label key={d.permiso} className="permiso" title={actual.conCandado ? CANDADO : undefined}>
                  <input
                    type="checkbox"
                    checked={marcado}
                    disabled={actual.conCandado || guardando}
                    aria-labelledby={`nombre-${d.permiso}`}
                    aria-describedby={`descripcion-${d.permiso}`}
                    onChange={() => alternarPermiso(d.permiso)}
                  />
                  <span>
                    <span id={`nombre-${d.permiso}`}>{d.nombre}</span>
                    {actual.conCandado && <span className="marca">Con candado</span>}
                    {!actual.conCandado && marcado !== actual.predeterminado && (
                      <span className="marca">Distinto de la plantilla</span>
                    )}
                  </span>
                  <small id={`descripcion-${d.permiso}`}>{d.descripcion}</small>
                </label>
              )
            })}
          </fieldset>
        ))}
        <fieldset className="grupo-de-permisos">
          <legend>Seguridad</legend>
          <label className="permiso" title={funcion.segundoFactor.conCandado ? CANDADO : undefined}>
            <input
              type="checkbox"
              checked={elegida.segundoFactorObligatorio}
              disabled={funcion.segundoFactor.conCandado || guardando}
              aria-labelledby="nombre-segundo-factor"
              aria-describedby="descripcion-segundo-factor"
              onChange={alternarSegundoFactor}
            />
            <span>
              <span id="nombre-segundo-factor">Segundo factor obligatorio</span>
              {funcion.segundoFactor.conCandado && <span className="marca">Con candado</span>}
            </span>
            <small id="descripcion-segundo-factor">
              Quien tenga esta función debe activar la app de autenticación antes de usar ZURQEN.
            </small>
          </label>
        </fieldset>
      </div>
      <p className="nota">
        Las casillas deshabilitadas tienen candado: Dirección siempre conserva la configuración de la empresa, sus
        certificados, los usuarios, los permisos y el segundo factor. Cada cambio queda en la bitácora.
      </p>
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      {aviso && (
        <p className="aviso" role="status">
          {aviso}
        </p>
      )}
      <div className="acciones">
        <button type="button" className="boton" disabled={sinCambios} onClick={() => void guardar()}>
          {guardando ? 'Guardando…' : 'Guardar cambios'}
        </button>
        <button type="button" className="boton-secundario" disabled={sinCambios} onClick={descartar}>
          Descartar cambios
        </button>
      </div>
    </>
  )
}
