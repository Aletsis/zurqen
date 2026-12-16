import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ConContexto } from '../../pruebas/ConContexto.tsx'
import { conSesion, contextoFalso } from '../../pruebas/sesion.ts'
import { ApiError } from '../api/errores.ts'
import ActivarSegundoFactor from './ActivarSegundoFactor.tsx'
import { confirmarActivacion, iniciarActivacion } from './api.ts'
import type { ContextoDeSesion } from './contexto.ts'

vi.mock('./api.ts', () => ({ iniciarActivacion: vi.fn(), confirmarActivacion: vi.fn() }))

const iniciar = vi.mocked(iniciarActivacion)
const confirmar = vi.mocked(confirmarActivacion)

const OBLIGATORIO = { activo: false, obligatorio: true, debeActivar: true, codigosDeRecuperacionRestantes: 0 }
const VOLUNTARIO = { activo: false, obligatorio: false, debeActivar: false, codigosDeRecuperacionRestantes: 0 }
const ACTIVACION = { uri: 'otpauth://totp/ZURQEN:ana%40empresa.mx?secret=ABCDEFGHIJKLMNOP', clave: 'ABCDEFGHIJKLMNOP' }

function renderCon(valor: ContextoDeSesion) {
  return render(
    <ConContexto valor={valor}>
      <MemoryRouter initialEntries={['/anterior', '/segundo-factor']} initialIndex={1}>
        <Routes>
          <Route path="/segundo-factor" element={<ActivarSegundoFactor />} />
          <Route path="/" element={<p>página de inicio</p>} />
          <Route path="/anterior" element={<p>página anterior</p>} />
        </Routes>
      </MemoryRouter>
    </ConContexto>,
  )
}

async function mostrarQr() {
  fireEvent.click(screen.getByRole('button', { name: 'Mostrar el código QR' }))
  await screen.findByRole('heading', { name: 'Escanea el código QR' })
}

function escribirCodigo(codigo: string) {
  fireEvent.change(screen.getByLabelText('Código de 6 dígitos que muestra la app'), { target: { value: codigo } })
  fireEvent.click(screen.getByRole('button', { name: 'Activar' }))
}

describe('ActivarSegundoFactor', () => {
  beforeEach(() => {
    iniciar.mockReset().mockResolvedValue(ACTIVACION)
    confirmar.mockReset().mockResolvedValue({ codigosDeRecuperacion: ['aaaaa-bbbbb', 'ccccc-ddddd'] })
  })

  it('a quien lo tiene obligatorio le explica por qué y solo le deja cerrar sesión', () => {
    const valor = contextoFalso(conSesion({ segundoFactor: OBLIGATORIO }))
    renderCon(valor)

    expect(screen.getByRole('heading', { name: 'Activar el segundo factor' })).toBeInTheDocument()
    expect(screen.getByText(/Tu función exige un segundo factor/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Cancelar' })).not.toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Cerrar sesión' }))
    expect(valor.cerrar).toHaveBeenCalled()
    expect(iniciar).not.toHaveBeenCalled()
  })

  it('a quien lo activa por su cuenta le deja cancelar', () => {
    renderCon(contextoFalso(conSesion({ segundoFactor: VOLUNTARIO })))

    expect(screen.getByText(/Protege tu cuenta con un segundo factor/)).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Cancelar' }))

    expect(screen.getByText('página anterior')).toBeInTheDocument()
  })

  it('muestra el QR y la clave en grupos de 4 para escribirla a mano', async () => {
    renderCon(contextoFalso(conSesion({ segundoFactor: OBLIGATORIO })))

    await mostrarQr()

    expect(screen.getByRole('img', { name: 'Código QR para tu app de autenticación' })).toBeInTheDocument()
    expect(screen.getByText('ABCD EFGH IJKL MNOP')).toBeInTheDocument()
    expect(screen.getByLabelText('Código de 6 dígitos que muestra la app')).toHaveAttribute('inputmode', 'numeric')
  })

  it('mientras prepara el QR lo dice', async () => {
    let terminar: (a: typeof ACTIVACION) => void = () => {}
    iniciar.mockReturnValue(new Promise((r) => (terminar = r)))
    renderCon(contextoFalso(conSesion({ segundoFactor: OBLIGATORIO })))

    fireEvent.click(screen.getByRole('button', { name: 'Mostrar el código QR' }))

    expect(screen.getByRole('button', { name: 'Preparando…' })).toBeDisabled()
    terminar(ACTIVACION)
    await screen.findByRole('heading', { name: 'Escanea el código QR' })
  })

  it('si no puede preparar el QR muestra el error', async () => {
    iniciar.mockRejectedValue(new ApiError(409, 'Ya tienes activado el segundo factor.'))
    renderCon(contextoFalso(conSesion({ segundoFactor: OBLIGATORIO })))

    fireEvent.click(screen.getByRole('button', { name: 'Mostrar el código QR' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Ya tienes activado el segundo factor.')
    expect(screen.getByRole('button', { name: 'Mostrar el código QR' })).toBeEnabled()
  })

  it('con el código correcto lo activa, recarga la sesión y muestra los códigos de recuperación', async () => {
    const valor = contextoFalso(conSesion({ segundoFactor: OBLIGATORIO }))
    renderCon(valor)
    await mostrarQr()

    escribirCodigo('123 456')

    expect(await screen.findByRole('heading', { name: 'Guarda tus códigos de recuperación' })).toBeInTheDocument()
    expect(confirmar).toHaveBeenCalledWith('123 456')
    expect(valor.recargar).toHaveBeenCalled()
    const lista = screen.getByRole('list', { name: 'Códigos de recuperación' })
    expect(lista).toHaveTextContent('aaaaa-bbbbb')
    expect(lista).toHaveTextContent('ccccc-ddddd')
    expect(screen.getByText(/no los volverás a ver/)).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Ya los guardé, continuar' }))
    expect(screen.getByText('página de inicio')).toBeInTheDocument()
  })

  it('después de activarlo sigue mostrando los códigos aunque la sesión ya diga que está activo', async () => {
    const valor = contextoFalso(conSesion({ segundoFactor: OBLIGATORIO }))
    const { rerender } = renderCon(valor)
    await mostrarQr()
    escribirCodigo('123456')
    await screen.findByRole('heading', { name: 'Guarda tus códigos de recuperación' })

    rerender(
      <ConContexto valor={contextoFalso(conSesion())}>
        <MemoryRouter initialEntries={['/segundo-factor']}>
          <Routes>
            <Route path="/segundo-factor" element={<ActivarSegundoFactor />} />
          </Routes>
        </MemoryRouter>
      </ConContexto>,
    )

    expect(screen.getByRole('heading', { name: 'Guarda tus códigos de recuperación' })).toBeInTheDocument()
  })

  it('con un código equivocado muestra el mensaje y deja intentar de nuevo', async () => {
    confirmar.mockRejectedValue(
      new ApiError(400, 'Uno o más datos no son válidos.', { errors: { codigo: ['El código no es correcto.'] } }),
    )
    renderCon(contextoFalso(conSesion({ segundoFactor: OBLIGATORIO })))
    await mostrarQr()

    escribirCodigo('000000')

    expect(await screen.findByRole('alert')).toHaveTextContent('El código no es correcto.')
    expect(screen.getByLabelText('Código de 6 dígitos que muestra la app')).toHaveAttribute('aria-invalid', 'true')
    expect(screen.getByRole('button', { name: 'Activar' })).toBeEnabled()
  })

  it('mientras activa lo dice', async () => {
    confirmar.mockReturnValue(new Promise(() => {}))
    renderCon(contextoFalso(conSesion({ segundoFactor: OBLIGATORIO })))
    await mostrarQr()

    escribirCodigo('123456')

    expect(screen.getByRole('button', { name: 'Activando…' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Generar otro código' })).toBeDisabled()
  })

  it('puede generar otro código QR', async () => {
    renderCon(contextoFalso(conSesion({ segundoFactor: OBLIGATORIO })))
    await mostrarQr()
    iniciar.mockResolvedValue({ uri: 'otpauth://totp/ZURQEN:x?secret=QRST', clave: 'QRSTUVWX' })
    fireEvent.change(screen.getByLabelText('Código de 6 dígitos que muestra la app'), { target: { value: '1' } })

    fireEvent.click(screen.getByRole('button', { name: 'Generar otro código' }))

    await waitFor(() => expect(screen.getByText('QRST UVWX')).toBeInTheDocument())
    expect(iniciar).toHaveBeenCalledTimes(2)
    expect(screen.getByLabelText('Código de 6 dígitos que muestra la app')).toHaveValue('')
  })

  it('si ya lo tiene activo lo dice y deja volver', () => {
    renderCon(contextoFalso(conSesion()))

    expect(screen.getByText('Ya tienes activado el segundo factor.')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Mostrar el código QR' })).not.toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Volver' }))
    expect(screen.getByText('página anterior')).toBeInTheDocument()
  })
})
