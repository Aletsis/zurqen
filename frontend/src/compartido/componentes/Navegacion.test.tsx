import { render, screen, within } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { describe, expect, it } from 'vitest'
import type { DefinicionDeModulo } from '../modulos/definicion.ts'
import Navegacion from './Navegacion.tsx'

const pagina = () => null
const modulos: DefinicionDeModulo[] = [
  { clave: 'ventas', ruta: '/ventas', nombre: 'Ventas', descripcion: '', pagina },
  { clave: 'libros', ruta: '/libros', nombre: 'Libros', descripcion: '', pagina },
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
      ['Libros', '/libros'],
    ])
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
