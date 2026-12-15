import { fireEvent, render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { describe, expect, it } from 'vitest'
import { ConContexto } from '../../pruebas/ConContexto.tsx'
import { conSesion, contextoFalso } from '../../pruebas/sesion.ts'
import type { ContextoDeSesion } from './contexto.ts'
import MenuDeUsuario from './MenuDeUsuario.tsx'

const renderCon = (valor: ContextoDeSesion) =>
  render(
    <ConContexto valor={valor}>
      <MemoryRouter>
        <MenuDeUsuario />
      </MemoryRouter>
    </ConContexto>,
  )

describe('MenuDeUsuario', () => {
  it('muestra quién tiene la sesión y en qué empresa', () => {
    renderCon(contextoFalso(conSesion()))

    const menu = screen.getByLabelText('Sesión')
    expect(menu).toHaveTextContent('Ana López')
    expect(menu).toHaveTextContent('ABC SA DE CV')
    expect(screen.getByRole('link', { name: 'Cambiar contraseña' })).toHaveAttribute('href', '/cambiar-contrasena')
  })

  it('cierra la sesión', () => {
    const valor = contextoFalso(conSesion())
    renderCon(valor)

    fireEvent.click(screen.getByRole('button', { name: 'Cerrar sesión' }))

    expect(valor.cerrar).toHaveBeenCalled()
  })

  it('sin sesión no muestra nada', () => {
    const { container } = renderCon(contextoFalso({ tipo: 'sin-sesion', vencida: false }))

    expect(container).toBeEmptyDOMElement()
  })
})
