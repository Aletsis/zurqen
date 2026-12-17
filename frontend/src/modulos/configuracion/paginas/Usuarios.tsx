import { type FormEvent, useEffect, useId, useState } from 'react'
import { ApiError } from '../../../compartido/api/errores.ts'
import Dialogo from '../../../compartido/componentes/Dialogo.tsx'
import { useSesion } from '../../../compartido/sesion/contexto.ts'
import { tieneAlguno } from '../../../compartido/sesion/permisos.ts'
import {
  type FuncionAsignable,
  type UsuarioDeEmpresa,
  cambiarNumeroDeEmpleadoObligatorio,
  crearUsuario,
  editarUsuario,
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

/** Qué está haciendo quien administra con una persona de la lista (editar sus datos abre un diálogo aparte). */
type Accion = { id: string; tipo: 'desactivar' } | { id: string; tipo: 'segundo-factor' }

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

/** Los campos del formulario de una persona, como se escriben. */
type Campos = {
  nombre: string
  apellidoPaterno: string
  apellidoMaterno: string
  numeroDeEmpleado: string
  correo: string
}

type Campo = keyof Campos

const CAMPOS_VACIOS: Campos = { nombre: '', apellidoPaterno: '', apellidoMaterno: '', numeroDeEmpleado: '', correo: '' }

/**
 * Alta o edición de una persona en un diálogo (RF-NUC-03, RF-NUC-11): nombre, apellidos, número de empleado, correo
 * (solo al dar de alta) y funciones. El número es obligatorio si la empresa lo exige. Los errores del servidor se
 * muestran junto a su campo.
 */
function FormularioDePersona(props: {
  titulo: string
  accion: string
  enviandoTexto: string
  iniciales?: UsuarioDeEmpresa
  funciones: FuncionAsignable[]
  bloqueadas: (f: FuncionAsignable) => string | null
  numeroObligatorio: boolean
  onEnviar: (campos: Campos, funciones: string[]) => Promise<void>
  onCancelar: () => void
}) {
  const { titulo, accion, enviandoTexto, iniciales, funciones, bloqueadas, numeroObligatorio, onEnviar, onCancelar } =
    props
  const id = useId()
  const [campos, setCampos] = useState<Campos>(
    iniciales
      ? {
          nombre: iniciales.nombre,
          apellidoPaterno: iniciales.apellidoPaterno,
          apellidoMaterno: iniciales.apellidoMaterno ?? '',
          numeroDeEmpleado: iniciales.numeroDeEmpleado ?? '',
          correo: iniciales.correo,
        }
      : CAMPOS_VACIOS,
  )
  const [elegidas, setElegidas] = useState<string[]>(iniciales?.funciones.map((f) => f.id) ?? [])
  const [enviando, setEnviando] = useState(false)
  const [errores, setErrores] = useState<Readonly<Record<string, readonly string[]>>>({})
  const [error, setError] = useState<string | null>(null)

  async function enviar(e: FormEvent) {
    e.preventDefault()
    setEnviando(true)
    setErrores({})
    setError(null)
    try {
      await onEnviar(campos, elegidas)
    } catch (e) {
      if (e instanceof ApiError && Object.keys(e.errores).length > 0) setErrores(e.errores)
      else setError(mensajeDe(e))
      setEnviando(false)
    }
  }

  const campo = (nombre: Campo, etiqueta: string, opciones: { requerido: boolean; ayuda?: string }) => {
    const errorDelCampo = errores[nombre]
    const describe = [errorDelCampo && `${id}-${nombre}-error`, opciones.ayuda && `${id}-${nombre}-ayuda`]
      .filter(Boolean)
      .join(' ')
    return (
      <div className="campo">
        <label htmlFor={`${id}-${nombre}`}>
          {etiqueta}
          {!opciones.requerido && <span className="opcional"> (opcional)</span>}
        </label>
        <input
          id={`${id}-${nombre}`}
          type={nombre === 'correo' ? 'email' : 'text'}
          value={campos[nombre]}
          required={opciones.requerido}
          disabled={enviando}
          aria-invalid={errorDelCampo ? true : undefined}
          aria-describedby={describe || undefined}
          onChange={(e) => setCampos({ ...campos, [nombre]: e.target.value })}
        />
        {opciones.ayuda && (
          <small id={`${id}-${nombre}-ayuda`} className="ayuda">
            {opciones.ayuda}
          </small>
        )}
        {errorDelCampo && (
          <small id={`${id}-${nombre}-error`} className="error">
            {errorDelCampo.join(' ')}
          </small>
        )}
      </div>
    )
  }

  return (
    <Dialogo titulo={titulo} cerrable={!enviando} onCerrar={onCancelar}>
      <form aria-label={titulo} onSubmit={(e) => void enviar(e)}>
        {campo('nombre', 'Nombre', { requerido: true })}
        {campo('apellidoPaterno', 'Apellido paterno', { requerido: true })}
        {campo('apellidoMaterno', 'Apellido materno', { requerido: false })}
        {campo('numeroDeEmpleado', 'Número de empleado', {
          requerido: numeroObligatorio,
          ayuda: 'Hasta 20 letras, números o guiones; no se repite en la empresa.',
        })}
        {!iniciales && campo('correo', 'Correo', { requerido: true })}
        <SelectorDeFunciones
          funciones={funciones}
          elegidas={elegidas}
          bloqueadas={bloqueadas}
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
            {enviando ? enviandoTexto : accion}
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
 * Ajuste de la empresa (RF-NUC-11) para quien tiene ConfigurarEmpresa; pasa a Configuración › Empresa en el S2. Al
 * cambiarlo se recarga la sesión, que es de donde la pantalla lee el ajuste.
 */
function NumeroDeEmpleadoObligatorio(props: { obligatorio: boolean; onCambiado: () => Promise<void> }) {
  const { obligatorio, onCambiado } = props
  const [guardando, setGuardando] = useState(false)
  const [error, setError] = useState<string | null>(null)

  async function cambiar(valor: boolean) {
    setGuardando(true)
    setError(null)
    try {
      await cambiarNumeroDeEmpleadoObligatorio(valor)
      await onCambiado()
    } catch (e) {
      setError(mensajeDe(e))
    }
    setGuardando(false)
  }

  return (
    <section className="card ajuste" aria-labelledby="titulo-ajuste-numero">
      <h2 id="titulo-ajuste-numero">Número de empleado</h2>
      <label className="permiso">
        <input
          type="checkbox"
          checked={obligatorio}
          disabled={guardando}
          aria-describedby="ayuda-ajuste-numero"
          onChange={(e) => void cambiar(e.target.checked)}
        />
        <span>El número de empleado es obligatorio</span>
      </label>
      <small id="ayuda-ajuste-numero" className="ayuda">
        Se pide al dar de alta y al editar a una persona. Quien aún no lo tiene puede seguir entrando.
      </small>
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
    </section>
  )
}

/**
 * RF-NUC-03 y RF-NUC-05 (S1, PR 7): Configuración › Usuarios. Quien tiene AdministrarUsuarios da de alta personas con
 * una contraseña temporal que se muestra una sola vez, las desactiva y restablece su contraseña.
 * RF-NUC-02 (S1, PR 8): también quita el segundo factor de otra persona que perdió su teléfono.
 * RF-NUC-11 (S1, PR 10): quien tiene EditarDatosDePersonas cambia nombre, apellidos, número de empleado y funciones, y
 * quien tiene ConfigurarEmpresa decide si el número de empleado es obligatorio.
 * El servidor revisa las reglas de Dirección; la pantalla solo evita ofrecer lo que de antemano no se puede.
 */
export default function Usuarios() {
  const { estado, recargar } = useSesion()
  const sesion = estado.tipo === 'con-sesion' ? estado.sesion : null
  const yo = sesion?.usuario.id
  const [carga, setCarga] = useState<Carga>({ tipo: 'cargando' })
  const [version, setVersion] = useState(0)
  const [agregando, setAgregando] = useState(false)
  const [editandoDatos, setEditandoDatos] = useState<UsuarioDeEmpresa | null>(null)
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
  const administra = sesion !== null && tieneAlguno(sesion, ['AdministrarUsuarios'])
  const editaDatos = sesion !== null && tieneAlguno(sesion, ['EditarDatosDePersonas'])
  const configuraEmpresa = sesion !== null && tieneAlguno(sesion, ['ConfigurarEmpresa'])
  const numeroObligatorio = sesion?.empresa.numeroDeEmpleadoObligatorio ?? false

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

  /** Lanza el error para que el diálogo lo muestre junto a su campo; si se guarda, cierra el diálogo. */
  async function guardarDatos(persona: UsuarioDeEmpresa, campos: Campos, funciones: string[]) {
    limpiar()
    const editada = await editarUsuario(persona.id, {
      nombre: campos.nombre,
      apellidoPaterno: campos.apellidoPaterno,
      apellidoMaterno: campos.apellidoMaterno,
      numeroDeEmpleado: campos.numeroDeEmpleado,
      funciones,
    })
    reemplazar(editada)
    setEditandoDatos(null)
    setAviso(`Datos de ${editada.nombreCompleto} guardados. Sus funciones aplican en su siguiente clic.`)
    if (persona.id === yo) await recargar()
  }

  async function darDeAlta(campos: Campos, funciones: string[]) {
    const creado = await crearUsuario({ ...campos, funciones })
    setAgregando(false)
    setTemporal({
      nombre: creado.usuario.nombreCompleto,
      correo: creado.usuario.correo,
      contrasena: creado.contrasenaTemporal,
    })
    setVersion((v) => v + 1)
  }

  const desactivar = (persona: UsuarioDeEmpresa) =>
    ejecutar(async () => {
      reemplazar(await desactivarUsuario(persona.id))
      setAviso(`${persona.nombreCompleto} ya no tiene acceso a la empresa y se cerraron sus sesiones.`)
    })

  const quitarSegundoFactor = (persona: UsuarioDeEmpresa) =>
    ejecutar(async () => {
      reemplazar(await restablecerSegundoFactor(persona.id))
      setAviso(
        `Se quitó el segundo factor de ${persona.nombreCompleto} y se cerraron sus sesiones. Si su función lo exige, tendrá ` +
          'que activarlo de nuevo al entrar.',
      )
    })

  const restablecer = (persona: UsuarioDeEmpresa) =>
    ejecutar(async () => {
      const contrasena = await restablecerContrasena(persona.id)
      setTemporal({ nombre: persona.nombreCompleto, correo: persona.correo, contrasena })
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
        Quién entra a la empresa, sus datos y con qué funciones. Cada cambio queda en la bitácora y aplica en el
        siguiente clic de la persona.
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

      {configuraEmpresa && <NumeroDeEmpleadoObligatorio obligatorio={numeroObligatorio} onCambiado={recargar} />}

      {agregando && (
        <FormularioDePersona
          titulo="Agregar persona"
          accion="Dar de alta"
          enviandoTexto="Dando de alta…"
          funciones={lista.funciones}
          bloqueadas={(f) => (f.esDireccion && !soyDireccion ? SOLO_DIRECCION : null)}
          numeroObligatorio={numeroObligatorio}
          onEnviar={darDeAlta}
          onCancelar={() => setAgregando(false)}
        />
      )}
      {editandoDatos && (
        <FormularioDePersona
          titulo={`Editar a ${editandoDatos.nombreCompleto}`}
          accion="Guardar"
          enviandoTexto="Guardando…"
          iniciales={editandoDatos}
          funciones={lista.funciones}
          bloqueadas={bloqueoAlEditar(editandoDatos)}
          numeroObligatorio={numeroObligatorio}
          onEnviar={(campos, funciones) => guardarDatos(editandoDatos, campos, funciones)}
          onCancelar={() => setEditandoDatos(null)}
        />
      )}
      {administra && (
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
      )}

      <ul className="personas" aria-label="Personas de la empresa">
        {lista.usuarios.map((persona) => {
          const soyYo = persona.id === yo
          const editando = accion?.id === persona.id ? accion : null
          const esDireccion = persona.funciones.some((f) => f.id === direccion?.id)
          const intocable = esDireccion && !soyDireccion
          return (
            <li key={persona.id} className="card persona" aria-label={persona.nombreCompleto}>
              <div className="persona-datos">
                <strong>
                  {persona.nombreCompleto}
                  {soyYo && ' (tú)'}
                </strong>
                <span>{persona.correo}</span>
                {persona.numeroDeEmpleado && <span>Número de empleado: {persona.numeroDeEmpleado}</span>}
                <span>{persona.funciones.map((f) => f.nombre).join(', ')}</span>
                <span>
                  {!persona.activo && <span className="marca">Desactivada</span>}
                  {persona.activo && numeroObligatorio && !persona.numeroDeEmpleado && (
                    <span className="marca">Falta número de empleado</span>
                  )}
                  {persona.activo && persona.debeCambiarContrasena && (
                    <span className="marca">Contraseña temporal</span>
                  )}
                  {persona.segundoFactorActivo && <span className="marca">Segundo factor activo</span>}
                </span>
              </div>

              {editando?.tipo === 'desactivar' && (
                <div className="persona-edicion" role="group" aria-label="Confirmar desactivación">
                  <p>
                    {persona.nombreCompleto} perderá el acceso a la empresa y se cerrarán sus sesiones. Esta pantalla aún no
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
                    {persona.nombreCompleto} ya no podrá entrar con su app ni con sus códigos de recuperación y se cerrarán sus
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

              {!editando && persona.activo && !intocable && (editaDatos || (administra && !soyYo)) && (
                <div className="acciones">
                  {editaDatos && (
                    <button
                      type="button"
                      className="boton-secundario"
                      disabled={ocupado}
                      onClick={() => {
                        limpiar()
                        setEditandoDatos(persona)
                      }}
                    >
                      Editar datos
                    </button>
                  )}
                  {administra && !soyYo && (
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
