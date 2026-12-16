import { fireEvent, render, screen, within } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import App from './App.tsx'
import { obtenerSesion } from './compartido/sesion/api.ts'
import { sesionDePrueba } from './pruebas/sesion.ts'

vi.mock('./modulos/inicio/api/salud.ts', () => ({ obtenerSalud: () => new Promise(() => {}) }))
vi.mock('./compartido/sesion/api.ts', () => ({ obtenerSesion: vi.fn() }))
vi.mock('./modulos/index.ts', () => ({
  modulos: [
    { ruta: '/ventas', nombre: 'Ventas', descripcion: 'Clientes.', version: 'V1', sprints: 'S2', pagina: () => <h1>Página de ventas</h1> },
    { ruta: '/libros', nombre: 'Libros', descripcion: 'Pólizas.', version: 'V2', sprints: 'S9' },
    {
      ruta: '/facturas',
      nombre: 'Facturas',
      descripcion: 'CFDI.',
      version: 'V1',
      sprints: 'S3',
      permisos: ['VerFacturas'],
    },
  ],
}))

const obtener = vi.mocked(obtenerSesion)

const renderEn = (ruta: string) =>
  render(
    <MemoryRouter initialEntries={[ruta]}>
      <App />
    </MemoryRouter>,
  )

describe('App', () => {
  beforeEach(() => {
    obtener.mockReset().mockResolvedValue(sesionDePrueba())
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

  it('un módulo sin página muestra el aviso de módulo pendiente', async () => {
    renderEn('/libros')

    expect(await screen.findByRole('heading', { name: 'Libros' })).toBeInTheDocument()
    expect(screen.getByText('Este módulo llega en la V2, en los sprints S9.')).toBeInTheDocument()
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
    obtener.mockResolvedValue(sesionDePrueba({ debeCambiarContrasena: true }))

    renderEn('/ventas')

    expect(await screen.findByRole('heading', { name: 'Cambiar contraseña' })).toBeInTheDocument()
    expect(screen.queryByRole('navigation')).not.toBeInTheDocument()
  })

  it('el menú oculta los módulos para los que la persona no tiene permiso (RF-NUC-03)', async () => {
    obtener.mockResolvedValue(sesionDePrueba({ permisos: [] }))

    renderEn('/')

    const menu = await screen.findByRole('navigation', { name: 'Módulos' })
    expect(within(menu).getByRole('link', { name: 'Ventas' })).toBeInTheDocument()
    expect(within(menu).queryByRole('link', { name: 'Facturas' })).not.toBeInTheDocument()
  })

  it('con el permiso, el módulo aparece en el menú', async () => {
    obtener.mockResolvedValue(sesionDePrueba({ permisos: ['VerFacturas'] }))

    renderEn('/')

    const menu = await screen.findByRole('navigation', { name: 'Módulos' })
    expect(within(menu).getByRole('link', { name: 'Facturas' })).toBeInTheDocument()
  })

  it('al cambiar de página vuelve a leer la sesión: un cambio de permisos aplica en el siguiente clic', async () => {
    obtener.mockResolvedValue(sesionDePrueba({ permisos: [] }))
    renderEn('/')
    const menu = await screen.findByRole('navigation', { name: 'Módulos' })
    expect(obtener).toHaveBeenCalledTimes(1)
    obtener.mockResolvedValue(sesionDePrueba({ permisos: ['VerFacturas'] }))

    fireEvent.click(within(menu).getByRole('link', { name: /^Libros/ }))

    expect(await within(menu).findByRole('link', { name: 'Facturas' })).toBeInTheDocument()
    expect(obtener).toHaveBeenCalledTimes(2)
  })

  it('si al cambiar de página su función ya exige segundo factor, lo manda a activarlo', async () => {
    renderEn('/')
    const menu = await screen.findByRole('navigation', { name: 'Módulos' })
    obtener.mockResolvedValue(
      sesionDePrueba({
        segundoFactor: { activo: false, obligatorio: true, debeActivar: true, codigosDeRecuperacionRestantes: 0 },
      }),
    )

    fireEvent.click(within(menu).getByRole('link', { name: /^Libros/ }))

    expect(await screen.findByRole('heading', { name: 'Activar el segundo factor' })).toBeInTheDocument()
  })

  it('si no puede releer la sesión al cambiar de página, la pantalla sigue', async () => {
    renderEn('/')
    const menu = await screen.findByRole('navigation', { name: 'Módulos' })
    obtener.mockRejectedValue(new Error('sin red'))

    fireEvent.click(within(menu).getByRole('link', { name: /^Libros/ }))

    expect(await screen.findByText('Este módulo llega en la V2, en los sprints S9.')).toBeInTheDocument()
  })
})
