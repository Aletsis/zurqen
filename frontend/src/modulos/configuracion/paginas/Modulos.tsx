import { useEffect, useState } from 'react'
import { useSesion } from '../../../compartido/sesion/contexto.ts'
import { type Modulo, cambiarModulo, listarModulos } from '../api.ts'
import { type EstadoDeModulo, estadosDeModulos, impedimento } from '../modulos.ts'

type Carga = { tipo: 'cargando' } | { tipo: 'error'; mensaje: string } | { tipo: 'lista'; modulos: Modulo[] }

const mensajeDe = (e: unknown) => (e instanceof Error ? e.message : 'No se pudo completar la operación.')

/**
 * RF-NUC-13: Dirección elige qué módulos usa la empresa. Los base siempre están activos; los demás muestran de cuáles
 * dependen. Desactivar pide confirmación y no borra datos: al reactivarlo, todo sigue como estaba.
 */
export default function Modulos() {
  const { recargar } = useSesion()
  const [carga, setCarga] = useState<Carga>({ tipo: 'cargando' })
  const [confirmando, setConfirmando] = useState<string | null>(null)
  const [ocupado, setOcupado] = useState(false)
  const [aviso, setAviso] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    const ctrl = new AbortController()
    listarModulos(ctrl.signal).then(
      (modulos) => setCarga({ tipo: 'lista', modulos }),
      (e: unknown) => {
        if (!ctrl.signal.aborted) setCarga({ tipo: 'error', mensaje: mensajeDe(e) })
      },
    )
    return () => ctrl.abort()
  }, [])

  if (carga.tipo === 'cargando') {
    return (
      <p className="cargando" role="status">
        Cargando módulos…
      </p>
    )
  }

  if (carga.tipo === 'error') {
    return (
      <>
        <h1>Módulos</h1>
        <p className="error" role="alert">
          {carga.mensaje}
        </p>
      </>
    )
  }

  async function cambiar(modulo: Modulo, activo: boolean) {
    setOcupado(true)
    setAviso(null)
    setError(null)
    try {
      setCarga({ tipo: 'lista', modulos: await cambiarModulo(modulo.clave, activo) })
      setConfirmando(null)
      setAviso(activo ? `${modulo.nombre} quedó activo.` : `${modulo.nombre} quedó desactivado; sus datos se conservan.`)
      await recargar()
    } catch (e) {
      setError(mensajeDe(e))
    }
    setOcupado(false)
  }

  const tarjeta = (estado: EstadoDeModulo) => {
    const { modulo, necesita } = estado
    const motivo = impedimento(estado)
    return (
      <li key={modulo.clave} className="card modulo" aria-label={modulo.nombre}>
        <div className="modulo-encabezado">
          <strong>{modulo.nombre}</strong>
          <span className="marca">{modulo.base ? 'Siempre activo' : modulo.activo ? 'Activo' : 'Inactivo'}</span>
        </div>
        <p>{modulo.descripcion}</p>
        {necesita.length > 0 && <p className="nota">Necesita: {necesita.join(', ')}.</p>}
        {motivo && <p className="nota">{motivo}</p>}

        {!modulo.base && confirmando !== modulo.clave && (
          <div className="acciones">
            <button
              type="button"
              className={modulo.activo ? 'boton-secundario' : 'boton'}
              disabled={ocupado || motivo !== null}
              onClick={() => {
                setAviso(null)
                setError(null)
                if (modulo.activo) setConfirmando(modulo.clave)
                else void cambiar(modulo, true)
              }}
            >
              {modulo.activo ? 'Desactivar' : 'Activar'}
            </button>
          </div>
        )}

        {confirmando === modulo.clave && (
          <div className="persona-edicion" role="group" aria-label={`Confirmar desactivar ${modulo.nombre}`}>
            <p>
              {modulo.nombre} dejará de verse en el menú de todas las personas y sus permisos dejarán de aplicar. Sus datos
              se conservan: al volver a activarlo, todo sigue como estaba.
            </p>
            <div className="acciones">
              <button type="button" className="boton peligro" disabled={ocupado} onClick={() => void cambiar(modulo, false)}>
                Sí, desactivar
              </button>
              <button type="button" className="boton-secundario" disabled={ocupado} onClick={() => setConfirmando(null)}>
                Cancelar
              </button>
            </div>
          </div>
        )}
      </li>
    )
  }

  return (
    <>
      <h1>Módulos</h1>
      <p className="subtitle">Qué usa la empresa. Activar o desactivar aplica en el siguiente clic de cada persona.</p>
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
      <ul className="secciones">{estadosDeModulos(carga.modulos).map(tarjeta)}</ul>
    </>
  )
}
