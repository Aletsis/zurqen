import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../../compartido/api/errores.ts'
import { ConContexto } from '../../../pruebas/ConContexto.tsx'
import { conSesion, contextoFalso } from '../../../pruebas/sesion.ts'
import { cambiarNumeroDeEmpleadoObligatorio } from '../api.ts'
import NumeroDeEmpleado from './NumeroDeEmpleado.tsx'

vi.mock('../api.ts', () => ({ cambiarNumeroDeEmpleadoObligatorio: vi.fn() }))

const cambiar = vi.mocked(cambiarNumeroDeEmpleadoObligatorio)
const interruptor = () => screen.getByRole('checkbox', { name: 'El número de empleado es obligatorio' })

function renderizar(estado = conSesion()) {
  const valor = contextoFalso(estado)
  render(
    <ConContexto valor={valor}>
      <NumeroDeEmpleado />
    </ConContexto>,
  )
  return valor
}

describe('Número de empleado obligatorio (RF-NUC-11)', () => {
  beforeEach(() => void cambiar.mockReset())

  it('se enciende y se vuelve a leer la sesión', async () => {
    let terminar = () => {}
    cambiar.mockReturnValue(
      new Promise((resolve) => {
        terminar = () => resolve({ numeroDeEmpleadoObligatorio: true })
      }),
    )
    const { recargar } = renderizar()
    expect(screen.getByRole('heading', { name: 'Número de empleado obligatorio' })).toBeInTheDocument()
    expect(interruptor()).not.toBeChecked()
    expect(interruptor()).toHaveAccessibleDescription(
      'Se pide al dar de alta y al editar a una persona. Quien aún no lo tiene puede seguir entrando.',
    )

    fireEvent.click(interruptor())

    await waitFor(() => expect(interruptor()).toBeDisabled())
    terminar()
    await waitFor(() => expect(recargar).toHaveBeenCalled())
    expect(cambiar).toHaveBeenCalledWith(true)
    await waitFor(() => expect(interruptor()).toBeEnabled())
  })

  it('encendido se puede apagar', async () => {
    cambiar.mockResolvedValue({ numeroDeEmpleadoObligatorio: false })
    renderizar(
      conSesion({ empresa: { id: 'e1', rfc: 'ABC010101AB1', razonSocial: 'ABC', numeroDeEmpleadoObligatorio: true } }),
    )
    expect(interruptor()).toBeChecked()

    fireEvent.click(interruptor())

    await waitFor(() => expect(cambiar).toHaveBeenCalledWith(false))
  })

  it('sin sesión se ve apagado', () => {
    renderizar({ tipo: 'cargando' } as never)

    expect(interruptor()).not.toBeChecked()
  })

  it('si no se pudo cambiar lo dice, y al reintentar borra el error', async () => {
    cambiar.mockRejectedValueOnce(new ApiError(403, 'No tienes permiso.'))
    cambiar.mockResolvedValueOnce({ numeroDeEmpleadoObligatorio: true })
    const { recargar } = renderizar()

    fireEvent.click(interruptor())
    expect(await screen.findByRole('alert')).toHaveTextContent('No tienes permiso.')
    expect(recargar).not.toHaveBeenCalled()
    fireEvent.click(interruptor())

    await waitFor(() => expect(screen.queryByRole('alert')).not.toBeInTheDocument())
  })
})
