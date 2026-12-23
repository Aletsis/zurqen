import { type KeyboardEvent, useEffect, useId, useRef, useState } from 'react'
import Campo from './Campo.tsx'

/** Una opción; con `motivo` se ve, pero no se puede elegir ni quitar, y dice por qué. */
export type OpcionMultiple = { id: string; nombre: string; motivo?: string | null }

/** Sin mayúsculas ni acentos, para que "direccion" encuentre "Dirección". */
const normalizar = (texto: string) =>
  texto
    .normalize('NFD')
    .replace(/\p{M}/gu, '')
    .toLowerCase()

/**
 * Lista desplegable con búsqueda para elegir varias opciones que ya están cargadas, como las funciones de una persona. Se
 * abre con un clic, al escribir o con las flechas; un clic o Enter elige o quita la opción y la lista sigue abierta para
 * elegir otra. Las elegidas quedan a la vista, cada una con su botón para quitarla.
 */
export default function SelectorMultiple(props: {
  etiqueta: string
  opciones: readonly OpcionMultiple[]
  /** Los ids elegidos. */
  valor: readonly string[]
  /** Lo que se lee en el campo vacío. */
  indicacion: string
  error?: string
  deshabilitado?: boolean
  onCambio: (valor: string[]) => void
}) {
  const { etiqueta, opciones, valor, indicacion, error, deshabilitado = false, onCambio } = props
  const id = useId()
  const campo = useRef<HTMLInputElement>(null)
  const lista = useRef<HTMLUListElement>(null)
  const [abierta, setAbierta] = useState(false)
  const [texto, setTexto] = useState('')
  const [activa, setActiva] = useState(0)

  const palabras = normalizar(texto).split(/\s+/)
  const visibles = opciones.filter((o) => palabras.every((p) => normalizar(o.nombre).includes(p)))
  const elegidas = opciones.filter((o) => valor.includes(o.id))
  const idDeOpcion = (i: number) => `${id}-opcion-${i}`
  const idDeActiva = abierta && visibles.length > 0 ? idDeOpcion(activa) : undefined

  useEffect(() => {
    if (idDeActiva) document.getElementById(idDeActiva)?.scrollIntoView?.({ block: 'nearest' })
  }, [idDeActiva])

  // Se cierra con el clic y no al perder el foco: cerrarla recorre lo que está debajo, y si pasara entre presionar y soltar
  // el botón de guardar, el clic se perdería.
  useEffect(() => {
    if (!abierta) return
    const alHacerClic = ({ target }: MouseEvent) => {
      if (![campo, lista].some((r) => r.current?.contains(target as Node))) cerrar()
    }
    document.addEventListener('click', alHacerClic)
    return () => document.removeEventListener('click', alHacerClic)
  }, [abierta])

  function abrir() {
    if (!deshabilitado) setAbierta(true)
  }

  function cerrar() {
    setAbierta(false)
    setTexto('')
    setActiva(0)
  }

  function alternar(opcion: OpcionMultiple) {
    if (opcion.motivo) return
    onCambio(valor.includes(opcion.id) ? valor.filter((x) => x !== opcion.id) : [...valor, opcion.id])
    if (texto === '') return
    setTexto('')
    setActiva(opciones.indexOf(opcion))
  }

  function alTeclear(e: KeyboardEvent) {
    const flecha = e.key === 'ArrowDown' || e.key === 'ArrowUp'
    if (e.key === 'Tab') cerrar()
    if (!flecha && !(abierta && (e.key === 'Enter' || e.key === 'Escape'))) return
    // Con la lista abierta, Enter no envía el formulario ni Esc cierra el diálogo.
    e.preventDefault()
    const n = visibles.length
    if (!abierta) abrir()
    else if (e.key === 'Escape') cerrar()
    else if (n === 0) return
    else if (e.key === 'Enter') alternar(visibles[activa])
    else setActiva((activa + (e.key === 'ArrowDown' ? 1 : n - 1)) % n)
  }

  return (
    <Campo etiqueta={etiqueta} error={error}>
      {(control) => (
        <>
          {elegidas.length > 0 && (
            <ul className="elegidas" aria-label={`${etiqueta}: elegidas`}>
              {elegidas.map((o) => (
                <li key={o.id} title={o.motivo ?? undefined}>
                  {o.nombre}
                  {!o.motivo && (
                    <button
                      type="button"
                      aria-label={`Quitar ${o.nombre}`}
                      disabled={deshabilitado}
                      onClick={() => alternar(o)}
                    >
                      ×
                    </button>
                  )}
                </li>
              ))}
            </ul>
          )}
          <input
            {...control}
            ref={campo}
            className="desplegable"
            role="combobox"
            aria-autocomplete="list"
            aria-expanded={abierta}
            aria-controls={`${id}-lista`}
            aria-activedescendant={idDeActiva}
            placeholder={indicacion}
            value={texto}
            autoComplete="off"
            spellCheck={false}
            disabled={deshabilitado}
            onClick={abrir}
            onChange={(e) => {
              setTexto(e.target.value)
              setActiva(0)
              abrir()
            }}
            onKeyDown={alTeclear}
          />
          {abierta && visibles.length > 0 && (
            <ul
              ref={lista}
              id={`${id}-lista`}
              className="sugerencias varias"
              role="listbox"
              aria-label={etiqueta}
              aria-multiselectable="true"
              // El campo conserva el foco, para seguir con el teclado.
              onMouseDown={(e) => e.preventDefault()}
            >
              {visibles.map((o, i) => (
                <li
                  key={o.id}
                  id={idDeOpcion(i)}
                  className={i === activa ? 'activa' : undefined}
                  role="option"
                  aria-selected={valor.includes(o.id)}
                  aria-disabled={o.motivo ? true : undefined}
                  onClick={() => alternar(o)}
                >
                  {o.nombre}
                  {o.motivo && <small>{o.motivo}</small>}
                </li>
              ))}
            </ul>
          )}
          <small className="ayuda" role="status">
            {abierta && visibles.length === 0 && `Nada coincide con «${texto.trim()}».`}
          </small>
        </>
      )}
    </Campo>
  )
}
