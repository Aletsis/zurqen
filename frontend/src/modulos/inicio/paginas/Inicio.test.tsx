import { render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../../compartido/api/errores.ts'
import { obtenerCertificados } from '../../../compartido/certificados/api.ts'
import { ConContexto } from '../../../pruebas/ConContexto.tsx'
import { certificadoDePrueba } from '../../../pruebas/certificados.ts'
import { conSesion, contextoFalso } from '../../../pruebas/sesion.ts'
import { obtenerSalud } from '../api/salud.ts'
import Inicio from './Inicio.tsx'

vi.mock('../api/salud.ts', () => ({ obtenerSalud: vi.fn() }))
const salud = vi.mocked(obtenerSalud)
vi.mock('../../../compartido/certificados/api.ts', () => ({
  CONSULTA_DE_CERTIFICADOS: ['certificados'],
  obtenerCertificados: vi.fn(),
}))
const certificados = vi.mocked(obtenerCertificados)

const renderizar = () =>
  render(
    <ConContexto valor={contextoFalso(conSesion())}>
      <MemoryRouter>
        <Inicio />
      </MemoryRouter>
    </ConContexto>,
  )

describe('Inicio', () => {
  beforeEach(() => {
    salud.mockReset()
    certificados.mockReset().mockResolvedValue({ csd: null, eFirma: null })
  })

  it('muestra que está conectando mientras responde la API', () => {
    salud.mockReturnValue(new Promise(() => {}))

    renderizar()

    expect(screen.getByRole('heading', { name: 'Inicio' })).toBeInTheDocument()
    expect(screen.getByText(/conectando…/)).toHaveTextContent(`API: ${globalThis.location.origin} — conectando…`)
    expect(screen.queryByText(/sin conexión/)).not.toBeInTheDocument()
  })

  it('muestra el estado y la versión de la API', async () => {
    salud.mockResolvedValue({ estado: 'ok', version: '0.1.0', baseDeDatos: 'ok' })

    renderizar()

    expect(await screen.findByText('ok (v0.1.0)')).toHaveClass('status-ok')
    expect(screen.queryByText(/conectando/)).not.toBeInTheDocument()
    expect(screen.queryByText(/sin conexión/)).not.toBeInTheDocument()
  })

  it('muestra el mensaje del error de la API', async () => {
    salud.mockRejectedValue(new ApiError(503, 'La API respondió 503.'))

    renderizar()

    expect(await screen.findByText('sin conexión (La API respondió 503.)')).toHaveClass('status-error')
  })

  it('muestra también fallas que no son Error', async () => {
    salud.mockRejectedValue('red caída')

    renderizar()

    expect(await screen.findByText('sin conexión (red caída)')).toBeInTheDocument()
  })

  it('al salir de la página cancela la consulta y no muestra su error', async () => {
    let rechazar: (e: unknown) => void = () => {}
    salud.mockReturnValue(new Promise((_, r) => (rechazar = r)))

    const { unmount } = renderizar()
    const signal = salud.mock.calls[0][0]!
    unmount()
    rechazar(new DOMException('cancelada', 'AbortError'))
    await Promise.resolve()

    expect(signal.aborted).toBe(true)
    expect(screen.queryByText(/sin conexión/)).not.toBeInTheDocument()
  })

  it('avisa si el CSD está por vencer (RF-NUC-07)', async () => {
    salud.mockReturnValue(new Promise(() => {}))
    certificados.mockResolvedValue({
      csd: certificadoDePrueba({ estado: 'PorVencer', diasParaVencer: 0 }),
      eFirma: null,
    })

    renderizar()

    expect(await screen.findByRole('status')).toHaveTextContent('El CSD vence hoy.')
  })
})
