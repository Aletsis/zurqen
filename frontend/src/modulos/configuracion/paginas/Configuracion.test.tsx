import { render, screen } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ConContexto } from '../../../pruebas/ConContexto.tsx'
import { matrizDePrueba } from '../../../pruebas/permisos.ts'
import { conSesion, contextoFalso } from '../../../pruebas/sesion.ts'
import { obtenerPermisos } from '../api.ts'
import Configuracion from './Configuracion.tsx'

vi.mock('../api.ts', () => ({ obtenerPermisos: vi.fn(), cambiarPermisos: vi.fn() }))

const renderEn = (ruta: string, estado = conSesion()) =>
  render(
    <ConContexto valor={contextoFalso(estado)}>
      <MemoryRouter initialEntries={[ruta]}>
        <Routes>
          <Route path="/configuracion/*" element={<Configuracion />} />
        </Routes>
      </MemoryRouter>
    </ConContexto>,
  )

describe('Configuracion', () => {
  beforeEach(() => {
    vi.mocked(obtenerPermisos).mockReset().mockResolvedValue(matrizDePrueba())
  })

  it('a Dirección le muestra Funciones y permisos y lo que llega después', () => {
    renderEn('/configuracion')

    expect(screen.getByRole('heading', { name: 'Configuración' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Funciones y permisos' })).toHaveAttribute(
      'href',
      '/configuracion/permisos',
    )
    expect(screen.getByText(/llegan en los sprints S1 y S2\./)).toBeInTheDocument()
  })

  it('sin ConfigurarPermisos no muestra la sección', () => {
    renderEn('/configuracion', conSesion({ permisos: ['VerBitacora'] }))

    expect(screen.queryByRole('link', { name: 'Funciones y permisos' })).not.toBeInTheDocument()
  })

  it('con ConfigurarPermisos abre Funciones y permisos', async () => {
    renderEn('/configuracion/permisos')

    expect(await screen.findByRole('combobox', { name: 'Función' })).toBeInTheDocument()
  })

  it('sin ConfigurarPermisos, ir directo a la matriz regresa a Configuración', () => {
    renderEn('/configuracion/permisos', conSesion({ permisos: ['VerBitacora'] }))

    expect(screen.getByRole('heading', { name: 'Configuración' })).toBeInTheDocument()
    expect(obtenerPermisos).not.toHaveBeenCalled()
  })

  it('sin sesión no muestra secciones', () => {
    renderEn('/configuracion/permisos', { tipo: 'cargando' })

    expect(screen.queryByRole('link')).not.toBeInTheDocument()
    expect(obtenerPermisos).not.toHaveBeenCalled()
  })

  it('una subruta desconocida regresa a Configuración', () => {
    renderEn('/configuracion/no-existe')

    expect(screen.getByRole('heading', { name: 'Configuración' })).toBeInTheDocument()
  })
})
