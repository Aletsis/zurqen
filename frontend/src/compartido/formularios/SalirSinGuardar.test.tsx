import { createEvent, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { Link, Route, Routes } from 'react-router-dom'
import { describe, expect, it } from 'vitest'
import { RutasEnMemoria } from '../../pruebas/RutasEnMemoria.tsx'
import SalirSinGuardar from './SalirSinGuardar.tsx'

const montar = (activo: boolean) =>
  render(
    <RutasEnMemoria ruta="/captura">
      <Link to="/lista">Lista</Link>
      <Link to="/captura?paso=2">Paso 2</Link>
      <Routes>
        <Route path="/captura" element={<SalirSinGuardar activo={activo} />} />
        <Route path="/lista" element={<h1>La lista</h1>} />
      </Routes>
    </RutasEnMemoria>,
  )
const ir = (nombre: string) => fireEvent.click(screen.getByRole('link', { name: nombre }))
const oprimir = (nombre: string) => fireEvent.click(screen.getByRole('button', { name: nombre }))

/** Si el navegador preguntaría antes de cerrar la pestaña. */
const preguntaAlCerrar = () => {
  const evento = createEvent('beforeunload', window, { cancelable: true })
  fireEvent(window, evento)
  return evento.defaultPrevented
}

describe('SalirSinGuardar', () => {
  it('sin nada que perder no estorba', async () => {
    montar(false)
    expect(preguntaAlCerrar()).toBe(false)
    ir('Lista')

    expect(await screen.findByRole('heading', { name: 'La lista' })).toBeInTheDocument()
  })

  it('pregunta antes de ir a otra página, y se puede seguir aquí', async () => {
    montar(true)
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    ir('Lista')

    expect(await screen.findByRole('dialog', { name: '¿Salir sin guardar?' })).toHaveTextContent(
      'Se va a perder lo que capturaste.',
    )
    oprimir('Seguir aquí')
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(screen.queryByRole('heading', { name: 'La lista' })).not.toBeInTheDocument()

    ir('Lista')
    await screen.findByRole('dialog')
    oprimir('Salir sin guardar')
    expect(await screen.findByRole('heading', { name: 'La lista' })).toBeInTheDocument()
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })

  it('dentro de la misma página no pregunta', async () => {
    montar(true)
    ir('Paso 2')
    await Promise.resolve()

    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })

  it('al cerrar la pestaña pregunta el navegador', () => {
    montar(true)

    expect(preguntaAlCerrar()).toBe(true)
  })
})
