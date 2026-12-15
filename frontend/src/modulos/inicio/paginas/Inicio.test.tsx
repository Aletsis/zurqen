import { render, screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../../compartido/api/errores.ts'
import { obtenerSalud } from '../api/salud.ts'
import Inicio from './Inicio.tsx'

vi.mock('../api/salud.ts', () => ({ obtenerSalud: vi.fn() }))
const salud = vi.mocked(obtenerSalud)

describe('Inicio', () => {
  beforeEach(() => {
    salud.mockReset()
  })

  it('muestra que está conectando mientras responde la API', () => {
    salud.mockReturnValue(new Promise(() => {}))

    render(<Inicio />)

    expect(screen.getByRole('heading', { name: 'Inicio' })).toBeInTheDocument()
    expect(screen.getByText(/conectando…/)).toHaveTextContent(`API: ${globalThis.location.origin} — conectando…`)
    expect(screen.queryByText(/sin conexión/)).not.toBeInTheDocument()
  })

  it('muestra el estado y la versión de la API', async () => {
    salud.mockResolvedValue({ estado: 'ok', version: '0.1.0', baseDeDatos: 'ok' })

    render(<Inicio />)

    expect(await screen.findByText('ok (v0.1.0)')).toHaveClass('status-ok')
    expect(screen.queryByText(/conectando/)).not.toBeInTheDocument()
    expect(screen.queryByText(/sin conexión/)).not.toBeInTheDocument()
  })

  it('muestra el mensaje del error de la API', async () => {
    salud.mockRejectedValue(new ApiError(503, 'La API respondió 503.'))

    render(<Inicio />)

    expect(await screen.findByText('sin conexión (La API respondió 503.)')).toHaveClass('status-error')
  })

  it('muestra también fallas que no son Error', async () => {
    salud.mockRejectedValue('red caída')

    render(<Inicio />)

    expect(await screen.findByText('sin conexión (red caída)')).toBeInTheDocument()
  })

  it('al salir de la página cancela la consulta y no muestra su error', async () => {
    let rechazar: (e: unknown) => void = () => {}
    salud.mockReturnValue(new Promise((_, r) => (rechazar = r)))

    const { unmount } = render(<Inicio />)
    const signal = salud.mock.calls[0][0]!
    unmount()
    rechazar(new DOMException('cancelada', 'AbortError'))
    await Promise.resolve()

    expect(signal.aborted).toBe(true)
    expect(screen.queryByText(/sin conexión/)).not.toBeInTheDocument()
  })
})
