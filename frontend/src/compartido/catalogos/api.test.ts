import { type MockInstance, beforeEach, describe, expect, it, vi } from 'vitest'
import { buscarClaveSat, listarClavesSat, sugerirClavesSat } from './api.ts'

const clave = (c: string) => ({ clave: c, descripcion: c, vigenteDesde: '2022-01-01', vigenteHasta: null, atributos: {} })

describe('API de catálogos del SAT (RF-FIS-01)', () => {
  let fetch: MockInstance<typeof globalThis.fetch>
  const url = () => new URL((fetch.mock.calls[0][0] as Request).url)

  beforeEach(() => {
    fetch = vi.spyOn(globalThis, 'fetch').mockImplementation(async () =>
      Response.json({ elementos: [clave('64000'), clave('06400')], siguienteCursor: null }),
    )
  })

  it('lista un catálogo corto completo', async () => {
    await expect(listarClavesSat('RegimenFiscal')).resolves.toEqual([clave('64000'), clave('06400')])
    expect(url().pathname).toBe('/api/v1/fiscal/catalogos/RegimenFiscal')
    expect(url().search).toBe('?limite=100')
  })

  it('pide sugerencias y conserva su orden', async () => {
    fetch.mockResolvedValue(Response.json([clave('MTR'), clave('MTK')]))

    await expect(sugerirClavesSat('ClaveUnidad', 'metro')).resolves.toEqual([clave('MTR'), clave('MTK')])
    expect(url().pathname).toBe('/api/v1/fiscal/catalogos/ClaveUnidad/sugerencias')
    expect(url().search).toBe('?buscar=metro')
  })

  it('busca la clave exacta, no una parecida', async () => {
    fetch.mockImplementation(async () => Response.json([clave('64000'), clave('06400')]))

    await expect(buscarClaveSat('CodigoPostal', '06400')).resolves.toEqual(clave('06400'))
    expect(url().pathname).toBe('/api/v1/fiscal/catalogos/CodigoPostal/sugerencias')
    expect(url().search).toBe('?buscar=06400')
    await expect(buscarClaveSat('CodigoPostal', '0640')).resolves.toBeNull()
  })
})
