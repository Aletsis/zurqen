import { afterEach, describe, expect, it, vi } from 'vitest'

describe('cliente de la API', () => {
  afterEach(() => vi.resetModules())

  it('sin VITE_API_URL usa el mismo origen que la página (proxy de Vite)', async () => {
    vi.stubEnv('VITE_API_URL', undefined)

    const { API_URL } = await import('./cliente.ts')

    expect(API_URL).toBe(globalThis.location.origin)
  })

  it('usa VITE_API_URL cuando está definida (apps de Tauri)', async () => {
    vi.stubEnv('VITE_API_URL', 'https://zurqen.example')
    const fetch = vi.spyOn(globalThis, 'fetch').mockResolvedValue(Response.json({ estado: 'ok' }))

    const { API_URL, api } = await import('./cliente.ts')
    await api.GET('/health')

    expect(API_URL).toBe('https://zurqen.example')
    expect((fetch.mock.calls[0][0] as Request).url).toBe('https://zurqen.example/health')
  })

  it('manda el encabezado anti-CSRF en cada petición', async () => {
    const fetch = vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response(null, { status: 204 }))

    const { api, ENCABEZADO_ANTI_CSRF } = await import('./cliente.ts')
    await api.DELETE('/api/v1/nucleo/sesion')

    expect(ENCABEZADO_ANTI_CSRF).toBe('X-Zurqen')
    expect((fetch.mock.calls[0][0] as Request).headers.get('X-Zurqen')).toBe('1')
  })

  it('un 401 de otra ruta avisa que la sesión venció, hasta dejar de escuchar', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation(async () => Response.json({}, { status: 401 }))
    const { api, escucharSesionVencida } = await import('./cliente.ts')
    const aviso = vi.fn()

    const dejar = escucharSesionVencida(aviso)
    await api.GET('/api/v1/nucleo/series')
    dejar()
    await api.GET('/api/v1/nucleo/series')

    expect(aviso).toHaveBeenCalledTimes(1)
  })

  it('un 401 de la sesión o una respuesta correcta no avisan', async () => {
    const fetch = vi.spyOn(globalThis, 'fetch')
    const { api, escucharSesionVencida } = await import('./cliente.ts')
    const aviso = vi.fn()
    escucharSesionVencida(aviso)

    fetch.mockResolvedValueOnce(Response.json({}, { status: 401 }))
    await api.GET('/api/v1/nucleo/sesion')
    fetch.mockResolvedValueOnce(Response.json({}, { status: 401 }))
    await api.POST('/api/v1/nucleo/sesion', { body: { correo: 'a', contrasena: 'b' } })
    fetch.mockResolvedValueOnce(Response.json({ elementos: [] }))
    await api.GET('/api/v1/nucleo/series')
    fetch.mockResolvedValueOnce(Response.json({}, { status: 403 }))
    await api.GET('/api/v1/nucleo/series')

    expect(aviso).not.toHaveBeenCalled()
  })
})
