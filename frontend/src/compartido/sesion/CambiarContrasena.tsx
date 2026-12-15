import { type FormEvent, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { ApiError } from '../api/errores.ts'
import { useSesion } from './contexto.ts'
import { SIN_CONEXION } from './mensajes.ts'

export const LONGITUD_MINIMA = 12

type Errores = { actual?: string; nueva?: string; general?: string }

function erroresDe(error: unknown): Errores {
  if (!(error instanceof ApiError)) return { general: SIN_CONEXION }
  const actual = error.errores.contrasenaActual?.[0]
  const nueva = error.errores.contrasenaNueva?.[0]
  return actual || nueva ? { actual, nueva } : { general: error.message }
}

/**
 * RF-NUC-01: cambiar la contraseña. Quien entró con una contraseña temporal llega aquí obligado y no puede usar
 * nada más hasta cambiarla.
 */
export default function CambiarContrasena() {
  const { estado, cambiarContrasena, cerrar } = useSesion()
  const navegar = useNavigate()
  const [actual, setActual] = useState('')
  const [nueva, setNueva] = useState('')
  const [confirmacion, setConfirmacion] = useState('')
  const [errores, setErrores] = useState<Errores>({})
  const [enviando, setEnviando] = useState(false)
  const temporal = estado.tipo === 'con-sesion' && estado.sesion.debeCambiarContrasena

  async function enviar(evento: FormEvent) {
    evento.preventDefault()
    if (nueva.length < LONGITUD_MINIMA) {
      setErrores({ nueva: `La contraseña debe tener al menos ${LONGITUD_MINIMA} caracteres.` })
      return
    }
    if (nueva !== confirmacion) {
      setErrores({ nueva: 'Las contraseñas nuevas no coinciden.' })
      return
    }
    setEnviando(true)
    setErrores({})
    try {
      await cambiarContrasena(actual, nueva)
      navegar('/', { replace: true })
    } catch (e) {
      setErrores(erroresDe(e))
      setEnviando(false)
    }
  }

  return (
    <main className="acceso">
      <form className="card formulario" onSubmit={enviar} aria-labelledby="titulo-contrasena">
        <h1 id="titulo-contrasena">Cambiar contraseña</h1>
        <p className="subtitle">
          {temporal
            ? 'Entraste con una contraseña temporal. Elige una propia para continuar.'
            : 'Elige una contraseña nueva.'}{' '}
          Debe tener al menos {LONGITUD_MINIMA} caracteres; una frase larga es fácil de recordar y difícil de adivinar.
        </p>
        <label className="campo">
          {temporal ? 'Contraseña temporal' : 'Contraseña actual'}
          <input
            type="password"
            autoComplete="current-password"
            required
            value={actual}
            onChange={(e) => setActual(e.target.value)}
            aria-invalid={errores.actual ? true : undefined}
          />
        </label>
        {errores.actual && (
          <p className="error" role="alert">
            {errores.actual}
          </p>
        )}
        <label className="campo">
          Contraseña nueva
          <input
            type="password"
            autoComplete="new-password"
            required
            value={nueva}
            onChange={(e) => setNueva(e.target.value)}
            aria-invalid={errores.nueva ? true : undefined}
          />
        </label>
        <label className="campo">
          Confirma la contraseña nueva
          <input
            type="password"
            autoComplete="new-password"
            required
            value={confirmacion}
            onChange={(e) => setConfirmacion(e.target.value)}
          />
        </label>
        {errores.nueva && (
          <p className="error" role="alert">
            {errores.nueva}
          </p>
        )}
        {errores.general && (
          <p className="error" role="alert">
            {errores.general}
          </p>
        )}
        <div className="acciones">
          <button type="submit" className="boton" disabled={enviando}>
            {enviando ? 'Guardando…' : 'Cambiar contraseña'}
          </button>
          {temporal ? (
            <button type="button" className="boton-secundario" onClick={() => void cerrar()}>
              Cerrar sesión
            </button>
          ) : (
            <button type="button" className="boton-secundario" onClick={() => navegar(-1)}>
              Cancelar
            </button>
          )}
        </div>
      </form>
    </main>
  )
}
