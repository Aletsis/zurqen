import { type FormEvent, useEffect, useId, useState } from 'react'
import { ApiError } from '../../../compartido/api/errores.ts'
import Dialogo from '../../../compartido/componentes/Dialogo.tsx'
import { useSesion } from '../../../compartido/sesion/contexto.ts'
import {
  type FuncionAsignable,
  type UsuarioDeEmpresa,
  cambiarFunciones,
  crearUsuario,
  desactivarUsuario,
  listarFuncionesAsignables,
  listarUsuarios,
  restablecerContrasena,
  restablecerSegundoFactor,
} from '../api.ts'

type Lista = { usuarios: UsuarioDeEmpresa[]; siguiente: string | null; funciones: FuncionAsignable[] }

type Carga = { tipo: 'cargando' } | { tipo: 'error'; mensaje: string } | ({ tipo: 'lista' } & Lista)

/** Lo que hay que mostrar una sola vez: la contraseña temporal de una persona. */
type Temporal = { nombre: string; correo: string; contrasena: string }

/** Qué está haciendo quien administra con una persona de la lista. */
type Accion =
  | { id: string; tipo: 'funciones'; elegidas: string[] }
  | { id: string; tipo: 'desactivar' }
  | { id: string; tipo: 'segundo-factor' }

const SOLO_DIRECCION = 'Solo alguien de Dirección puede dar o quitar Dirección.'

const mensajeDe = (e: unknown) => (e instanceof Error ? e.message : 'No se pudo completar la operación.')

const alternar = (lista: string[], id: string) => (lista.includes(id) ? lista.filter((x) => x !== id) : [...lista, id])

/** Casillas de las funciones de la empresa; Dirección se deshabilita a quien no puede darla ni quitarla. */
function SelectorDeFunciones(props: {
  funciones: FuncionAsignable[]
  elegidas: string[]
  bloqueadas: (f: FuncionAsignable) => string | null
  deshabilitado: boolean
  error?: string
  onCambio: (elegidas: string[]) => void
}) {
  const { funciones, elegidas, bloqueadas, deshabilitado, error, onCambio } = props
  // Puede haber dos selectores a la vez (el alta y la edición de una persona): los ids no deben repetirse.
  const id = useId()
  return (
    <fieldset className="grupo-de-permisos" aria-describedby={error ? `${id}-error` : undefined}>
      <legend>Funciones</legend>
      {funciones.map((f) => {
        const motivo = bloqueadas(f)
        return (
          <label key={f.id} className="permiso" title={motivo ?? undefined}>
            <input
              type="checkbox"
              checked={elegidas.includes(f.id)}
              disabled={deshabilitado || motivo !== null}
              aria-labelledby={`${id}-${f.id}`}
              aria-describedby={motivo ? `${id}-${f.id}-motivo` : undefined}
              onChange={() => onCambio(alternar(elegidas, f.id))}
            />
            <span id={`${id}-${f.id}`}>{f.nombre}</span>
            {motivo && <small id={`${id}-${f.id}-motivo`}>{motivo}</small>}
          </label>
        )
      })}
      {error && (
        <small id={`${id}-error`} className="error">
          {error}
        </small>
      )}
    </fieldset>
  )
}

/** Alta de una persona: nombre, correo y funciones. */
function FormularioDeAlta(props: {
  funciones: FuncionAsignable[]
  soyDireccion: boolean
  onCreada: (temporal: Temporal) => void
  onCancelar: () => void
}) {
  const { funciones, soyDireccion, onCreada, onCancelar } = props
  const [nombre, setNombre] = useState('')
  const [correo, setCorreo] = useState('')
  const [elegidas, setElegidas] = useState<string[]>([])
  const [enviando, setEnviando] = useState(false)
  const [errores, setErrores] = useState<Readonly<Record<string, readonly string[]>>>({})
  const [error, setError] = useState<string | null>(null)

  async function enviar(e: FormEvent) {
    e.preventDefault()
    setEnviando(true)
    setErrores({})
    setError(null)
    try {
      const creado = await crearUsuario({ nombre, correo, funciones: elegidas })
      onCreada({ nombre: creado.usuario.nombre, correo: creado.usuario.correo, contrasena: creado.contrasenaTemporal })
    } catch (e) {
      if (e instanceof ApiError && Object.keys(e.errores).length > 0) setErrores(e.errores)
      else setError(mensajeDe(e))
      setEnviando(false)
    }
  }

  const campo = (id: 'nombre' | 'correo', etiqueta: string, valor: string, cambiar: (v: string) => void) => (
    <div className="campo">
      <label htmlFor={`alta-${id}`}>{etiqueta}</label>
      <input
        id={`alta-${id}`}
        type={id === 'correo' ? 'email' : 'text'}
        value={valor}
        required
        disabled={enviando}
        aria-invalid={errores[id] ? true : undefined}
        aria-describedby={errores[id] ? `alta-${id}-error` : undefined}
        onChange={(e) => cambiar(e.target.value)}
      />
      {errores[id] && (
        <small id={`alta-${id}-error`} className="error">
          {errores[id].join(' ')}
        </small>
      )}
    </div>
  )

  return (
    <Dialogo titulo="Agregar persona" cerrable={!enviando} onCerrar={onCancelar}>
      <form aria-label="Agregar persona" onSubmit={(e) => void enviar(e)}>
        {campo('nombre', 'Nombre', nombre, setNombre)}
        {campo('correo', 'Correo', correo, setCorreo)}
        <SelectorDeFunciones
          funciones={funciones}
          elegidas={elegidas}
          bloqueadas={(f) => (f.esDireccion && !soyDireccion ? SOLO_DIRECCION : null)}
          deshabilitado={enviando}
          error={errores.funciones?.join(' ')}
          onCambio={setElegidas}
        />
        {error && (
          <p className="error" role="alert">
            {error}
          </p>
        )}
        <div className="acciones">
          <button type="submit" className="boton" disabled={enviando}>
            {enviando ? 'Dando de alta…' : 'Dar de alta'}
          </button>
          <button type="button" className="boton-secundario" disabled={enviando} onClick={onCancelar}>
            Cancelar
          </button>
        </div>
      </form>
    </Dialogo>
  )
}

/**
 * RF-NUC-03 y RF-NUC-05 (S1, PR 7): Configuración › Usuarios. Quien tiene AdministrarUsuarios da de alta personas con
 * una contraseña temporal que se muestra una sola vez, cambia sus funciones, las desactiva y restablece su contraseña.
 * RF-NUC-02 (S1, PR 8): también quita el segundo factor de otra persona que perdió su teléfono.
 * El servidor revisa las reglas de Dirección; la pantalla solo evita ofrecer lo que de antemano no se puede.
 */
export default function Usuarios() {
  const { estado, recargar } = useSesion()
  const sesion = estado.tipo === 'con-sesion' ? estado.sesion : null
  const yo = sesion?.usuario.id
  const [carga, setCarga] = useState<Carga>({ tipo: 'cargando' })
  const [version, setVersion] = useState(0)
  const [agregando, setAgregando] = useState(false)
  const [accion, setAccion] = useState<Accion | null>(null)
  const [ocupado, setOcupado] = useState(false)
  const [temporal, setTemporal] = useState<Temporal | null>(null)
  const [aviso, setAviso] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    const ctrl = new AbortController()
    Promise.all([listarUsuarios(undefined, ctrl.signal), listarFuncionesAsignables(ctrl.signal)]).then(
      ([pagina, funciones]) =>
        setCarga({ tipo: 'lista', usuarios: pagina.elementos, siguiente: pagina.siguienteCursor, funciones }),
      (e: unknown) => {
        if (!ctrl.signal.aborted) setCarga({ tipo: 'error', mensaje: mensajeDe(e) })
      },
    )
    return () => ctrl.abort()
  }, [version])

  if (carga.tipo === 'cargando') {
    return (
      <p className="cargando" role="status">
        Cargando usuarios…
      </p>
    )
  }

  if (carga.tipo === 'error') {
    return (
      <>
        <h1>Usuarios</h1>
        <p className="error" role="alert">
          {carga.mensaje}
        </p>
      </>
    )
  }

  const lista = carga
  const { siguiente } = lista
  const direccion = lista.funciones.find((f) => f.esDireccion)
  const soyDireccion = sesion?.funciones.some((f) => f.id === direccion?.id) ?? false

  function limpiar() {
    setAviso(null)
    setError(null)
  }

  const reemplazar = (cambiado: UsuarioDeEmpresa) =>
    setCarga({ ...lista, usuarios: lista.usuarios.map((u) => (u.id === cambiado.id ? cambiado : u)) })

  /** Ejecuta una acción sobre una persona; los rechazos del servidor (por ejemplo, un 422) se muestran tal cual. */
  async function ejecutar(operacion: () => Promise<void>) {
    limpiar()
    setOcupado(true)
    try {
      await operacion()
      setAccion(null)
    } catch (e) {
      setError(mensajeDe(e))
    }
    setOcupado(false)
  }

  const guardarFunciones = (persona: UsuarioDeEmpresa, elegidas: string[]) =>
    ejecutar(async () => {
      reemplazar(await cambiarFunciones(persona.id, elegidas))
      setAviso(`Funciones de ${persona.nombre} guardadas. Aplican en su siguiente clic.`)
      if (persona.id === yo) await recargar()
    })

  const desactivar = (persona: UsuarioDeEmpresa) =>
    ejecutar(async () => {
      reemplazar(await desactivarUsuario(persona.id))
      setAviso(`${persona.nombre} ya no tiene acceso a la empresa y se cerraron sus sesiones.`)
    })

  const quitarSegundoFactor = (persona: UsuarioDeEmpresa) =>
    ejecutar(async () => {
      reemplazar(await restablecerSegundoFactor(persona.id))
      setAviso(
        `Se quitó el segundo factor de ${persona.nombre} y se cerraron sus sesiones. Si su función lo exige, tendrá ` +
          'que activarlo de nuevo al entrar.',
      )
    })

  const restablecer = (persona: UsuarioDeEmpresa) =>
    ejecutar(async () => {
      const contrasena = await restablecerContrasena(persona.id)
      setTemporal({ nombre: persona.nombre, correo: persona.correo, contrasena })
    })

  async function cargarMas(cursor: string) {
    limpiar()
    setOcupado(true)
    try {
      const pagina = await listarUsuarios(cursor)
      setCarga({ ...lista, usuarios: [...lista.usuarios, ...pagina.elementos], siguiente: pagina.siguienteCursor })
    } catch (e) {
      setError(mensajeDe(e))
    }
    setOcupado(false)
  }

  function creada(nueva: Temporal) {
    setAgregando(false)
    setTemporal(nueva)
    setVersion((v) => v + 1)
  }

  /** Por qué no se puede marcar o desmarcar una función al editar a una persona (null si se puede). */
  const bloqueoAlEditar = (persona: UsuarioDeEmpresa) => (f: FuncionAsignable) => {
    if (!f.esDireccion) return null
    if (!soyDireccion) return SOLO_DIRECCION
    const tiene = persona.funciones.some((x) => x.id === f.id)
    return persona.id === yo && tiene ? 'No puedes quitarte Dirección.' : null
  }

  return (
    <>
      <h1>Usuarios</h1>
      <p className="subtitle">
        Quién entra a la empresa y con qué funciones. Cada cambio queda en la bitácora y aplica en el siguiente clic de
        la persona.
      </p>

      {temporal && (
        <section className="card contrasena-temporal" aria-labelledby="titulo-temporal">
          <h2 id="titulo-temporal">Contraseña temporal de {temporal.nombre}</h2>
          <p>
            Compártela con {temporal.nombre} ({temporal.correo}) por un medio seguro. Solo se muestra esta vez: al
            entrar tendrá que cambiarla.
          </p>
          <output className="contrasena" aria-label="Contraseña temporal">
            {temporal.contrasena}
          </output>
          <div className="acciones">
            <button type="button" className="boton" onClick={() => setTemporal(null)}>
              Ya la compartí
            </button>
          </div>
        </section>
      )}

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

      {agregando && (
        <FormularioDeAlta
          funciones={lista.funciones}
          soyDireccion={soyDireccion}
          onCreada={creada}
          onCancelar={() => setAgregando(false)}
        />
      )}
      <div className="acciones">
          <button
            type="button"
            className="boton"
            onClick={() => {
              limpiar()
              setAgregando(true)
            }}
          >
            Agregar persona
          </button>
        </div>

      <ul className="personas" aria-label="Personas de la empresa">
        {lista.usuarios.map((persona) => {
          const soyYo = persona.id === yo
          const editando = accion?.id === persona.id ? accion : null
          const esDireccion = persona.funciones.some((f) => f.id === direccion?.id)
          const intocable = esDireccion && !soyDireccion
          return (
            <li key={persona.id} className="card persona" aria-label={persona.nombre}>
              <div className="persona-datos">
                <strong>
                  {persona.nombre}
                  {soyYo && ' (tú)'}
                </strong>
                <span>{persona.correo}</span>
                <span>{persona.funciones.map((f) => f.nombre).join(', ')}</span>
                <span>
                  {!persona.activo && <span className="marca">Desactivada</span>}
                  {persona.activo && persona.debeCambiarContrasena && (
                    <span className="marca">Contraseña temporal</span>
                  )}
                  {persona.segundoFactorActivo && <span className="marca">Segundo factor activo</span>}
                </span>
              </div>

              {editando?.tipo === 'funciones' && (
                <div className="persona-edicion">
                  <SelectorDeFunciones
                    funciones={lista.funciones}
                    elegidas={editando.elegidas}
                    bloqueadas={bloqueoAlEditar(persona)}
                    deshabilitado={ocupado}
                    onCambio={(elegidas) => setAccion({ ...editando, elegidas })}
                  />
                  <div className="acciones">
                    <button
                      type="button"
                      className="boton"
                      disabled={ocupado}
                      onClick={() => void guardarFunciones(persona, editando.elegidas)}
                    >
                      Guardar funciones
                    </button>
                    <button
                      type="button"
                      className="boton-secundario"
                      disabled={ocupado}
                      onClick={() => setAccion(null)}
                    >
                      Cancelar
                    </button>
                  </div>
                </div>
              )}

              {editando?.tipo === 'desactivar' && (
                <div className="persona-edicion" role="group" aria-label="Confirmar desactivación">
                  <p>
                    {persona.nombre} perderá el acceso a la empresa y se cerrarán sus sesiones. Esta pantalla aún no
                    permite volver a activarla.
                  </p>
                  <div className="acciones">
                    <button
                      type="button"
                      className="boton peligro"
                      disabled={ocupado}
                      onClick={() => void desactivar(persona)}
                    >
                      Sí, desactivar
                    </button>
                    <button
                      type="button"
                      className="boton-secundario"
                      disabled={ocupado}
                      onClick={() => setAccion(null)}
                    >
                      Cancelar
                    </button>
                  </div>
                </div>
              )}

              {editando?.tipo === 'segundo-factor' && (
                <div className="persona-edicion" role="group" aria-label="Confirmar restablecer el segundo factor">
                  <p>
                    {persona.nombre} ya no podrá entrar con su app ni con sus códigos de recuperación y se cerrarán sus
                    sesiones. Hazlo solo si perdió su teléfono y confirmaste que es quien lo pide.
                  </p>
                  <div className="acciones">
                    <button
                      type="button"
                      className="boton peligro"
                      disabled={ocupado}
                      onClick={() => void quitarSegundoFactor(persona)}
                    >
                      Sí, restablecer
                    </button>
                    <button
                      type="button"
                      className="boton-secundario"
                      disabled={ocupado}
                      onClick={() => setAccion(null)}
                    >
                      Cancelar
                    </button>
                  </div>
                </div>
              )}

              {!editando && persona.activo && !intocable && (
                <div className="acciones">
                  <button
                    type="button"
                    className="boton-secundario"
                    disabled={ocupado}
                    onClick={() => {
                      limpiar()
                      setAccion({ id: persona.id, tipo: 'funciones', elegidas: persona.funciones.map((f) => f.id) })
                    }}
                  >
                    Cambiar funciones
                  </button>
                  {!soyYo && (
                    <>
                      <button
                        type="button"
                        className="boton-secundario"
                        disabled={ocupado}
                        onClick={() => void restablecer(persona)}
                      >
                        Restablecer contraseña
                      </button>
                      {persona.segundoFactorActivo && (
                        <button
                          type="button"
                          className="boton-secundario"
                          disabled={ocupado}
                          onClick={() => {
                            limpiar()
                            setAccion({ id: persona.id, tipo: 'segundo-factor' })
                          }}
                        >
                          Restablecer segundo factor
                        </button>
                      )}
                      <button
                        type="button"
                        className="boton-secundario"
                        disabled={ocupado}
                        onClick={() => {
                          limpiar()
                          setAccion({ id: persona.id, tipo: 'desactivar' })
                        }}
                      >
                        Desactivar
                      </button>
                    </>
                  )}
                </div>
              )}
              {!editando && persona.activo && intocable && <p className="nota">{SOLO_DIRECCION}</p>}
            </li>
          )
        })}
      </ul>

      {siguiente && (
        <div className="acciones">
          <button
            type="button"
            className="boton-secundario"
            disabled={ocupado}
            onClick={() => void cargarMas(siguiente)}
          >
            Cargar más
          </button>
        </div>
      )}
    </>
  )
}
