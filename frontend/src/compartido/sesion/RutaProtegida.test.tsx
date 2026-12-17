import { render, screen } from '@testing-library/react'
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom'
import { describe, expect, it } from 'vitest'
import { ConContexto } from '../../pruebas/ConContexto.tsx'
import { conSesion, contextoFalso } from '../../pruebas/sesion.ts'
import type { EstadoDeSesion } from './contexto.ts'
import RutaProtegida, { RUTA_CAMBIAR_CONTRASENA, RUTA_INICIAR_SESION, RUTA_SEGUNDO_FACTOR } from './RutaProtegida.tsx'

function Destino({ nombre }: { nombre: string }) {
  const { state } = useLocation()
  return (
    <p>
      {nombre} {JSON.stringify(state)}
    </p>
  )
}

const renderEn = (ruta: string, estado: EstadoDeSesion) =>
  render(
    <ConContexto valor={contextoFalso(estado)}>
      <MemoryRouter initialEntries={[ruta]}>
        <Routes>
          <Route path="/iniciar-sesion" element={<Destino nombre="inicio de sesión" />} />
          <Route element={<RutaProtegida />}>
            <Route path="/cambiar-contrasena" element={<Destino nombre="cambio de contraseña" />} />
            <Route path="/segundo-factor" element={<Destino nombre="activación" />} />
            <Route path="/ventas" element={<Destino nombre="ventas" />} />
          </Route>
        </Routes>
      </MemoryRouter>
    </ConContexto>,
  )

describe('RutaProtegida', () => {
  it('mientras carga la sesión lo dice', () => {
    renderEn('/ventas', { tipo: 'cargando' })

    expect(screen.getByRole('status')).toHaveTextContent('Cargando…')
  })

  it('sin sesión manda a iniciar sesión y recuerda a dónde se quería ir', () => {
    renderEn('/ventas', { tipo: 'sin-sesion', vencida: false })

    expect(screen.getByText('inicio de sesión {"desde":"/ventas"}')).toBeInTheDocument()
  })

  it('si la sesión venció, también recuerda a dónde se quería ir', () => {
    renderEn('/ventas', { tipo: 'sin-sesion', vencida: true })

    expect(screen.getByText('inicio de sesión {"desde":"/ventas"}')).toBeInTheDocument()
  })

  it('si la persona cerró su sesión, no recuerda su página: quien entre después llega a Inicio', () => {
    renderEn('/ventas', { tipo: 'sin-sesion', vencida: false, cerrada: true })

    expect(screen.getByText('inicio de sesión null')).toBeInTheDocument()
  })

  it('con sesión muestra la página', () => {
    renderEn('/ventas', conSesion())

    expect(screen.getByText('ventas null')).toBeInTheDocument()
  })

  it('con contraseña temporal solo deja cambiarla', () => {
    renderEn('/ventas', conSesion({ debeCambiarContrasena: true }))

    expect(screen.getByText('cambio de contraseña null')).toBeInTheDocument()
  })

  it('con contraseña temporal sí muestra la pantalla para cambiarla', () => {
    renderEn('/cambiar-contrasena', conSesion({ debeCambiarContrasena: true }))

    expect(screen.getByText('cambio de contraseña null')).toBeInTheDocument()
  })

  const pendiente = { activo: false, obligatorio: true, debeActivar: true, codigosDeRecuperacionRestantes: 0 }

  it('si su función exige el segundo factor y no lo tiene, solo deja activarlo', () => {
    renderEn('/ventas', conSesion({ segundoFactor: pendiente }))

    expect(screen.getByText('activación null')).toBeInTheDocument()
  })

  it('si debe activarlo, sí muestra la pantalla para activarlo', () => {
    renderEn('/segundo-factor', conSesion({ segundoFactor: pendiente }))

    expect(screen.getByText('activación null')).toBeInTheDocument()
  })

  it('la contraseña temporal va antes que el segundo factor', () => {
    renderEn('/segundo-factor', conSesion({ debeCambiarContrasena: true, segundoFactor: pendiente }))

    expect(screen.getByText('cambio de contraseña null')).toBeInTheDocument()
  })

  it('con la contraseña cambiada no deja volver a la pantalla de contraseña temporal por la fuerza', () => {
    renderEn('/cambiar-contrasena', conSesion())

    expect(screen.getByText('cambio de contraseña null')).toBeInTheDocument()
  })

  it('mientras espera el código del segundo factor no hay sesión', () => {
    renderEn('/ventas', { tipo: 'segundo-factor' })

    expect(screen.getByText('inicio de sesión {"desde":"/ventas"}')).toBeInTheDocument()
  })

  it('las rutas de sesión son fijas', () => {
    expect([RUTA_INICIAR_SESION, RUTA_CAMBIAR_CONTRASENA, RUTA_SEGUNDO_FACTOR]).toEqual([
      '/iniciar-sesion',
      '/cambiar-contrasena',
      '/segundo-factor',
    ])
  })
})
