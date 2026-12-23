import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { Link, MemoryRouter } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../compartido/api/errores.ts'
import type { Permiso } from '../../compartido/sesion/permisos.ts'
import { ConContexto } from '../../pruebas/ConContexto.tsx'
import { conSesion, contextoFalso } from '../../pruebas/sesion.ts'
import FacturasPorAtender from './FacturasPorAtender.tsx'
import { obtenerAvisos } from './api.ts'

vi.mock('./api.ts', () => ({ obtenerAvisos: vi.fn() }))
const avisos = vi.mocked(obtenerAvisos)

const montar = (permisos: Permiso[] = ['VerFacturas']) =>
  render(
    <ConContexto valor={contextoFalso(conSesion({ permisos }))}>
      <MemoryRouter>
        <Link to="/otra">Otra página</Link>
        <div data-testid="menu">
          <FacturasPorAtender />
        </div>
      </MemoryRouter>
    </ConContexto>,
  )

describe('El contador del menú (RF-FAC-11)', () => {
  beforeEach(() => void avisos.mockReset().mockResolvedValue({ porAtender: 3, pausas: [] }))

  it('dice cuántas facturas necesitan atención y se actualiza al cambiar de página', async () => {
    montar()
    expect(await screen.findByText('3')).toHaveTextContent(/^3 por atender$/)

    avisos.mockResolvedValue({ porAtender: 0, pausas: [] })
    fireEvent.click(screen.getByRole('link', { name: 'Otra página' }))

    await waitFor(() => expect(screen.getByTestId('menu')).toBeEmptyDOMElement())
  })

  it('no pregunta a quien no ve facturas, y si falla no muestra nada', async () => {
    const { unmount } = montar(['ConfigurarPac'])
    expect(avisos).not.toHaveBeenCalled()
    unmount()

    avisos.mockRejectedValue(new ApiError(403, 'No.'))
    montar(['Timbrar'])
    await waitFor(() => expect(avisos).toHaveBeenCalled())
    expect(screen.getByTestId('menu')).toBeEmptyDOMElement()
  })
})
