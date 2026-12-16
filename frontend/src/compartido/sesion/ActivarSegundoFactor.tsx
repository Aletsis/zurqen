import { type FormEvent, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { type ActivacionIniciada, confirmarActivacion, iniciarActivacion } from './api.ts'
import CodigoQr from './CodigoQr.tsx'
import { useSesion } from './contexto.ts'
import { mensajeDeCodigo } from './mensajes.ts'

type Paso =
  | { tipo: 'inicio' }
  | { tipo: 'qr'; activacion: ActivacionIniciada }
  | { tipo: 'codigos'; codigos: readonly string[] }

/** La clave en grupos de 4 para escribirla a mano: <c>ABCD EFGH …</c>. */
const agrupar = (clave: string) => clave.match(/.{1,4}/g)?.join(' ') ?? ''

/**
 * RF-NUC-02: activar el segundo factor con una app de autenticación. Quien lo tiene obligatorio (Dirección) llega
 * aquí sin poder usar nada más; los demás pueden activarlo desde su menú.
 */
export default function ActivarSegundoFactor() {
  const { estado, cerrar, recargar } = useSesion()
  const navegar = useNavigate()
  const [paso, setPaso] = useState<Paso>({ tipo: 'inicio' })
  const [codigo, setCodigo] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [enviando, setEnviando] = useState(false)
  const segundoFactor = estado.tipo === 'con-sesion' ? estado.sesion.segundoFactor : undefined

  async function intentar(accion: () => Promise<void>) {
    setEnviando(true)
    setError(null)
    try {
      await accion()
    } catch (e) {
      setError(mensajeDeCodigo(e))
    }
    setEnviando(false)
  }

  const empezar = () =>
    intentar(async () => {
      setCodigo('')
      setPaso({ tipo: 'qr', activacion: await iniciarActivacion() })
    })

  function confirmar(evento: FormEvent) {
    evento.preventDefault()
    void intentar(async () => {
      const { codigosDeRecuperacion } = await confirmarActivacion(codigo)
      setPaso({ tipo: 'codigos', codigos: codigosDeRecuperacion })
      await recargar()
    })
  }

  const salir = segundoFactor?.debeActivar ? (
    <button type="button" className="boton-secundario" onClick={() => void cerrar()}>
      Cerrar sesión
    </button>
  ) : (
    <button type="button" className="boton-secundario" onClick={() => navegar(-1)}>
      Cancelar
    </button>
  )

  const errorVisible = error && (
    <p className="error" role="alert">
      {error}
    </p>
  )

  if (paso.tipo === 'codigos') {
    return (
      <main className="acceso">
        <section className="card formulario" aria-labelledby="titulo-codigos">
          <h1 id="titulo-codigos">Guarda tus códigos de recuperación</h1>
          <p className="subtitle">
            El segundo factor quedó activado. Si pierdes tu teléfono, cada uno de estos códigos te deja entrar una
            sola vez. Guárdalos en un lugar seguro: no los volverás a ver.
          </p>
          <ol className="codigos" aria-label="Códigos de recuperación">
            {paso.codigos.map((c) => (
              <li key={c}>{c}</li>
            ))}
          </ol>
          <button type="button" className="boton" onClick={() => navegar('/', { replace: true })}>
            Ya los guardé, continuar
          </button>
        </section>
      </main>
    )
  }

  if (segundoFactor?.activo) {
    return (
      <main className="acceso">
        <section className="card formulario" aria-labelledby="titulo-activo">
          <h1 id="titulo-activo">Segundo factor</h1>
          <p className="subtitle">Ya tienes activado el segundo factor.</p>
          <div className="acciones">
            <button type="button" className="boton-secundario" onClick={() => navegar(-1)}>
              Volver
            </button>
          </div>
        </section>
      </main>
    )
  }

  if (paso.tipo === 'inicio') {
    return (
      <main className="acceso">
        <section className="card formulario" aria-labelledby="titulo-activar">
          <h1 id="titulo-activar">Activar el segundo factor</h1>
          <p className="subtitle">
            {segundoFactor?.obligatorio
              ? 'Tu función exige un segundo factor para entrar a ZURQEN. '
              : 'Protege tu cuenta con un segundo factor. '}
            Además de tu contraseña, al entrar escribirás un código de 6 dígitos que genera una app de autenticación en
            tu teléfono, como Google Authenticator o Microsoft Authenticator.
          </p>
          {errorVisible}
          <div className="acciones">
            <button type="button" className="boton" disabled={enviando} onClick={() => void empezar()}>
              {enviando ? 'Preparando…' : 'Mostrar el código QR'}
            </button>
            {salir}
          </div>
        </section>
      </main>
    )
  }

  return (
    <main className="acceso">
      <form className="card formulario" onSubmit={confirmar} aria-labelledby="titulo-qr">
        <h1 id="titulo-qr">Escanea el código QR</h1>
        <p className="subtitle">
          En tu app de autenticación, agrega una cuenta y escanea este código. Si no puedes escanearlo, escribe la clave
          a mano.
        </p>
        <CodigoQr texto={paso.activacion.uri} etiqueta="Código QR para tu app de autenticación" />
        <p className="clave">
          Clave: <code>{agrupar(paso.activacion.clave)}</code>
        </p>
        <label className="campo">
          Código de 6 dígitos que muestra la app
          <input
            inputMode="numeric"
            autoComplete="one-time-code"
            pattern="[0-9 ]*"
            maxLength={7}
            required
            value={codigo}
            onChange={(e) => setCodigo(e.target.value)}
            aria-invalid={error ? true : undefined}
          />
        </label>
        {errorVisible}
        <div className="acciones">
          <button type="submit" className="boton" disabled={enviando}>
            {enviando ? 'Activando…' : 'Activar'}
          </button>
          <button type="button" className="boton-secundario" disabled={enviando} onClick={() => void empezar()}>
            Generar otro código
          </button>
          {salir}
        </div>
      </form>
    </main>
  )
}
