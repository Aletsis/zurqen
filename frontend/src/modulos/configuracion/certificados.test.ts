// @vitest-environment node
// En Node porque jsdom no puede convertir su FormData con archivos en el cuerpo de una petición.
import { afterEach, describe, expect, it, vi } from 'vitest'

const llamar = async (respuesta: Response) => {
  const fetch = vi.fn(async (_peticion: Request) => respuesta)
  vi.stubGlobal('fetch', fetch)
  vi.stubGlobal('location', { origin: 'http://localhost' })
  return { fetch, ...(await import('./api.ts')), ...(await import('../../compartido/certificados/api.ts')) }
}

describe('CSD y e.firma en la API (RF-NUC-07, RF-NUC-08)', () => {
  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it.each(['csd', 'efirma'] as const)('sube los archivos y la contraseña de %s como multipart', async (tipo) => {
    const { fetch, subirCertificado } = await llamar(Response.json({ numero: '1' }))

    await expect(
      subirCertificado(tipo, new File(['cer'], 'a.cer'), new File(['key'], 'a.key'), 'secreta'),
    ).resolves.toEqual({ numero: '1' })

    const peticion = fetch.mock.calls[0][0]
    expect(peticion.method).toBe('POST')
    expect(new URL(peticion.url).pathname).toBe(`/api/v1/nucleo/certificados/${tipo}`)
    // La contraseña nunca va en la dirección, que sí queda en registros.
    expect(peticion.url).not.toContain('secreta')
    const datos = await peticion.formData()
    expect(await (datos.get('certificado') as File).text()).toBe('cer')
    expect(await (datos.get('llave') as File).text()).toBe('key')
    expect(datos.get('contrasena')).toBe('secreta')
  })

  it('sin archivos los omite, para que el servidor diga cuáles faltan', async () => {
    const { fetch, subirCertificado } = await llamar(Response.json({}))

    await subirCertificado('csd', undefined, undefined, '')

    expect([...(await fetch.mock.calls[0][0].formData()).keys()]).toEqual(['contrasena'])
  })

  it('consulta los que están en uso', async () => {
    const { fetch, obtenerCertificados } = await llamar(Response.json({ csd: null, eFirma: null }))

    await expect(obtenerCertificados()).resolves.toEqual({ csd: null, eFirma: null })

    expect(fetch.mock.calls[0][0].method).toBe('GET')
    expect(new URL(fetch.mock.calls[0][0].url).pathname).toBe('/api/v1/nucleo/certificados')
  })
})
