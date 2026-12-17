import { type FormEvent, useEffect, useState } from 'react'
import { ApiError } from '../../../compartido/api/errores.ts'
import {
  type FiltroDeBitacora,
  type FiltrosDeBitacora,
  type RegistroDeBitacora,
  listarBitacora,
  obtenerFiltrosDeBitacora,
} from '../api.ts'
import {
  ACCIONES_DE_SESION,
  type Formulario,
  SIN_FILTROS,
  aFiltro,
  detalleDeSesion,
  formatearFecha,
  quien,
  sobreQuien,
} from '../bitacora.ts'
import { nombreDeAccion } from '../textos.ts'

type Lista = { opciones: FiltrosDeBitacora; registros: RegistroDeBitacora[]; siguiente: string | null }

type Carga = { tipo: 'cargando' } | { tipo: 'error'; mensaje: string } | ({ tipo: 'lista' } & Lista)

const mensajeDe = (e: unknown) => (e instanceof Error ? e.message : 'No se pudo completar la operación.')

const json = (valor: unknown) => JSON.stringify(valor, null, 2)

function Registro({ registro }: { registro: RegistroDeBitacora }) {
  const { antes, despues } = registro
  const sobre = sobreQuien(registro)
  const detalle = detalleDeSesion(registro)
  const conCambio = !ACCIONES_DE_SESION.has(registro.accion) && (antes !== null || despues !== null)
  return (
    <li className="card registro" aria-label={`${nombreDeAccion(registro.accion)}, ${formatearFecha(registro.fecha)}`}>
      <div className="registro-encabezado">
        <strong>{nombreDeAccion(registro.accion)}</strong>
        <time dateTime={registro.fecha}>{formatearFecha(registro.fecha)}</time>
      </div>
      <span className="registro-quien">
        {quien(registro)}
        {registro.ip && ` · IP ${registro.ip}`}
      </span>
      {sobre && <span className="registro-sobre">{sobre}</span>}
      {detalle && <span className="registro-sesion">{detalle}</span>}
      {conCambio && (
        <details className="registro-detalle">
          <summary>Ver el cambio</summary>
          <div className="registro-cambio">
            <div>
              <h3>Antes</h3>
              <pre>{antes === null ? 'Nada' : json(antes)}</pre>
            </div>
            <div>
              <h3>Después</h3>
              <pre>{despues === null ? 'Nada' : json(despues)}</pre>
            </div>
          </div>
        </details>
      )}
    </li>
  )
}

/**
 * RF-NUC-05 (S1, PR 8): Configuración › Bitácora. Quien tiene VerBitacora consulta lo que pasó en la empresa, del más
 * reciente al más antiguo, y filtra por persona (lo que hizo y lo que se hizo sobre ella), acción y fechas (días completos en la hora local). Solo lectura: la base
 * rechaza cambiar o borrar registros.
 */
export default function Bitacora() {
  const [carga, setCarga] = useState<Carga>({ tipo: 'cargando' })
  const [formulario, setFormulario] = useState<Formulario>(SIN_FILTROS)
  const [aplicado, setAplicado] = useState<FiltroDeBitacora>({})
  const [ocupado, setOcupado] = useState(false)
  const [errores, setErrores] = useState<Readonly<Record<string, readonly string[]>>>({})
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    const ctrl = new AbortController()
    Promise.all([obtenerFiltrosDeBitacora(ctrl.signal), listarBitacora({}, undefined, ctrl.signal)]).then(
      ([opciones, pagina]) =>
        setCarga({ tipo: 'lista', opciones, registros: pagina.elementos, siguiente: pagina.siguienteCursor }),
      (e: unknown) => {
        if (!ctrl.signal.aborted) setCarga({ tipo: 'error', mensaje: mensajeDe(e) })
      },
    )
    return () => ctrl.abort()
  }, [])

  if (carga.tipo === 'cargando') {
    return (
      <p className="cargando" role="status">
        Cargando la bitácora…
      </p>
    )
  }

  if (carga.tipo === 'error') {
    return (
      <>
        <h1>Bitácora</h1>
        <p className="error" role="alert">
          {carga.mensaje}
        </p>
      </>
    )
  }

  const lista = carga
  const { opciones, registros, siguiente } = lista

  /** Lee la página indicada; con `cursor` la agrega al final, sin él reemplaza la lista. */
  async function leer(filtro: FiltroDeBitacora, cursor?: string) {
    setOcupado(true)
    setErrores({})
    setError(null)
    try {
      const pagina = await listarBitacora(filtro, cursor)
      setCarga({
        ...lista,
        registros: cursor ? [...registros, ...pagina.elementos] : pagina.elementos,
        siguiente: pagina.siguienteCursor,
      })
      setAplicado(filtro)
    } catch (e) {
      if (e instanceof ApiError && Object.keys(e.errores).length > 0) setErrores(e.errores)
      else setError(mensajeDe(e))
    }
    setOcupado(false)
  }

  function filtrar(e: FormEvent) {
    e.preventDefault()
    void leer(aFiltro(formulario))
  }

  function limpiar() {
    setFormulario(SIN_FILTROS)
    void leer({})
  }

  const cambiar = (campo: keyof Formulario) => (e: { target: { value: string } }) =>
    setFormulario({ ...formulario, [campo]: e.target.value })

  const conFiltros = Object.values(aplicado).some((v) => v !== undefined)
  // El servidor solo marca las fechas; cualquier otro campo (cursor o límite) se muestra como error general.
  const deOtrosCampos = Object.entries(errores)
    .filter(([campo]) => campo !== 'desde' && campo !== 'hasta')
    .flatMap(([, mensajes]) => mensajes)
  const general = error ?? (deOtrosCampos.join(' ') || null)

  const campoDeFecha = (campo: 'desde' | 'hasta', etiqueta: string) => (
    <div className="campo">
      <label htmlFor={`bitacora-${campo}`}>{etiqueta}</label>
      <input
        id={`bitacora-${campo}`}
        type="date"
        value={formulario[campo]}
        disabled={ocupado}
        aria-invalid={errores[campo] ? true : undefined}
        aria-describedby={errores[campo] ? `bitacora-${campo}-error` : undefined}
        onChange={cambiar(campo)}
      />
      {errores[campo] && (
        <small id={`bitacora-${campo}-error`} className="error">
          {errores[campo].join(' ')}
        </small>
      )}
    </div>
  )

  return (
    <>
      <h1>Bitácora</h1>
      <p className="subtitle">
        Todo lo que se hizo en la empresa: entradas, salidas y cada cambio de datos, del más reciente al más antiguo.
        Nadie puede cambiar ni borrar un registro.
      </p>

      <form className="card filtros" aria-label="Filtros de la bitácora" onSubmit={filtrar}>
        <div className="campo">
          <label htmlFor="bitacora-usuario">Persona</label>
          <select id="bitacora-usuario" value={formulario.usuario} disabled={ocupado} onChange={cambiar('usuario')}>
            <option value="">Todas</option>
            {opciones.personas.map((p) => (
              <option key={p.id} value={p.id}>
                {p.nombre} ({p.correo})
              </option>
            ))}
          </select>
        </div>
        <div className="campo">
          <label htmlFor="bitacora-accion">Acción</label>
          <select id="bitacora-accion" value={formulario.accion} disabled={ocupado} onChange={cambiar('accion')}>
            <option value="">Todas</option>
            {opciones.acciones.map((a) => (
              <option key={a} value={a}>
                {nombreDeAccion(a)}
              </option>
            ))}
          </select>
        </div>
        {campoDeFecha('desde', 'Desde el día')}
        {campoDeFecha('hasta', 'Hasta el día')}
        <div className="acciones">
          <button type="submit" className="boton" disabled={ocupado}>
            {ocupado ? 'Buscando…' : 'Filtrar'}
          </button>
          <button type="button" className="boton-secundario" disabled={ocupado} onClick={limpiar}>
            Quitar filtros
          </button>
        </div>
      </form>

      {general && (
        <p className="error" role="alert">
          {general}
        </p>
      )}

      {registros.length === 0 ? (
        <p className="nota">
          {conFiltros ? 'No hay registros con estos filtros.' : 'La bitácora aún no tiene registros.'}
        </p>
      ) : (
        <ul className="registros" aria-label="Registros de la bitácora">
          {registros.map((r) => (
            <Registro key={r.id} registro={r} />
          ))}
        </ul>
      )}

      {siguiente && (
        <div className="acciones">
          <button
            type="button"
            className="boton-secundario"
            disabled={ocupado}
            onClick={() => void leer(aplicado, siguiente)}
          >
            Cargar más
          </button>
        </div>
      )}
    </>
  )
}
