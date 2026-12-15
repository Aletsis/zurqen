import { afterEach, describe, expect, it, vi } from 'vitest'

describe('cliente de la API', () => {
  afterEach(() => vi.resetModules())

  it('sin VITE_API_URL apunta a la API local', async () => {
    vi.stubEnv('VITE_API_URL', undefined)

    const { API_URL } = await import('./cliente.ts')

    expect(API_URL).toBe('http://localhost:5080')
  })

  it('usa VITE_API_URL cuando está definida (apps de Tauri)', async () => {
    vi.stubEnv('VITE_API_URL', 'https://zurqen.example')
    const fetch = vi.spyOn(globalThis, 'fetch').mockResolvedValue(Response.json({ estado: 'ok' }))

    const { API_URL, api } = await import('./cliente.ts')
    await api.GET('/health')

    expect(API_URL).toBe('https://zurqen.example')
    expect((fetch.mock.calls[0][0] as Request).url).toBe('https://zurqen.example/health')
  })
})
