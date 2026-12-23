import { fireEvent, render, screen } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ConContexto } from '../../../pruebas/ConContexto.tsx'
import { conSesion, contextoFalso } from '../../../pruebas/sesion.ts'
import { listarClientes, listarProductos } from '../api.ts'
import Comercial from './Comercial.tsx'

vi.mock('../api.ts', () => ({ listarClientes: vi.fn(), listarProductos: vi.fn() }))

const renderEn = (ruta: string, estado = conSesion({ permisos: ['VerClientes'] })) =>
  render(
    <ConContexto valor={contextoFalso(estado)}>
      <MemoryRouter initialEntries={[ruta]}>
        <Routes>
          <Route path="/comercial/*" element={<Comercial />} />
        </Routes>
      </MemoryRouter>
    </ConContexto>,
  )

describe('Comercial', () => {
  beforeEach(() => {
    vi.mocked(listarClientes).mockReset().mockResolvedValue({ elementos: [], siguienteCursor: null })
    vi.mocked(listarProductos).mockReset().mockResolvedValue({ elementos: [], siguienteCursor: null })
  })

  it('con los dos permisos muestra Clientes y Productos en el submenú', async () => {
    renderEn('/comercial', conSesion({ permisos: ['VerClientes', 'VerProductos'] }))
    expect(await screen.findByRole('heading', { name: 'Clientes' })).toBeInTheDocument()
    expect(screen.getByRole('region', { name: 'Catálogos' })).toBeInTheDocument()
    expect(screen.getAllByRole('link').map((l) => [l.textContent, l.getAttribute('href')])).toEqual([
      ['Clientes', '/comercial/clientes'],
      ['Productos y servicios', '/comercial/productos'],
    ])

    fireEvent.click(screen.getByRole('link', { name: 'Productos y servicios' }))

    expect(await screen.findByRole('heading', { name: 'Productos y servicios' })).toBeInTheDocument()
  })

  it.each(['VerClientes', 'AdministrarClientes'] as const)('con solo %s abre Clientes', async (permiso) => {
    renderEn('/comercial', conSesion({ permisos: [permiso] }))

    expect(await screen.findByRole('heading', { name: 'Clientes' })).toBeInTheDocument()
    expect(listarProductos).not.toHaveBeenCalled()
  })

  it.each(['VerProductos', 'AdministrarProductos', 'CambiarPrecios'] as const)('con solo %s abre Productos', async (permiso) => {
    renderEn('/comercial/clientes', conSesion({ permisos: [permiso] }))

    expect(await screen.findByRole('heading', { name: 'Productos y servicios' })).toBeInTheDocument()
    expect(listarClientes).not.toHaveBeenCalled()
  })

  it('sin permisos de Comercial lo explica y no lista nada', () => {
    renderEn('/comercial/clientes', conSesion({ permisos: ['VerFacturas'] }))

    expect(screen.getByRole('heading', { name: 'Comercial' })).toBeInTheDocument()
    expect(listarClientes).not.toHaveBeenCalled()
  })
})
