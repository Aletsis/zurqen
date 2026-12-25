import type { ReactNode } from 'react'

export type Columna<T> = {
  titulo: string
  /** El título solo lo leen los lectores de pantalla, como el de la columna de botones. */
  tituloOculto?: boolean
  /** Cantidades e importes: el título va a la derecha, como ellos. */
  numerica?: boolean
  celda: (fila: T) => ReactNode
}

/**
 * Listado paginado por cursor: muestra lo ya leído y, si hay más, el botón que pide la página siguiente. En pantallas
 * angostas la tabla se desplaza hacia los lados. La primera columna identifica a la fila.
 */
export default function TablaConCursor<T extends { id: string }>(props: {
  etiqueta: string
  columnas: readonly Columna<T>[]
  filas: readonly T[]
  /** Lo que se dice cuando no hay filas. */
  vacia: ReactNode
  /** Las filas son de la consulta anterior, mientras llega la nueva. */
  actualizando?: boolean
  hayMas: boolean
  cargandoMas: boolean
  onCargarMas: () => void
}) {
  const { etiqueta, columnas, filas, vacia, actualizando = false, hayMas, cargandoMas, onCargarMas } = props
  if (filas.length === 0) return <p className="nota">{vacia}</p>

  const [primera, ...demas] = columnas
  return (
    <>
      {/* Con foco para poder desplazarla con el teclado. */}
      <div className="tabla" role="region" aria-label={etiqueta} aria-busy={actualizando} tabIndex={0}>
        <table>
          <thead>
            <tr>
              {columnas.map((c) => (
                <th key={c.titulo} scope="col" className={c.numerica ? 'numerica' : undefined}>
                  {c.tituloOculto ? <span className="solo-lectores">{c.titulo}</span> : c.titulo}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {filas.map((fila) => (
              <tr key={fila.id}>
                <th scope="row">{primera.celda(fila)}</th>
                {demas.map((c) => (
                  <td key={c.titulo}>{c.celda(fila)}</td>
                ))}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {hayMas && (
        <div className="acciones">
          <button
            type="button"
            className="boton-secundario"
            disabled={cargandoMas || actualizando}
            onClick={onCargarMas}
          >
            {cargandoMas ? 'Cargando…' : 'Cargar más'}
          </button>
        </div>
      )}
    </>
  )
}
