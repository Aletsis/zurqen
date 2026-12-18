// @vitest-environment node
// En Node porque jsdom no puede convertir su FormData con archivos en el cuerpo de una petición.
import { afterEach, describe, expect, it, vi } from 'vitest'

describe('cambiarLogotipo (RF-NUC-10)', () => {
  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('sube el archivo como multipart en el campo archivo', async () => {
    const empresa = { rfc: 'ABC010101AB1', logotipo: { version: 'v1' } }
    const fetch = vi.fn(async (_peticion: Request) => Response.json(empresa))
    vi.stubGlobal('fetch', fetch)
    vi.stubGlobal('location', { origin: 'http://localhost' })
    const { cambiarLogotipo } = await import('./api.ts')

    await expect(cambiarLogotipo(new File(['png'], 'logo.png', { type: 'image/png' }))).resolves.toEqual(empresa)

    const peticion = fetch.mock.calls[0][0]
    expect(peticion.method).toBe('PUT')
    expect(new URL(peticion.url).pathname).toBe('/api/v1/nucleo/empresa/logotipo')
    expect(peticion.headers.get('X-Zurqen')).toBe('1')
    const archivo = (await peticion.formData()).get('archivo') as File
    expect(archivo.type).toBe('image/png')
    expect(await archivo.text()).toBe('png')
  })
})
