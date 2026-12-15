import { render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { describe, expect, it, vi } from 'vitest'
import App from './App.tsx'

vi.mock('./modulos/inicio/api/salud.ts', () => ({ obtenerSalud: () => new Promise(() => {}) }))
vi.mock('./modulos/index.ts', () => ({
  modulos: [
    { ruta: '/ventas', nombre: 'Ventas', descripcion: 'Clientes.', version: 'V1', sprints: 'S2', pagina: () => <h1>Página de ventas</h1> },
    { ruta: '/libros', nombre: 'Libros', descripcion: 'Pólizas.', version: 'V2', sprints: 'S9' },
  ],
}))

const renderEn = (ruta: string) =>
  render(
    <MemoryRouter initialEntries={[ruta]}>
      <App />
    </MemoryRouter>,
  )

describe('App', () => {
  it('la raíz muestra Inicio junto al menú', () => {
    renderEn('/')

    expect(screen.getByRole('heading', { name: 'Inicio' })).toBeInTheDocument()
    expect(screen.getByRole('navigation', { name: 'Módulos' })).toBeInTheDocument()
  })

  it('un módulo con página la muestra, también en sus subrutas', () => {
    renderEn('/ventas/clientes')

    expect(screen.getByRole('heading', { name: 'Página de ventas' })).toBeInTheDocument()
  })

  it('un módulo sin página muestra el aviso de módulo pendiente', () => {
    renderEn('/libros')

    expect(screen.getByRole('heading', { name: 'Libros' })).toBeInTheDocument()
    expect(screen.getByText('Este módulo llega en la V2, en los sprints S9.')).toBeInTheDocument()
  })

  it('una ruta desconocida regresa a Inicio', () => {
    renderEn('/no-existe')

    expect(screen.getByRole('heading', { name: 'Inicio' })).toBeInTheDocument()
  })
})
