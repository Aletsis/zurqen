import { render, screen, waitFor } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ConContexto } from '../../pruebas/ConContexto.tsx'
import { certificadoDePrueba } from '../../pruebas/certificados.ts'
import { conSesion, contextoFalso } from '../../pruebas/sesion.ts'
import { ApiError } from '../api/errores.ts'
import type { EstadoDeSesion } from '../sesion/contexto.ts'
import AvisoDeCertificados from './AvisoDeCertificados.tsx'
import { obtenerCertificados } from './api.ts'

vi.mock('./api.ts', () => ({ CONSULTA_DE_CERTIFICADOS: ['certificados'], obtenerCertificados: vi.fn() }))
const obtener = vi.mocked(obtenerCertificados)

const renderizar = (estado: EstadoDeSesion = conSesion()) =>
  render(
    <ConContexto valor={contextoFalso(estado)}>
      <MemoryRouter>
        <AvisoDeCertificados />
      </MemoryRouter>
    </ConContexto>,
  )

describe('AvisoDeCertificados (RF-NUC-07)', () => {
  beforeEach(() => {
    obtener.mockReset()
  })

  it('avisa de los dos y lleva a cambiarlos', async () => {
    obtener.mockResolvedValue({
      csd: certificadoDePrueba({ estado: 'PorVencer', diasParaVencer: 1 }),
      eFirma: certificadoDePrueba({ estado: 'Vencido' }),
    })
    renderizar()

    const aviso = await screen.findByRole('status')
    expect(aviso).toHaveTextContent('El CSD vence mañana.')
    expect(aviso).toHaveTextContent('La e.firma venció el')
    expect(screen.getByRole('link', { name: 'Ir a CSD y e.firma' })).toHaveAttribute(
      'href',
      '/configuracion/certificados',
    )
  })

  it.each([
    ['vigentes', { csd: certificadoDePrueba(), eFirma: certificadoDePrueba() }],
    ['sin subir', { csd: null, eFirma: null }],
  ])('con los dos %s no dice nada', async (_, certificados) => {
    obtener.mockResolvedValue(certificados)
    const { container } = renderizar()

    await waitFor(() => expect(obtener).toHaveBeenCalled())
    await Promise.resolve()
    expect(container).toBeEmptyDOMElement()
  })

  it('si no se pudieron consultar no estorba en el inicio', async () => {
    obtener.mockRejectedValue(new ApiError(403, 'No tienes permiso.'))
    const { container } = renderizar()

    await waitFor(() => expect(obtener).toHaveBeenCalled())
    await Promise.resolve()
    expect(container).toBeEmptyDOMElement()
  })

  it.each([
    ['sin ConfigurarCertificados', conSesion({ permisos: ['ConfigurarEmpresa'] })],
    ['sin sesión', { tipo: 'cargando' } as const],
  ])('%s ni siquiera consulta', (_, estado) => {
    const { container } = renderizar(estado)

    expect(container).toBeEmptyDOMElement()
    expect(obtener).not.toHaveBeenCalled()
  })
})
