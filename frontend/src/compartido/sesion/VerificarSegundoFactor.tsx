import { type FormEvent, useState } from 'react'
import { useSesion } from './contexto.ts'
import { mensajeDeCodigo } from './mensajes.ts'

/** RF-NUC-02: después de la contraseña, el código de la app o uno de recuperación. */
export default function VerificarSegundoFactor() {
  const { verificar, recuperar, cerrar } = useSesion()
  const [conRecuperacion, setConRecuperacion] = useState(false)
  const [codigo, setCodigo] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [enviando, setEnviando] = useState(false)

  function cambiarModo() {
    setConRecuperacion(!conRecuperacion)
    setCodigo('')
    setError(null)
  }

  async function enviar(evento: FormEvent) {
    evento.preventDefault()
    setEnviando(true)
    setError(null)
    try {
      await (conRecuperacion ? recuperar(codigo) : verificar(codigo))
    } catch (e) {
      setError(mensajeDeCodigo(e))
      setEnviando(false)
    }
  }

  return (
    <main className="acceso">
      <form className="card formulario" onSubmit={enviar} aria-labelledby="titulo-segundo-factor">
        <div className="brand">ZURQEN</div>
        <h1 id="titulo-segundo-factor">Segundo factor</h1>
        <p className="subtitle">
          {conRecuperacion
            ? 'Escribe uno de los códigos de recuperación que guardaste. Cada uno sirve una sola vez.'
            : 'Abre tu app de autenticación y escribe el código de 6 dígitos que muestra para ZURQEN.'}
        </p>
        <label className="campo">
          {conRecuperacion ? 'Código de recuperación' : 'Código de 6 dígitos'}
          {conRecuperacion ? (
            <input
              key="recuperacion"
              autoComplete="off"
              autoCapitalize="none"
              spellCheck={false}
              required
              value={codigo}
              onChange={(e) => setCodigo(e.target.value)}
              aria-invalid={error ? true : undefined}
            />
          ) : (
            <input
              key="app"
              inputMode="numeric"
              autoComplete="one-time-code"
              pattern="[0-9 ]*"
              maxLength={7}
              required
              value={codigo}
              onChange={(e) => setCodigo(e.target.value)}
              aria-invalid={error ? true : undefined}
            />
          )}
        </label>
        {error && (
          <p className="error" role="alert">
            {error}
          </p>
        )}
        <button type="submit" className="boton" disabled={enviando}>
          {enviando ? 'Verificando…' : 'Entrar'}
        </button>
        <div className="acciones">
          <button type="button" className="boton-enlace" onClick={cambiarModo}>
            {conRecuperacion ? 'Usar el código de la app' : 'No tengo mi teléfono: usar un código de recuperación'}
          </button>
          <button type="button" className="boton-enlace" onClick={() => void cerrar()}>
            Volver a iniciar sesión
          </button>
        </div>
      </form>
    </main>
  )
}
