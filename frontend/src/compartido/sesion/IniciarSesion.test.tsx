import { fireEvent, render, screen } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { describe, expect, it, vi } from 'vitest'
import { ConContexto } from '../../pruebas/ConContexto.tsx'
import { conSesion, contextoFalso } from '../../pruebas/sesion.ts'
import { ApiError } from '../api/errores.ts'
import type { ContextoDeSesion, EstadoDeSesion } from './contexto.ts'
import IniciarSesion from './IniciarSesion.tsx'

const SIN_SESION: EstadoDeSesion = { tipo: 'sin-sesion', vencida: false }

function renderCon(valor: ContextoDeSesion, entrada: { pathname: string; state?: unknown } = { pathname: '/iniciar-sesion' }) {
  return render(
    <ConContexto valor={valor}>
      <MemoryRouter initialEntries={[entrada]}>
        <Routes>
          <Route path="/iniciar-sesion" element={<IniciarSesion />} />
          <Route path="/" element={<p>página de inicio</p>} />
          <Route path="/ventas" element={<p>página de ventas</p>} />
        </Routes>
      </MemoryRouter>
    </ConContexto>,
  )
}

function llenar(correo: string, contrasena: string) {
  fireEvent.change(screen.getByLabelText('Correo'), { target: { value: correo } })
  fireEvent.change(screen.getByLabelText('Contraseña'), { target: { value: contrasena } })
  fireEvent.click(screen.getByRole('button', { name: 'Iniciar sesión' }))
}

describe('IniciarSesion', () => {
  it('pide correo y contraseña', () => {
    renderCon(contextoFalso(SIN_SESION))

    expect(screen.getByRole('heading', { name: 'Iniciar sesión' })).toBeInTheDocument()
    expect(screen.getByLabelText('Correo')).toHaveAttribute('type', 'email')
    expect(screen.getByLabelText('Correo')).toHaveAttribute('autocomplete', 'username')
    expect(screen.getByLabelText('Contraseña')).toHaveAttribute('type', 'password')
    expect(screen.getByLabelText('Contraseña')).toHaveAttribute('autocomplete', 'current-password')
    expect(screen.queryByRole('status')).not.toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('envía lo escrito y espera mientras entra', async () => {
    let terminar: () => void = () => {}
    const iniciar = vi.fn(() => new Promise<void>((r) => (terminar = r)))
    renderCon(contextoFalso(SIN_SESION, { iniciar }))

    llenar('ana@empresa.mx', 'una frase larga')

    expect(iniciar).toHaveBeenCalledWith('ana@empresa.mx', 'una frase larga')
    expect(screen.getByRole('button', { name: 'Entrando…' })).toBeDisabled()
    terminar()
  })

  it('si no puede entrar muestra el mensaje y deja intentar de nuevo', async () => {
    const iniciar = vi.fn().mockRejectedValue(new ApiError(401, 'El correo o la contraseña no son correctos.'))
    renderCon(contextoFalso(SIN_SESION, { iniciar }))

    llenar('ana@empresa.mx', 'mala')

    expect(await screen.findByRole('alert')).toHaveTextContent('El correo o la contraseña no son correctos.')
    expect(screen.getByRole('button', { name: 'Iniciar sesión' })).toBeEnabled()
  })

  it('al intentar de nuevo quita el error anterior', async () => {
    const iniciar = vi
      .fn()
      .mockRejectedValueOnce(new ApiError(401, 'Incorrecto.'))
      .mockReturnValueOnce(new Promise(() => {}))
    renderCon(contextoFalso(SIN_SESION, { iniciar }))

    llenar('ana@empresa.mx', 'mala')
    await screen.findByRole('alert')
    fireEvent.click(screen.getByRole('button', { name: 'Iniciar sesión' }))

    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('avisa cuando la sesión anterior venció', () => {
    renderCon(contextoFalso({ tipo: 'sin-sesion', vencida: true }))

    expect(screen.getByRole('status')).toHaveTextContent(
      'Tu sesión se cerró por inactividad o por un cambio en tu cuenta. Inicia sesión de nuevo.',
    )
  })

  it('mientras carga no avisa de vencimiento', () => {
    renderCon(contextoFalso({ tipo: 'cargando' }))

    expect(screen.queryByRole('status')).not.toBeInTheDocument()
  })

  it('con sesión regresa a donde se quería ir', () => {
    renderCon(contextoFalso(conSesion()), { pathname: '/iniciar-sesion', state: { desde: '/ventas' } })

    expect(screen.getByText('página de ventas')).toBeInTheDocument()
  })

  it('con sesión y sin destino va al inicio', () => {
    renderCon(contextoFalso(conSesion()))

    expect(screen.getByText('página de inicio')).toBeInTheDocument()
  })

  it('después de la contraseña, si falta el segundo factor, pide el código', () => {
    renderCon(contextoFalso({ tipo: 'segundo-factor' }))

    expect(screen.getByRole('heading', { name: 'Segundo factor' })).toBeInTheDocument()
    expect(screen.queryByLabelText('Correo')).not.toBeInTheDocument()
  })
})
