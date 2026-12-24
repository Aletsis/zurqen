import { render, screen, within } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { describe, expect, it } from 'vitest'
import type { DefinicionDeModulo } from '../modulos/definicion.ts'
import Navegacion from './Navegacion.tsx'

const modulos: DefinicionDeModulo[] = [
  { clave: 'ventas', ruta: '/ventas', nombre: 'Ventas', descripcion: '', version: 'V1', sprints: 'S2' },
  { clave: 'libros', ruta: '/libros', nombre: 'Libros', descripcion: '', version: 'V2', sprints: 'S9' },
]

const renderEn = (ruta: string) =>
  render(
    <MemoryRouter initialEntries={[ruta]}>
      <Navegacion modulos={modulos} />
    </MemoryRouter>,
  )

describe('Navegacion', () => {
  it('lista Inicio y cada módulo con su ruta', () => {
    renderEn('/')

    const menu = screen.getByRole('navigation', { name: 'Módulos' })
    expect(within(menu).getAllByRole('link').map((a) => [a.textContent, a.getAttribute('href')])).toEqual([
      ['Inicio', '/'],
      ['Ventas', '/ventas'],
      ['LibrosV2', '/libros'],
    ])
  })

  it('marca con una etiqueta solo los módulos de la V2', () => {
    renderEn('/')

    expect(screen.getByText('V2').closest('a')).toHaveAttribute('href', '/libros')
    expect(screen.getAllByText('V2')).toHaveLength(1)
  })

  it('pone el contador junto al nombre del módulo que lo tiene', () => {
    render(
      <MemoryRouter>
        <Navegacion modulos={[modulos[0], { ...modulos[1], contador: () => <b>3</b> }]} />
      </MemoryRouter>,
    )

    expect(screen.getByRole('link', { name: 'Ventas' })).toHaveTextContent(/^Ventas$/)
    expect(screen.getByText('3').closest('a')).toHaveAttribute('href', '/libros')
  })

  it('pone el pie al final del menú', () => {
    render(
      <MemoryRouter>
        <Navegacion modulos={modulos} pie={<p>pie del menú</p>} />
      </MemoryRouter>,
    )

    const menu = screen.getByRole('navigation', { name: 'Módulos' })
    expect(menu.lastElementChild).toHaveTextContent('pie del menú')
  })

  it('Inicio solo está activo en la raíz; el módulo, en sus subrutas', () => {
    renderEn('/ventas/clientes')

    expect(screen.getByRole('link', { name: 'Inicio' })).not.toHaveClass('active')
    expect(screen.getByRole('link', { name: 'Ventas' })).toHaveClass('active')
  })
})
