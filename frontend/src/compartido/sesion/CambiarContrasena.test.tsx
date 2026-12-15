import { fireEvent, render, screen } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { describe, expect, it, vi } from 'vitest'
import { ConContexto } from '../../pruebas/ConContexto.tsx'
import { conSesion, contextoFalso } from '../../pruebas/sesion.ts'
import { ApiError } from '../api/errores.ts'
import CambiarContrasena, { LONGITUD_MINIMA } from './CambiarContrasena.tsx'
import type { ContextoDeSesion } from './contexto.ts'

function renderCon(valor: ContextoDeSesion) {
  return render(
    <ConContexto valor={valor}>
      <MemoryRouter initialEntries={['/ventas', '/cambiar-contrasena']} initialIndex={1}>
        <Routes>
          <Route path="/cambiar-contrasena" element={<CambiarContrasena />} />
          <Route path="/" element={<p>página de inicio</p>} />
          <Route path="/ventas" element={<p>página de ventas</p>} />
        </Routes>
      </MemoryRouter>
    </ConContexto>,
  )
}

const temporal = () => contextoFalso(conSesion({ debeCambiarContrasena: true }))

function llenar(actual: string, nueva: string, confirmacion = nueva) {
  fireEvent.change(screen.getByLabelText(/^Contraseña (temporal|actual)$/), { target: { value: actual } })
  fireEvent.change(screen.getByLabelText('Contraseña nueva'), { target: { value: nueva } })
  fireEvent.change(screen.getByLabelText('Confirma la contraseña nueva'), { target: { value: confirmacion } })
  fireEvent.click(screen.getByRole('button', { name: 'Cambiar contraseña' }))
}

describe('CambiarContrasena', () => {
  it('con contraseña temporal explica por qué hay que cambiarla', () => {
    renderCon(temporal())

    expect(screen.getByRole('heading', { name: 'Cambiar contraseña' })).toBeInTheDocument()
    expect(
      screen.getByText(/^Entraste con una contraseña temporal\. Elige una propia para continuar\. Debe tener al menos 12/),
    ).toBeInTheDocument()
    expect(screen.getByLabelText('Contraseña temporal')).toHaveAttribute('autocomplete', 'current-password')
    expect(screen.getByLabelText('Contraseña nueva')).toHaveAttribute('autocomplete', 'new-password')
    expect(screen.getByRole('button', { name: 'Cerrar sesión' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Cancelar' })).not.toBeInTheDocument()
    expect(LONGITUD_MINIMA).toBe(12)
  })

  it('sin contraseña temporal pide la actual y se puede cancelar', () => {
    renderCon(contextoFalso(conSesion()))

    expect(screen.getByText(/^Elige una contraseña nueva\. Debe tener al menos 12 caracteres;/)).toBeInTheDocument()
    expect(screen.getByLabelText('Contraseña actual')).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Cancelar' }))

    expect(screen.getByText('página de ventas')).toBeInTheDocument()
  })

  it('cambia la contraseña y lleva al inicio', async () => {
    const valor = temporal()
    renderCon(valor)

    llenar('temp-oral-1234', 'mi frase nueva larga')

    expect(valor.cambiarContrasena).toHaveBeenCalledWith('temp-oral-1234', 'mi frase nueva larga')
    expect(screen.getByRole('button', { name: 'Guardando…' })).toBeDisabled()
    expect(await screen.findByText('página de inicio')).toBeInTheDocument()
  })

  it('revisa el largo antes de enviar', () => {
    const valor = temporal()
    renderCon(valor)

    llenar('temp-oral-1234', 'once caract')

    expect(screen.getByRole('alert')).toHaveTextContent('La contraseña debe tener al menos 12 caracteres.')
    expect(screen.getByLabelText('Contraseña nueva')).toHaveAttribute('aria-invalid', 'true')
    expect(valor.cambiarContrasena).not.toHaveBeenCalled()
  })

  it('con exactamente 12 caracteres sí envía', () => {
    const valor = temporal()
    renderCon(valor)

    llenar('temp-oral-1234', 'doce caracte')

    expect(valor.cambiarContrasena).toHaveBeenCalledWith('temp-oral-1234', 'doce caracte')
  })

  it('revisa que la confirmación coincida antes de enviar', () => {
    const valor = temporal()
    renderCon(valor)

    llenar('temp-oral-1234', 'mi frase nueva larga', 'otra frase distinta')

    expect(screen.getByRole('alert')).toHaveTextContent('Las contraseñas nuevas no coinciden.')
    expect(valor.cambiarContrasena).not.toHaveBeenCalled()
  })

  it('muestra los errores del servidor junto a cada campo', async () => {
    const cambiarContrasena = vi.fn().mockRejectedValue(
      new ApiError(400, 'Uno o más datos no son válidos.', {
        errors: { contrasenaActual: ['La contraseña actual no es correcta.'] },
      }),
    )
    renderCon(contextoFalso(conSesion(), { cambiarContrasena }))

    llenar('equivocada', 'mi frase nueva larga')

    expect(await screen.findByRole('alert')).toHaveTextContent('La contraseña actual no es correcta.')
    expect(screen.getByLabelText('Contraseña actual')).toHaveAttribute('aria-invalid', 'true')
    expect(screen.getByLabelText('Contraseña nueva')).not.toHaveAttribute('aria-invalid')
    expect(screen.getByRole('button', { name: 'Cambiar contraseña' })).toBeEnabled()
  })

  it('el error de la contraseña nueva del servidor va en su campo', async () => {
    const cambiarContrasena = vi.fn().mockRejectedValue(
      new ApiError(400, 'Uno o más datos no son válidos.', {
        errors: { contrasenaNueva: ['La contraseña nueva debe ser distinta de la actual.'] },
      }),
    )
    renderCon(contextoFalso(conSesion(), { cambiarContrasena }))

    llenar('mi frase nueva larga', 'mi frase nueva larga')

    expect(await screen.findByRole('alert')).toHaveTextContent('La contraseña nueva debe ser distinta de la actual.')
    expect(screen.getByLabelText('Contraseña actual')).not.toHaveAttribute('aria-invalid')
  })

  it('otros errores se muestran con su mensaje', async () => {
    const cambiarContrasena = vi.fn().mockRejectedValue(new ApiError(429, 'Hiciste demasiados intentos seguidos.'))
    renderCon(contextoFalso(conSesion(), { cambiarContrasena }))

    llenar('actual larga', 'mi frase nueva larga')

    expect(await screen.findByRole('alert')).toHaveTextContent('Hiciste demasiados intentos seguidos.')
  })

  it('sin conexión pide revisarla', async () => {
    const cambiarContrasena = vi.fn().mockRejectedValue(new TypeError('Failed to fetch'))
    renderCon(contextoFalso(conSesion(), { cambiarContrasena }))

    llenar('actual larga', 'mi frase nueva larga')

    expect(await screen.findByRole('alert')).toHaveTextContent('No se pudo conectar con ZURQEN.')
  })

  it('con contraseña temporal se puede cerrar sesión', () => {
    const valor = temporal()
    renderCon(valor)

    fireEvent.click(screen.getByRole('button', { name: 'Cerrar sesión' }))

    expect(valor.cerrar).toHaveBeenCalled()
  })
})
