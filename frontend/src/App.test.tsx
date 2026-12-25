import { fireEvent, render, screen, within } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import App from './App.tsx'
import { obtenerSesion } from './compartido/sesion/api.ts'
import { sesionDePrueba } from './pruebas/sesion.ts'

vi.mock('./compartido/certificados/api.ts', () => ({
  CONSULTA_DE_CERTIFICADOS: ['certificados'],
  obtenerCertificados: () => new Promise(() => {}),
}))
vi.mock('./compartido/sesion/api.ts', () => ({ obtenerSesion: vi.fn() }))
vi.mock('./modulos/index.ts', () => ({
  modulos: [
    { clave: 'ventas', ruta: '/ventas', nombre: 'Ventas', descripcion: 'Clientes.', pagina: () => <h1>Página de ventas</h1> },
    { clave: 'libros', ruta: '/libros', nombre: 'Libros', descripcion: 'Pólizas.', pagina: () => <h1>Página de libros</h1> },
    {
      clave: 'facturas',
      ruta: '/facturas',
      nombre: 'Facturas',
      descripcion: 'CFDI.',
      permisos: ['VerFacturas'],
      pagina: () => <h1>Página de facturas</h1>,
    },
  ],
}))

const obtener = vi.mocked(obtenerSesion)

/** Empresa con los tres módulos activos. */
const sesion = (cambios: Parameters<typeof sesionDePrueba>[0] = {}) =>
  sesionDePrueba({ modulos: ['nucleo', 'ventas', 'facturas', 'libros'], ...cambios })

const renderEn = (ruta: string) =>
  render(
    <MemoryRouter initialEntries={[ruta]}>
      <App />
    </MemoryRouter>,
  )

describe('App', () => {
  beforeEach(() => {
    obtener.mockReset().mockResolvedValue(sesion())
  })

  it('con sesión, la raíz muestra Inicio junto al menú con la sesión', async () => {
    renderEn('/')

    expect(await screen.findByRole('heading', { name: 'Inicio' })).toBeInTheDocument()
    expect(screen.getByRole('navigation', { name: 'Módulos' })).toBeInTheDocument()
    expect(screen.getByLabelText('Sesión')).toHaveTextContent('Ana López')
  })

  it('un módulo con página la muestra, también en sus subrutas', async () => {
    renderEn('/ventas/clientes')

    expect(await screen.findByRole('heading', { name: 'Página de ventas' })).toBeInTheDocument()
  })

  it('Inicio lleva a los mismos módulos que el menú', async () => {
    obtener.mockResolvedValue(sesion({ permisos: [] }))

    renderEn('/')

    const accesos = await screen.findByRole('list', { name: 'Tus módulos' })
    expect(within(accesos).getAllByRole('link').map((l) => l.textContent)).toEqual(['Ventas', 'Libros'])
  })

  it('una ruta desconocida regresa a Inicio', async () => {
    renderEn('/no-existe')

    expect(await screen.findByRole('heading', { name: 'Inicio' })).toBeInTheDocument()
  })

  it('sin sesión muestra el inicio de sesión, sin el menú', async () => {
    obtener.mockResolvedValue(null)

    renderEn('/ventas')

    expect(await screen.findByRole('heading', { name: 'Iniciar sesión' })).toBeInTheDocument()
    expect(screen.queryByRole('navigation')).not.toBeInTheDocument()
  })

  it('con contraseña temporal solo muestra la pantalla para cambiarla', async () => {
    obtener.mockResolvedValue(sesion({ debeCambiarContrasena: true }))

    renderEn('/ventas')

    expect(await screen.findByRole('heading', { name: 'Cambiar contraseña' })).toBeInTheDocument()
    expect(screen.queryByRole('navigation')).not.toBeInTheDocument()
  })

  it('el menú oculta los módulos para los que la persona no tiene permiso (RF-NUC-03)', async () => {
    obtener.mockResolvedValue(sesion({ permisos: [] }))

    renderEn('/')

    const menu = await screen.findByRole('navigation', { name: 'Módulos' })
    expect(within(menu).getByRole('link', { name: 'Ventas' })).toBeInTheDocument()
    expect(within(menu).queryByRole('link', { name: 'Facturas' })).not.toBeInTheDocument()
  })

  it('con el permiso, el módulo aparece en el menú', async () => {
    obtener.mockResolvedValue(sesion({ permisos: ['VerFacturas'] }))

    renderEn('/')

    const menu = await screen.findByRole('navigation', { name: 'Módulos' })
    expect(within(menu).getByRole('link', { name: 'Facturas' })).toBeInTheDocument()
  })

  it('al cambiar de página vuelve a leer la sesión: un cambio de permisos aplica en el siguiente clic', async () => {
    obtener.mockResolvedValue(sesion({ permisos: [] }))
    renderEn('/')
    const menu = await screen.findByRole('navigation', { name: 'Módulos' })
    expect(obtener).toHaveBeenCalledTimes(1)
    obtener.mockResolvedValue(sesion({ permisos: ['VerFacturas'] }))

    fireEvent.click(within(menu).getByRole('link', { name: 'Libros' }))

    expect(await within(menu).findByRole('link', { name: 'Facturas' })).toBeInTheDocument()
    expect(obtener).toHaveBeenCalledTimes(2)
  })

  it('si al cambiar de página su función ya exige segundo factor, lo manda a activarlo', async () => {
    renderEn('/')
    const menu = await screen.findByRole('navigation', { name: 'Módulos' })
    obtener.mockResolvedValue(
      sesion({
        segundoFactor: { activo: false, obligatorio: true, debeActivar: true, codigosDeRecuperacionRestantes: 0 },
      }),
    )

    fireEvent.click(within(menu).getByRole('link', { name: 'Libros' }))

    expect(await screen.findByRole('heading', { name: 'Activar el segundo factor' })).toBeInTheDocument()
  })

  it('si no puede releer la sesión al cambiar de página, la pantalla sigue', async () => {
    renderEn('/')
    const menu = await screen.findByRole('navigation', { name: 'Módulos' })
    obtener.mockRejectedValue(new Error('sin red'))

    fireEvent.click(within(menu).getByRole('link', { name: 'Libros' }))

    expect(await screen.findByRole('heading', { name: 'Página de libros' })).toBeInTheDocument()
  })

  it('el menú oculta los módulos que la empresa no tiene activos (RF-NUC-13)', async () => {
    obtener.mockResolvedValue(sesion({ modulos: ['nucleo', 'facturas'] }))

    renderEn('/')

    const menu = await screen.findByRole('navigation', { name: 'Módulos' })
    expect(within(menu).queryByRole('link', { name: 'Ventas' })).not.toBeInTheDocument()
    expect(within(menu).getByRole('link', { name: 'Facturas' })).toBeInTheDocument()
  })

  it('la dirección de un módulo inactivo lo explica y lleva a activarlo a quien administra los módulos', async () => {
    obtener.mockResolvedValue(sesion({ modulos: ['nucleo'] }))

    renderEn('/ventas/clientes')

    expect(await screen.findByRole('heading', { name: 'Ventas' })).toBeInTheDocument()
    expect(screen.getByText('El módulo Ventas no está activo en esta empresa.')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Actívalo en Configuración › Módulos' })).toHaveAttribute(
      'href',
      '/configuracion/modulos',
    )
    expect(screen.queryByRole('heading', { name: 'Página de ventas' })).not.toBeInTheDocument()
  })

  it('a quien no administra los módulos le dice a quién pedirlo', async () => {
    obtener.mockResolvedValue(sesion({ modulos: ['nucleo'], permisos: ['VerFacturas'] }))

    renderEn('/ventas')

    expect(await screen.findByText('Pide a Dirección que lo active en Configuración › Módulos.')).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: /Actívalo/ })).not.toBeInTheDocument()
  })
})
