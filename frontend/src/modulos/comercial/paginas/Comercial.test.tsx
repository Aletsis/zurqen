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

  it.each(['VerClientes', 'AdministrarClientes'] as const)('con %s lleva a Clientes', async (permiso) => {
    renderEn('/comercial', conSesion({ permisos: [permiso] }))
    expect(screen.getByRole('heading', { name: 'Comercial' })).toBeInTheDocument()
    expect(screen.getByText(/constancia de situación fiscal\.$/)).toBeInTheDocument()

    fireEvent.click(screen.getByRole('link', { name: 'Clientes' }))

    expect(await screen.findByRole('heading', { name: 'Clientes' })).toBeInTheDocument()
  })

  it.each(['VerProductos', 'AdministrarProductos', 'CambiarPrecios'] as const)('con %s solo lleva a Productos', async (permiso) => {
    renderEn('/comercial', conSesion({ permisos: [permiso] }))
    expect(screen.getAllByRole('link').map((l) => l.textContent)).toEqual(['Productos y servicios'])

    fireEvent.click(screen.getByRole('link', { name: 'Productos y servicios' }))

    expect(await screen.findByRole('heading', { name: 'Productos y servicios' })).toBeInTheDocument()
    expect(listarClientes).not.toHaveBeenCalled()
  })

  it('sin permisos de clientes regresa al inicio y no los lista', () => {
    renderEn('/comercial/clientes', conSesion({ permisos: ['VerFacturas'] }))

    expect(screen.getByRole('heading', { name: 'Comercial' })).toBeInTheDocument()
    expect(screen.queryByRole('link')).not.toBeInTheDocument()
    expect(listarClientes).not.toHaveBeenCalled()
  })
})
