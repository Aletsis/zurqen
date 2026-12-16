import { type FormEvent, useState } from 'react'
import { Navigate, useLocation } from 'react-router-dom'
import { useSesion } from './contexto.ts'
import { mensajeDeInicio } from './mensajes.ts'
import VerificarSegundoFactor from './VerificarSegundoFactor.tsx'

/** RF-NUC-01: iniciar sesión con correo y contraseña; con segundo factor, después pide el código (RF-NUC-02). */
export default function IniciarSesion() {
  const { estado, iniciar } = useSesion()
  const { state } = useLocation()
  const [correo, setCorreo] = useState('')
  const [contrasena, setContrasena] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [enviando, setEnviando] = useState(false)

  if (estado.tipo === 'con-sesion') {
    const desde = (state as { desde?: string } | null)?.desde
    return <Navigate to={desde ?? '/'} replace />
  }

  if (estado.tipo === 'segundo-factor') return <VerificarSegundoFactor />

  async function enviar(evento: FormEvent) {
    evento.preventDefault()
    setEnviando(true)
    setError(null)
    try {
      await iniciar(correo, contrasena)
    } catch (e) {
      setError(mensajeDeInicio(e))
      setEnviando(false)
    }
  }

  return (
    <main className="acceso">
      <form className="card formulario" onSubmit={enviar} aria-labelledby="titulo-acceso">
        <div className="brand">ZURQEN</div>
        <h1 id="titulo-acceso">Iniciar sesión</h1>
        {estado.tipo === 'sin-sesion' && estado.vencida && (
          <p className="aviso" role="status">
            Tu sesión se cerró por inactividad o por un cambio en tu cuenta. Inicia sesión de nuevo.
          </p>
        )}
        <label className="campo">
          Correo
          <input
            type="email"
            autoComplete="username"
            required
            value={correo}
            onChange={(e) => setCorreo(e.target.value)}
          />
        </label>
        <label className="campo">
          Contraseña
          <input
            type="password"
            autoComplete="current-password"
            required
            value={contrasena}
            onChange={(e) => setContrasena(e.target.value)}
          />
        </label>
        {error && (
          <p className="error" role="alert">
            {error}
          </p>
        )}
        <button type="submit" className="boton" disabled={enviando}>
          {enviando ? 'Entrando…' : 'Iniciar sesión'}
        </button>
      </form>
    </main>
  )
}
