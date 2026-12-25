import { fireEvent, render, screen, within } from '@testing-library/react'
import type { ComponentProps } from 'react'
import { describe, expect, it, vi } from 'vitest'
import TablaConCursor, { type Columna } from './TablaConCursor.tsx'

type Fila = { id: string; nombre: string; clave: string }

const COLUMNAS: readonly Columna<Fila>[] = [
  { titulo: 'Nombre', celda: (f) => f.nombre },
  { titulo: 'Clave', celda: (f) => f.clave },
  { titulo: 'Acciones', tituloOculto: true, celda: (f) => <button type="button">Editar {f.nombre}</button> },
]

const FILAS: readonly Fila[] = [
  { id: '1', nombre: 'Uno', clave: 'A' },
  { id: '2', nombre: 'Dos', clave: 'B' },
]

const renderizar = (cambios: Partial<ComponentProps<typeof TablaConCursor<Fila>>> = {}) =>
  render(
    <TablaConCursor
      etiqueta="Cosas"
      columnas={COLUMNAS}
      filas={FILAS}
      vacia="No hay cosas."
      hayMas={false}
      cargandoMas={false}
      onCargarMas={() => {}}
      {...cambios}
    />,
  )

describe('TablaConCursor', () => {
  it('muestra una fila por elemento, que se identifica por su primera columna', () => {
    renderizar()

    expect(screen.getAllByRole('columnheader').map((c) => c.textContent)).toEqual(['Nombre', 'Clave', 'Acciones'])
    const dos = screen.getByRole('rowheader', { name: 'Dos' }).closest('tr')!
    expect(within(dos).getByRole('cell', { name: 'B' })).toBeInTheDocument()
    expect(within(dos).getByRole('button', { name: 'Editar Dos' })).toBeInTheDocument()
    expect(screen.queryByText('No hay cosas.')).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Cargar más' })).not.toBeInTheDocument()
  })

  it('solo esconde a la vista los títulos que se le piden', () => {
    renderizar()

    expect(screen.getByText('Acciones')).toHaveClass('solo-lectores')
    expect(screen.getByText('Clave')).not.toHaveClass('solo-lectores')
  })

  it('alinea el título de una columna de cantidades con ellas', () => {
    renderizar({ columnas: [COLUMNAS[0], { ...COLUMNAS[1], numerica: true }] })

    expect(screen.getByRole('columnheader', { name: 'Clave' })).toHaveClass('numerica')
    expect(screen.getByRole('columnheader', { name: 'Nombre' })).not.toHaveAttribute('class')
  })

  it('se puede desplazar con el teclado y dice si se está actualizando', () => {
    const { rerender } = renderizar()
    const region = screen.getByRole('region', { name: 'Cosas' })
    expect(region).toHaveAttribute('tabindex', '0')
    expect(region).toHaveAttribute('aria-busy', 'false')

    rerender(
      <TablaConCursor
        etiqueta="Cosas"
        columnas={COLUMNAS}
        filas={FILAS}
        vacia=""
        actualizando
        hayMas
        cargandoMas={false}
        onCargarMas={() => {}}
      />,
    )
    expect(region).toHaveAttribute('aria-busy', 'true')
    expect(screen.getByRole('button', { name: 'Cargar más' })).toBeDisabled()
  })

  it('sin filas lo dice', () => {
    renderizar({ filas: [], hayMas: true })

    expect(screen.getByText('No hay cosas.')).toBeInTheDocument()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
    expect(screen.queryByRole('button')).not.toBeInTheDocument()
  })

  it('pide la página siguiente, una a la vez', () => {
    const onCargarMas = vi.fn()
    const { unmount } = renderizar({ hayMas: true, onCargarMas })
    fireEvent.click(screen.getByRole('button', { name: 'Cargar más' }))
    expect(onCargarMas).toHaveBeenCalledOnce()
    unmount()

    renderizar({ hayMas: true, cargandoMas: true })
    expect(screen.getByRole('button', { name: 'Cargando…' })).toBeDisabled()
  })
})
