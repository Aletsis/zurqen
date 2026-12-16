import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { ConContexto } from '../../pruebas/ConContexto.tsx'
import { contextoFalso } from '../../pruebas/sesion.ts'
import { ApiError } from '../api/errores.ts'
import type { ContextoDeSesion } from './contexto.ts'
import VerificarSegundoFactor from './VerificarSegundoFactor.tsx'

const renderCon = (valor: ContextoDeSesion) =>
  render(
    <ConContexto valor={valor}>
      <VerificarSegundoFactor />
    </ConContexto>,
  )

function escribir(etiqueta: string, codigo: string) {
  fireEvent.change(screen.getByLabelText(etiqueta), { target: { value: codigo } })
  fireEvent.click(screen.getByRole('button', { name: 'Entrar' }))
}

describe('VerificarSegundoFactor', () => {
  it('pide el código de 6 dígitos de la app', () => {
    renderCon(contextoFalso({ tipo: 'segundo-factor' }))

    const campo = screen.getByLabelText('Código de 6 dígitos')
    expect(campo).toHaveAttribute('inputmode', 'numeric')
    expect(campo).toHaveAttribute('autocomplete', 'one-time-code')
    expect(campo).toHaveAttribute('maxlength', '7')
    expect(screen.getByText(/escribe el código de 6 dígitos que muestra para ZURQEN/)).toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('envía el código y espera mientras verifica', () => {
    let terminar: () => void = () => {}
    const verificar = vi.fn(() => new Promise<void>((r) => (terminar = r)))
    renderCon(contextoFalso({ tipo: 'segundo-factor' }, { verificar }))

    escribir('Código de 6 dígitos', '123 456')

    expect(verificar).toHaveBeenCalledWith('123 456')
    expect(screen.getByRole('button', { name: 'Verificando…' })).toBeDisabled()
    terminar()
  })

  it('con un código equivocado muestra el mensaje del campo y deja intentar de nuevo', async () => {
    const verificar = vi.fn().mockRejectedValue(
      new ApiError(400, 'Uno o más datos no son válidos.', { errors: { codigo: ['El código no es correcto o ya se usó.'] } }),
    )
    renderCon(contextoFalso({ tipo: 'segundo-factor' }, { verificar }))

    escribir('Código de 6 dígitos', '000000')

    expect(await screen.findByRole('alert')).toHaveTextContent('El código no es correcto o ya se usó.')
    expect(screen.getByLabelText('Código de 6 dígitos')).toHaveAttribute('aria-invalid', 'true')
    expect(screen.getByRole('button', { name: 'Entrar' })).toBeEnabled()
  })

  it('con la cuenta bloqueada dice a qué hora puede volver a intentar', async () => {
    const verificar = vi.fn().mockRejectedValue(
      new ApiError(423, 'Tu cuenta está bloqueada.', { desbloqueoEn: '2027-01-11T18:30:00Z' }),
    )
    renderCon(contextoFalso({ tipo: 'segundo-factor' }, { verificar }))

    escribir('Código de 6 dígitos', '000000')

    expect(await screen.findByRole('alert')).toHaveTextContent(/Podrás intentar de nuevo a las \d\d:30\./)
  })

  it('puede usar un código de recuperación en lugar del de la app', async () => {
    const valor = contextoFalso({ tipo: 'segundo-factor' })
    renderCon(valor)

    fireEvent.click(screen.getByRole('button', { name: 'No tengo mi teléfono: usar un código de recuperación' }))
    const campo = screen.getByLabelText('Código de recuperación')
    expect(campo).toHaveValue('')
    expect(campo).toHaveAttribute('autocomplete', 'off')
    expect(screen.getByText(/Cada uno sirve una sola vez/)).toBeInTheDocument()
    escribir('Código de recuperación', 'abcde-fghjk')

    await waitFor(() => expect(valor.recuperar).toHaveBeenCalledWith('abcde-fghjk'))
    expect(valor.verificar).not.toHaveBeenCalled()
  })

  it('al cambiar de modo borra lo escrito y el error', async () => {
    const recuperar = vi.fn().mockRejectedValue(new ApiError(400, 'x', { errors: { codigo: ['No sirve.'] } }))
    renderCon(contextoFalso({ tipo: 'segundo-factor' }, { recuperar }))
    fireEvent.click(screen.getByRole('button', { name: /usar un código de recuperación/ }))
    escribir('Código de recuperación', 'malo')
    await screen.findByRole('alert')

    fireEvent.click(screen.getByRole('button', { name: 'Usar el código de la app' }))

    expect(screen.getByLabelText('Código de 6 dígitos')).toHaveValue('')
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('puede volver a iniciar sesión', () => {
    const valor = contextoFalso({ tipo: 'segundo-factor' })
    renderCon(valor)

    fireEvent.click(screen.getByRole('button', { name: 'Volver a iniciar sesión' }))

    expect(valor.cerrar).toHaveBeenCalled()
  })
})
