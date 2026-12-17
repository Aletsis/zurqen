import { act, render, renderHook, screen, waitFor } from '@testing-library/react'
import type { ReactNode } from 'react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { sesionDePrueba } from '../../pruebas/sesion.ts'
import { escucharSesionVencida } from '../api/cliente.ts'
import {
  cambiarContrasena,
  cerrarSesion,
  iniciarSesion,
  obtenerSesion,
  usarCodigoDeRecuperacion,
  verificarSegundoFactor,
} from './api.ts'
import { useSesion } from './contexto.ts'
import ProveedorDeSesion from './ProveedorDeSesion.tsx'

vi.mock('./api.ts', () => ({
  obtenerSesion: vi.fn(),
  iniciarSesion: vi.fn(),
  cerrarSesion: vi.fn(),
  cambiarContrasena: vi.fn(),
  verificarSegundoFactor: vi.fn(),
  usarCodigoDeRecuperacion: vi.fn(),
}))
vi.mock('../api/cliente.ts', () => ({ escucharSesionVencida: vi.fn() }))

const obtener = vi.mocked(obtenerSesion)
const escuchar = vi.mocked(escucharSesionVencida)
const dejarDeEscuchar = vi.fn()

const envoltura = ({ children }: { children: ReactNode }) => <ProveedorDeSesion>{children}</ProveedorDeSesion>
const usar = () => renderHook(() => useSesion(), { wrapper: envoltura })

describe('ProveedorDeSesion', () => {
  beforeEach(() => {
    vi.mocked(iniciarSesion).mockReset().mockResolvedValue({ requiereSegundoFactor: false })
    vi.mocked(cerrarSesion).mockReset().mockResolvedValue(undefined)
    vi.mocked(cambiarContrasena).mockReset().mockResolvedValue(undefined)
    vi.mocked(verificarSegundoFactor).mockReset().mockResolvedValue(undefined)
    vi.mocked(usarCodigoDeRecuperacion).mockReset().mockResolvedValue(undefined)
    obtener.mockReset()
    escuchar.mockReset().mockReturnValue(dejarDeEscuchar)
    dejarDeEscuchar.mockReset()
  })

  it('empieza cargando y luego tiene la sesión', async () => {
    obtener.mockResolvedValue(sesionDePrueba())

    const { result } = usar()

    expect(result.current.estado).toEqual({ tipo: 'cargando' })
    await waitFor(() => expect(result.current.estado).toEqual({ tipo: 'con-sesion', sesion: sesionDePrueba() }))
  })

  it('sin sesión queda sin sesión y sin aviso de vencimiento', async () => {
    obtener.mockResolvedValue(null)

    const { result } = usar()

    await waitFor(() => expect(result.current.estado).toEqual({ tipo: 'sin-sesion', vencida: false }))
  })

  it('si la API no responde, muestra el inicio de sesión', async () => {
    obtener.mockRejectedValue(new TypeError('Failed to fetch'))

    const { result } = usar()

    await waitFor(() => expect(result.current.estado).toEqual({ tipo: 'sin-sesion', vencida: false }))
  })

  it('al desmontarse cancela la carga y deja de escuchar los vencimientos', async () => {
    let rechazar: (e: unknown) => void = () => {}
    obtener.mockReturnValue(new Promise((_, r) => (rechazar = r)))
    const errores = vi.spyOn(console, 'error')

    const { unmount } = render(<ProveedorDeSesion>hola</ProveedorDeSesion>)
    const signal = obtener.mock.calls[0][0]!
    unmount()
    rechazar(new DOMException('cancelada', 'AbortError'))
    await Promise.resolve()

    expect(signal.aborted).toBe(true)
    expect(dejarDeEscuchar).toHaveBeenCalled()
    expect(errores).not.toHaveBeenCalled()
  })

  it('iniciar sesión vuelve a leer la sesión', async () => {
    obtener.mockResolvedValueOnce(null).mockResolvedValueOnce(sesionDePrueba())
    const { result } = usar()
    await waitFor(() => expect(result.current.estado.tipo).toBe('sin-sesion'))

    await act(() => result.current.iniciar('ana@empresa.mx', 'una frase larga'))

    expect(iniciarSesion).toHaveBeenCalledWith('ana@empresa.mx', 'una frase larga')
    expect(result.current.estado).toEqual({ tipo: 'con-sesion', sesion: sesionDePrueba() })
  })

  it('con segundo factor, la contraseña deja el estado esperando el código sin leer la sesión', async () => {
    obtener.mockResolvedValue(null)
    vi.mocked(iniciarSesion).mockResolvedValue({ requiereSegundoFactor: true })
    const { result } = usar()
    await waitFor(() => expect(result.current.estado.tipo).toBe('sin-sesion'))

    await act(() => result.current.iniciar('ana@empresa.mx', 'una frase larga'))

    expect(result.current.estado).toEqual({ tipo: 'segundo-factor' })
    expect(obtener).toHaveBeenCalledTimes(1)
  })

  it.each([
    ['el código de la app', 'verificar', verificarSegundoFactor],
    ['un código de recuperación', 'recuperar', usarCodigoDeRecuperacion],
  ] as const)('con %s termina de entrar y lee la sesión', async (_, metodo, llamada) => {
    obtener.mockResolvedValueOnce(null).mockResolvedValueOnce(sesionDePrueba())
    const { result } = usar()
    await waitFor(() => expect(result.current.estado.tipo).toBe('sin-sesion'))

    await act(() => result.current[metodo]('123456'))

    expect(llamada).toHaveBeenCalledWith('123456')
    expect(result.current.estado).toEqual({ tipo: 'con-sesion', sesion: sesionDePrueba() })
  })

  it('un código rechazado deja el estado esperando el código', async () => {
    obtener.mockResolvedValue(null)
    vi.mocked(iniciarSesion).mockResolvedValue({ requiereSegundoFactor: true })
    vi.mocked(verificarSegundoFactor).mockRejectedValue(new Error('El código no es correcto.'))
    const { result } = usar()
    await waitFor(() => expect(result.current.estado.tipo).toBe('sin-sesion'))
    await act(() => result.current.iniciar('ana@empresa.mx', 'una frase larga'))

    await expect(act(() => result.current.verificar('000000'))).rejects.toThrow('no es correcto')

    expect(result.current.estado).toEqual({ tipo: 'segundo-factor' })
  })

  it('recargar vuelve a leer la sesión', async () => {
    const activo = { activo: true, obligatorio: true, debeActivar: false, codigosDeRecuperacionRestantes: 10 }
    const pendiente = { ...activo, activo: false, debeActivar: true, codigosDeRecuperacionRestantes: 0 }
    obtener
      .mockResolvedValueOnce(sesionDePrueba({ segundoFactor: pendiente }))
      .mockResolvedValueOnce(sesionDePrueba({ segundoFactor: activo }))
    const { result } = usar()
    await waitFor(() => expect(result.current.estado.tipo).toBe('con-sesion'))

    await act(() => result.current.recargar())

    expect(result.current.estado).toEqual({ tipo: 'con-sesion', sesion: sesionDePrueba({ segundoFactor: activo }) })
  })

  it('un inicio rechazado deja el estado como estaba', async () => {
    obtener.mockResolvedValue(null)
    vi.mocked(iniciarSesion).mockRejectedValue(new Error('El correo o la contraseña no son correctos.'))
    const { result } = usar()
    await waitFor(() => expect(result.current.estado.tipo).toBe('sin-sesion'))

    await expect(act(() => result.current.iniciar('a@b.mx', 'x'))).rejects.toThrow('no son correctos')

    expect(obtener).toHaveBeenCalledTimes(1)
    expect(result.current.estado).toEqual({ tipo: 'sin-sesion', vencida: false })
  })

  it('cerrar sesión la quita sin aviso de vencimiento y dice que fue a propósito', async () => {
    obtener.mockResolvedValue(sesionDePrueba())
    const { result } = usar()
    await waitFor(() => expect(result.current.estado.tipo).toBe('con-sesion'))

    await act(() => result.current.cerrar())

    expect(cerrarSesion).toHaveBeenCalled()
    expect(result.current.estado).toEqual({ tipo: 'sin-sesion', vencida: false, cerrada: true })
  })

  it('cambiar la contraseña vuelve a leer la sesión', async () => {
    obtener
      .mockResolvedValueOnce(sesionDePrueba({ debeCambiarContrasena: true }))
      .mockResolvedValueOnce(sesionDePrueba())
    const { result } = usar()
    await waitFor(() => expect(result.current.estado.tipo).toBe('con-sesion'))

    await act(() => result.current.cambiarContrasena('temporal', 'la nueva larga'))

    expect(cambiarContrasena).toHaveBeenCalledWith('temporal', 'la nueva larga')
    expect(result.current.estado).toEqual({ tipo: 'con-sesion', sesion: sesionDePrueba() })
  })

  it('un 401 de la API con sesión la marca como vencida', async () => {
    obtener.mockResolvedValue(sesionDePrueba())
    const { result } = usar()
    await waitFor(() => expect(result.current.estado.tipo).toBe('con-sesion'))

    act(() => escuchar.mock.calls[0][0]())

    expect(result.current.estado).toEqual({ tipo: 'sin-sesion', vencida: true })
  })

  it('un 401 sin sesión no cambia nada', async () => {
    obtener.mockResolvedValue(null)
    const { result } = usar()
    await waitFor(() => expect(result.current.estado.tipo).toBe('sin-sesion'))

    act(() => escuchar.mock.calls[0][0]())

    expect(result.current.estado).toEqual({ tipo: 'sin-sesion', vencida: false })
  })

  it('muestra lo que envuelve', async () => {
    obtener.mockResolvedValue(null)

    render(<ProveedorDeSesion>contenido</ProveedorDeSesion>)

    expect(screen.getByText('contenido')).toBeInTheDocument()
    await waitFor(() => expect(obtener).toHaveBeenCalled())
  })
})

describe('useSesion', () => {
  it('fuera del proveedor es un error de programación', () => {
    vi.spyOn(console, 'error').mockImplementation(() => {})

    expect(() => renderHook(() => useSesion())).toThrow('useSesion debe usarse dentro de <ProveedorDeSesion>.')
  })
})
